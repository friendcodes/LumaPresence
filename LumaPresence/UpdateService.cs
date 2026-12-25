using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace LumaPresence
{
    internal sealed class UpdateDownload
    {
        public string Path = "";
        public bool UseInstaller;
    }

    internal sealed class ReleaseInfo
    {
        public string Version = "";
        public string Tag = "";
        public string PageUrl = "";
        public string Notes = "";
        public string PortableUrl = "";
        public string SetupUrl = "";
        public bool IsPrerelease;
        public readonly Dictionary<string, string> ChecksumUrls = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Checks GitHub Releases, downloads the right package for this copy of the app,
    /// verifies its checksum when one is published, and applies it with a small helper
    /// script that waits for the app to exit, replaces the files and starts it again.
    /// </summary>
    internal static class UpdateService
    {
        public static ReleaseInfo Check(string repository, bool includePrereleases)
        {
            string clean = NormalizeRepository(repository);
            if (clean.Length == 0)
                throw new InvalidOperationException("Enter a GitHub repository as owner/name in Settings.");

            string endpoint = "https://api.github.com/repos/" + clean + "/releases?per_page=20";
            string body = DownloadText(endpoint);
            List<object> releases = Json.Arr(Json.Parse(body));
            if (releases == null)
                throw new InvalidOperationException("GitHub returned an unexpected response.");

            foreach (object value in releases)
            {
                Dictionary<string, object> release = Json.Obj(value);
                if (release == null || Json.Bool(release, "draft", false))
                    continue;

                bool prerelease = Json.Bool(release, "prerelease", false);
                if (prerelease && !includePrereleases)
                    continue;

                string tag = Json.Str(release, "tag_name").Trim();
                string version = tag.TrimStart('v', 'V');
                if (CompareVersions(version, Program.VersionText) <= 0)
                    return null;

                ReleaseInfo result = new ReleaseInfo();
                result.Version = version;
                result.Tag = tag;
                result.PageUrl = Json.Str(release, "html_url");
                result.Notes = Json.Str(release, "body");
                result.IsPrerelease = prerelease;

                List<object> assets = Json.Arr(Json.Get(release, "assets"));
                if (assets != null)
                {
                    foreach (object assetValue in assets)
                    {
                        Dictionary<string, object> asset = Json.Obj(assetValue);
                        if (asset == null)
                            continue;

                        string name = Json.Str(asset, "name");
                        string url = Json.Str(asset, "browser_download_url");
                        if (name.Length == 0 || url.Length == 0)
                            continue;

                        if (name.EndsWith("-portable.zip", StringComparison.OrdinalIgnoreCase))
                            result.PortableUrl = url;
                        else if (name.EndsWith("-setup.exe", StringComparison.OrdinalIgnoreCase))
                            result.SetupUrl = url;
                        else if (name.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase))
                            result.ChecksumUrls[name.Substring(0, name.Length - 7)] = url;
                    }
                }

                if (result.PortableUrl.Length == 0 && result.SetupUrl.Length == 0)
                    continue;

                return result;
            }

            return null;
        }

        /// <summary>True when the folder the app runs from can be written to without admin rights.</summary>
        public static bool IsInstallFolderWritable()
        {
            try
            {
                string probe = Path.Combine(Application.StartupPath, ".update-probe-" + Guid.NewGuid().ToString("N"));
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool PreferInstaller(ReleaseInfo release)
        {
            if (release.SetupUrl.Length == 0)
                return false;

            if (release.PortableUrl.Length == 0)
                return true;

            return !IsInstallFolderWritable();
        }

        /// <summary>Downloads the package for this copy. Returns the local file path.</summary>
        public static UpdateDownload Download(ReleaseInfo release)
        {
            if (release == null)
                throw new InvalidOperationException("There is no update to download.");

            bool useInstaller = PreferInstaller(release);
            string url = useInstaller ? release.SetupUrl : release.PortableUrl;

            if (string.IsNullOrEmpty(url))
                throw new InvalidOperationException("This release has no Windows download. Open the release page instead.");

            string assetName = FileNameFromUrl(url);
            string folder = Path.Combine(AppState.FolderPath, "Updates");
            Directory.CreateDirectory(folder);

            // Remove old downloads so the folder never grows.
            try
            {
                foreach (string old in Directory.GetFiles(folder))
                {
                    if (File.GetLastWriteTimeUtc(old) < DateTime.UtcNow.AddDays(-7))
                        File.Delete(old);
                }
            }
            catch
            {
                // Cleanup is optional.
            }

            string path = Path.Combine(folder, SafeFileName(assetName));
            string partial = path + ".part";

            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = Net.UserAgent;
            request.Timeout = 20000;
            request.ReadWriteTimeout = 30000;
            request.AllowAutoRedirect = true;

            using (WebResponse response = request.GetResponse())
            using (Stream input = response.GetResponseStream())
            using (FileStream output = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                if (input != null)
                {
                    byte[] buffer = new byte[32768];
                    int read;

                    while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                        output.Write(buffer, 0, read);
                }
            }

            if (File.Exists(path))
                File.Delete(path);

            File.Move(partial, path);

            string checksumUrl;
            if (release.ChecksumUrls.TryGetValue(assetName, out checksumUrl))
                VerifyChecksum(path, checksumUrl);

            UpdateDownload result = new UpdateDownload();
            result.Path = path;
            result.UseInstaller = useInstaller;
            return result;
        }

        /// <summary>Compares the downloaded file with the .sha256 text published beside the release asset.</summary>
        private static void VerifyChecksum(string filePath, string checksumUrl)
        {
            try
            {
                string published = DownloadText(checksumUrl);
                Match match = Regex.Match(published ?? "", "[a-fA-F0-9]{64}");
                if (!match.Success)
                    return;

                string actual;
                using (SHA256 sha = SHA256.Create())
                using (FileStream stream = File.OpenRead(filePath))
                {
                    byte[] hash = sha.ComputeHash(stream);
                    actual = BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
                }

                if (!string.Equals(actual, match.Value.ToLowerInvariant(), StringComparison.Ordinal))
                {
                    try { File.Delete(filePath); } catch { }
                    throw new InvalidOperationException("The downloaded update did not match its published checksum, so it was removed.");
                }
            }
            catch (InvalidOperationException)
            {
                throw;
            }
            catch
            {
                // A missing checksum file must not block a valid update.
            }
        }

        /// <summary>
        /// Launches a hidden helper script that waits for this process to exit, installs the update
        /// and starts LumaPresence again. Returns null when the helper started, or an error message.
        /// </summary>
        public static string Apply(string downloadedPath, bool useInstaller)
        {
            try
            {
                if (string.IsNullOrEmpty(downloadedPath) || !File.Exists(downloadedPath))
                    return "The update file is missing. Try the update again.";

                int pid = Process.GetCurrentProcess().Id;
                string appFolder = Application.StartupPath;
                string exePath = Application.ExecutablePath;
                string script = Path.Combine(Path.GetTempPath(), "LumaPresence-update-" + pid.ToString(CultureInfo.InvariantCulture) + ".ps1");

                StringBuilder ps = new StringBuilder();
                ps.AppendLine("$ErrorActionPreference = 'Stop'");
                ps.AppendLine("Start-Sleep -Milliseconds 300");
                ps.AppendLine("try { Wait-Process -Id " + pid.ToString(CultureInfo.InvariantCulture) + " -Timeout 30 -ErrorAction SilentlyContinue } catch { }");
                ps.AppendLine("Start-Sleep -Milliseconds 700");

                if (useInstaller)
                {
                    ps.AppendLine("Start-Process -FilePath " + Quote(downloadedPath) + " -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/CLOSEAPPLICATIONS' -Wait");
                    ps.AppendLine("Remove-Item -LiteralPath " + Quote(downloadedPath) + " -Force -ErrorAction SilentlyContinue");
                }
                else
                {
                    ps.AppendLine("Expand-Archive -LiteralPath " + Quote(downloadedPath) + " -DestinationPath " + Quote(appFolder) + " -Force");
                    ps.AppendLine("Remove-Item -LiteralPath " + Quote(downloadedPath) + " -Force -ErrorAction SilentlyContinue");
                }

                ps.AppendLine("Start-Process -FilePath " + Quote(exePath) + " -WorkingDirectory " + Quote(appFolder));
                ps.AppendLine("Remove-Item -LiteralPath $MyInvocation.MyCommand.Path -Force -ErrorAction SilentlyContinue");

                File.WriteAllText(script, ps.ToString(), new UTF8Encoding(false));

                ProcessStartInfo info = new ProcessStartInfo();
                info.FileName = "powershell.exe";
                info.Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + script + "\"";
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                info.WorkingDirectory = Path.GetTempPath();

                Process.Start(info);
                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }

        /// <summary>PowerShell single quoted string literal.</summary>
        private static string Quote(string value)
        {
            return "'" + (value ?? "").Replace("'", "''") + "'";
        }

        private static string FileNameFromUrl(string url)
        {
            try
            {
                string path = new Uri(url).AbsolutePath;
                string name = Path.GetFileName(path);
                return string.IsNullOrEmpty(name) ? "LumaPresence-update" : Uri.UnescapeDataString(name);
            }
            catch
            {
                return "LumaPresence-update";
            }
        }

        private static string DownloadText(string url)
        {
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = Net.UserAgent;
            request.Timeout = 10000;
            request.ReadWriteTimeout = 10000;
            request.Accept = "application/vnd.github+json, text/plain";
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

            using (WebResponse response = request.GetResponse())
            using (Stream stream = response.GetResponseStream())
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                return reader.ReadToEnd();
        }

        private static string NormalizeRepository(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return "";

            string text = value.Trim().Trim('/');
            const string prefix = "https://github.com/";
            if (text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                text = text.Substring(prefix.Length).Trim('/');
            if (text.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
                text = text.Substring(0, text.Length - 4);

            string pattern = "^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+\\z";
            return Regex.IsMatch(text, pattern) ? text : "";
        }

        private static int CompareVersions(string left, string right)
        {
            Version a, b;
            string cleanLeft = Regex.Match(left ?? "", "[0-9]+(?:\\.[0-9]+){0,3}").Value;
            string cleanRight = Regex.Match(right ?? "", "[0-9]+(?:\\.[0-9]+){0,3}").Value;
            if (!Version.TryParse(cleanLeft, out a)) a = new Version(0, 0);
            if (!Version.TryParse(cleanRight, out b)) b = new Version(0, 0);
            return a.CompareTo(b);
        }

        private static string SafeFileName(string value)
        {
            if (string.IsNullOrEmpty(value))
                value = "LumaPresence-update";

            foreach (char c in Path.GetInvalidFileNameChars())
                value = value.Replace(c, '_');

            return value;
        }
    }
}
