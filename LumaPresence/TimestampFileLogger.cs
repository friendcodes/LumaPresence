using DiscordRPC.Logging;
using System;
using System.IO;
using System.Text;

namespace LumaPresence
{
    /// <summary>
    /// Small file logger for the Discord RPC library. It defaults to warnings and errors only,
    /// so normal use writes nothing to disk, and it keeps at most a couple of small files.
    /// </summary>
    public class TimestampFileLogger : ILogger
    {
        public LogLevel Level { get; set; }
        public string LogsPath { get; set; }

        private const long MaxFileBytes = 512 * 1024;
        private readonly object fileLock = new object();
        private readonly string logFile;

        public TimestampFileLogger(string path)
            : this(path, LogLevel.Warning) { }

        public TimestampFileLogger(string path, LogLevel level)
        {
            Level = level;
            LogsPath = path;
            logFile = Path.Combine(path, "rpc.log");

            try
            {
                Directory.CreateDirectory(path);

                foreach (string old in Directory.GetFiles(path, "*.log"))
                {
                    if (string.Equals(old, logFile, StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (File.GetLastWriteTimeUtc(old) < DateTime.UtcNow.AddDays(-14))
                        File.Delete(old);
                }
            }
            catch
            {
                // Logging setup must never stop the app.
            }
        }

        private void Write(string logType, LogLevel logLevel, string message, object[] args)
        {
            if (Level > logLevel)
                return;

            lock (fileLock)
            {
                try
                {
                    if (File.Exists(logFile) && new FileInfo(logFile).Length > MaxFileBytes)
                        File.Delete(logFile);

                    string line = "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + logType + ": "
                        + (args != null && args.Length > 0 ? string.Format(message, args) : message)
                        + Environment.NewLine;

                    File.AppendAllText(logFile, line, Encoding.UTF8);
                }
                catch
                {
                    // Best effort only.
                }
            }
        }

        public void Trace(string message, params object[] args)
        {
            Write("TRACE", LogLevel.Trace, message, args);
        }

        public void Info(string message, params object[] args)
        {
            Write(" INFO", LogLevel.Info, message, args);
        }

        public void Warning(string message, params object[] args)
        {
            Write(" WARN", LogLevel.Warning, message, args);
        }

        public void Error(string message, params object[] args)
        {
            Write("ERROR", LogLevel.Error, message, args);
        }
    }
}
