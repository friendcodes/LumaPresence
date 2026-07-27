using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;

namespace LumaPresence
{
    internal sealed class ReleaseInfo
    {
        public string Version = "";
        public string PageUrl = "";
        public string DownloadUrl = "";
        public string AssetName = "";
        public bool IsPrerelease;
    }

    internal static class UpdateService
    {
        public static ReleaseInfo Check(string repository, bool includePrereleases)
        {
            string clean = NormalizeRepository(repository);
            if (clean.Length == 0) throw new InvalidOperationException("Enter a GitHub repository as owner/name in Settings.");
            string endpoint = "https://api.github.com/repos/" + clean + "/releases";
            string body = DownloadText(endpoint);
            List<object> releases = Json.Arr(Json.Parse(body));
            if (releases == null) throw new InvalidOperationException("GitHub returned an unexpected response.");
            foreach (object value in releases)
            {
                Dictionary<string, object> release = Json.Obj(value);
                if (release == null || Json.Bool(release, "draft", false)) continue;
                bool prerelease = Json.Bool(release, "prerelease", false);
                if (prerelease && !includePrereleases) continue;
                string tag = Json.Str(release, "tag_name").TrimStart('v', 'V');
                if (CompareVersions(tag, Program.VersionText) <= 0) return null;
                ReleaseInfo result = new ReleaseInfo();
                result.Version = tag;
                result.PageUrl = Json.Str(release, "html_url");
                result.IsPrerelease = prerelease;
                List<object> assets = Json.Arr(Json.Get(release, "assets"));
                if (assets != null)
                {
                    foreach (object assetValue in assets)
                    {
                        Dictionary<string, object> asset = Json.Obj(assetValue);
                        string name = Json.Str(asset, "name");
                        if (name.EndsWith("-portable.zip", StringComparison.OrdinalIgnoreCase) || name.EndsWith("-setup.exe", StringComparison.OrdinalIgnoreCase))
                        {
                            result.AssetName = name;
                            result.DownloadUrl = Json.Str(asset, "browser_download_url");
                            if (name.EndsWith("-setup.exe", StringComparison.OrdinalIgnoreCase)) break;
                        }
                    }
                }
                return result;
            }
            return null;
        }

        public static string Download(ReleaseInfo release)
        {
            if (release == null || string.IsNullOrEmpty(release.DownloadUrl)) throw new InvalidOperationException("This release has no Windows download. Open the release page instead.");
            string folder = Path.Combine(AppState.FolderPath, "Updates");
            Directory.CreateDirectory(folder);
            string fileName = SafeFileName(string.IsNullOrEmpty(release.AssetName) ? "LumaPresence-update" : release.AssetName);
            string path = Path.Combine(folder, fileName);
            using (WebClient client = CreateClient()) client.DownloadFile(release.DownloadUrl, path);
            return path;
        }

        public static void OpenDownloadedFile(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }

        private static string DownloadText(string url)
        {
            using (WebClient client = CreateClient()) return client.DownloadString(url);
        }

        private static WebClient CreateClient()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            WebClient client = new WebClient();
            client.Headers[HttpRequestHeader.UserAgent] = "LumaPresence/" + Program.VersionText;
            client.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
            return client;
        }

        private static string NormalizeRepository(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "";
            string text = value.Trim().Trim('/');
            const string prefix = "https://github.com/";
            if (text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) text = text.Substring(prefix.Length).Trim('/');
            string pattern = "^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+" + ((char)36).ToString();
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
            foreach (char c in Path.GetInvalidFileNameChars()) value = value.Replace(c, '_');
            return value;
        }
    }
}
