using System;
using System.IO;
using System.Net;
using System.Text;

namespace LumaPresence
{
    /// <summary>Small, dependency free HTTP helper used by the metadata import and the image cache.</summary>
    internal static class Net
    {
        public const string UserAgent = "LumaPresence-Kitazilla/2.0 (+https://github.com/kitazilla)";

        static Net()
        {
            try
            {
                // Several of the catalogues are TLS 1.2 only.
                ServicePointManager.SecurityProtocol =
                    SecurityProtocolType.Tls12 | (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
            }
            catch
            {
                // Older frameworks may not know every value; the default is then used.
            }

            try
            {
                ServicePointManager.DefaultConnectionLimit = 8;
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
            HttpWebRequest request = CreateRequest(url, "GET");
            return ReadResponse(request);
        }

        public static string PostJson(string url, string json)
        {
            HttpWebRequest request = CreateRequest(url, "POST");
            request.ContentType = "application/json";

            byte[] payload = Encoding.UTF8.GetBytes(json == null ? "" : json);
            request.ContentLength = payload.Length;

            using (Stream stream = request.GetRequestStream())
                stream.Write(payload, 0, payload.Length);

            return ReadResponse(request);
        }

        public static byte[] GetBytes(string url)
        {
            HttpWebRequest request = CreateRequest(url, "GET");

            using (WebResponse response = request.GetResponse())
            using (Stream stream = response.GetResponseStream())
            using (MemoryStream buffer = new MemoryStream())
            {
                if (stream == null)
                    return new byte[0];

                byte[] chunk = new byte[8192];
                int read;

                while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
                    buffer.Write(chunk, 0, read);

                return buffer.ToArray();
            }
        }

        private static HttpWebRequest CreateRequest(string url, string method)
        {
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
            request.Method = method;
            request.UserAgent = UserAgent;
            request.Accept = "application/json, text/plain, image/*, */*";
            request.Timeout = 15000;
            request.ReadWriteTimeout = 15000;
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            request.KeepAlive = true;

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
