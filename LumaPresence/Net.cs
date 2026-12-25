using System;
using System.IO;
using System.Net;
using System.Text;

namespace LumaPresence
{
    /// <summary>Small, dependency free HTTP helper used by metadata import, update checks and the image cache.</summary>
    internal static class Net
    {
        public const string UserAgent = "LumaPresence/" + Program.VersionText + " (local desktop application)";

        static Net()
        {
            try
            {
                // Only modern TLS. Older protocol versions are not needed by any catalogue.
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;

                // Keep the connection pool small so idle sockets do not pile up.
                ServicePointManager.DefaultConnectionLimit = 4;
                ServicePointManager.Expect100Continue = false;
            }
            catch
            {
                // Non fatal.
            }
        }

        public static string Escape(string value)
        {
            return Uri.EscapeDataString(value == null ? "" : value.Trim());
        }

        public static string GetString(string url)
        {
            HttpWebRequest request = CreateRequest(url, "GET", 10000);
            return ReadResponse(request);
        }

        public static string PostJson(string url, string json)
        {
            HttpWebRequest request = CreateRequest(url, "POST", 10000);
            request.ContentType = "application/json";

            byte[] payload = Encoding.UTF8.GetBytes(json == null ? "" : json);
            request.ContentLength = payload.Length;

            using (Stream stream = request.GetRequestStream())
                stream.Write(payload, 0, payload.Length);

            return ReadResponse(request);
        }

        public static byte[] GetBytes(string url)
        {
            return GetBytes(url, 1024 * 1024, 10000);
        }

        /// <summary>Downloads a small file with a hard size limit, so a huge reply cannot exhaust memory.</summary>
        public static byte[] GetBytes(string url, int maxBytes, int timeoutMs)
        {
            HttpWebRequest request = CreateRequest(url, "GET", timeoutMs);

            using (WebResponse response = request.GetResponse())
            using (Stream stream = response.GetResponseStream())
            using (MemoryStream buffer = new MemoryStream())
            {
                if (stream == null)
                    return new byte[0];

                byte[] chunk = new byte[8192];
                int read;
                int total = 0;

                while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
                {
                    total += read;

                    if (total > maxBytes)
                        throw new IOException("The download was too large.");

                    buffer.Write(chunk, 0, read);
                }

                return buffer.ToArray();
            }
        }

        private static HttpWebRequest CreateRequest(string url, string method, int timeoutMs)
        {
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
            request.Method = method;
            request.UserAgent = UserAgent;
            request.Accept = "application/json, text/plain, image/*, */*";
            request.Timeout = timeoutMs;
            request.ReadWriteTimeout = timeoutMs;
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            request.KeepAlive = false;

            return request;
        }

        private static string ReadResponse(HttpWebRequest request)
        {
            try
            {
                using (WebResponse response = request.GetResponse())
                using (Stream stream = response.GetResponseStream())
                {
                    if (stream == null)
                        return "";

                    using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                        return reader.ReadToEnd();
                }
            }
            catch (WebException ex)
            {
                // Some APIs return useful JSON alongside a 4xx status.
                if (ex.Response != null)
                {
                    using (Stream stream = ex.Response.GetResponseStream())
                    {
                        if (stream != null)
                        {
                            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                                return reader.ReadToEnd();
                        }
                    }
                }

                throw;
            }
        }

        public static void OpenInBrowser(string url)
        {
            try
            {
                if (string.IsNullOrEmpty(url))
                    return;

                // Never hand an arbitrary string to the shell: a value like "cmd.exe" or a local path
                // coming from a preset, a scraped result or an imported config would otherwise be run.
                Uri parsed;
                if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out parsed))
                    return;

                if (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps)
                    return;

                System.Diagnostics.Process.Start(parsed.AbsoluteUri);
            }
            catch
            {
                // No default browser, or the user cancelled the shell prompt.
            }
        }

        /// <summary>True when the text looks like a direct link to an image file.</summary>
        public static bool LooksLikeImageUrl(string value)
        {
            if (string.IsNullOrEmpty(value))
                return false;

            string text = value.Trim().ToLowerInvariant();

            return text.StartsWith("http://", StringComparison.Ordinal)
                || text.StartsWith("https://", StringComparison.Ordinal);
        }
    }
}
