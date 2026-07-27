using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading.Tasks;

namespace LumaPresence
{
    /// <summary>
    /// Tiny append only log for connection attempts. DiscordRPC.dll keeps its own log, but it says
    /// nothing about our own transports, and "could not reach Discord" on its own is useless when
    /// several clients (Discord, Equibop, Vesktop) each behave differently.
    /// </summary>
    internal static class Diag
    {
        private static readonly object gate = new object();

        public static string FilePath
        {
            get { return Path.Combine(Path.Combine(AppState.FolderPath, "logs"), "connect.log"); }
        }

        public static void Log(string message)
        {
            try
            {
                string folder = Path.Combine(AppState.FolderPath, "logs");
                Directory.CreateDirectory(folder);
                string file = Path.Combine(folder, "connect.log");

                lock (gate)
                {
                    try
                    {
                        FileInfo info = new FileInfo(file);

                        // Never let the log grow without bound.
                        if (info.Exists && info.Length > 256 * 1024)
                            info.Delete();
                    }
                    catch
                    {
                        // A locked log file must not break connecting.
                    }

                    File.AppendAllText(file, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
                        + "  " + (message == null ? "" : message) + Environment.NewLine);
                }
            }
            catch
            {
                // Logging is best effort by design.
            }
        }
    }

    /// <summary>
    /// Speaks the Discord IPC protocol over a named pipe directly, without DiscordRPC.dll.
    ///
    /// Why: arRPC based clients (Equibop, Vesktop, Legcord, ArmCord) do serve discord-ipc-0, but they
    /// implement only the parts of the protocol that matter to them, and the library's stricter
    /// handshake fails against that. The wire format is trivial, so owning it removes the whole class
    /// of "could not reach Discord on that pipe" failures and lets us log the actual reason.
    ///
    /// Frame layout, repeated: int32 opcode, int32 payload length, UTF-8 JSON payload (little endian).
    /// </summary>
    internal class IpcClient : IDisposable
    {
        private const int OpHandshake = 0;
        private const int OpFrame = 1;
        private const int OpClose = 2;
        private const int OpPing = 3;
        private const int OpPong = 4;

        private const int MaxPayloadBytes = 1024 * 1024;

        private NamedPipeClientStream stream;
        private readonly object sendGate = new object();
        private volatile bool ready;
        private volatile bool disposed;
        private Action closedCallback;

        public string UserName = "";
        public int Pipe = -1;

        public bool IsConnected
        {
            get
            {
                NamedPipeClientStream current = stream;
                return ready && !disposed && current != null && current.IsConnected;
            }
        }

        /// <summary>Opens one pipe and completes the handshake. Returns null on success, or a reason to show the user.</summary>
        public string TryConnect(int pipe, string applicationId)
        {
            CloseStream();

            ready = false;
            UserName = "";
            Pipe = pipe;

            string name = "discord-ipc-" + pipe;

            try
            {
                NamedPipeClientStream candidate = new NamedPipeClientStream(
                    ".", name, PipeDirection.InOut, PipeOptions.Asynchronous);

                // A missing pipe fails fast, so walking every pipe stays cheap.
                candidate.Connect(2000);
                stream = candidate;
            }
            catch (Exception ex)
            {
                Diag.Log("ipc " + name + ": no pipe (" + ex.GetType().Name + ": " + ex.Message + ")");
                CloseStream();
                return "Nothing is listening on " + name + ".";
            }

            Diag.Log("ipc " + name + ": pipe opened, sending handshake for application " + applicationId);

            Dictionary<string, object> hello = new Dictionary<string, object>();
            hello["v"] = (double)1;
            hello["client_id"] = applicationId;

            string sendError = SendFrame(OpHandshake, Json.Serialize(hello));

            if (sendError != null)
            {
                Diag.Log("ipc " + name + ": handshake could not be sent (" + sendError + ")");
                CloseStream();
                return "Discord refused the handshake on " + name + ".";
            }

            DateTime deadline = DateTime.UtcNow.AddSeconds(8);

            while (DateTime.UtcNow < deadline)
            {
                int op;
                string payload;
                string readError = ReadFrame(2000, out op, out payload);

                if (readError != null)
                {
                    Diag.Log("ipc " + name + ": read failed (" + readError + ")");
                    CloseStream();
                    return "Lost the connection on " + name + ": " + readError;
                }

                if (payload == null)
                    continue; // Nothing yet; keep waiting until the deadline.

                if (op == OpPing)
                {
                    SendFrame(OpPong, payload);
                    continue;
                }

                if (op == OpClose)
                {
                    string closeReason = ReasonFrom(payload);
                    Diag.Log("ipc " + name + ": closed during handshake (" + closeReason + ")");
                    CloseStream();
                    return "Discord closed " + name + ": " + closeReason;
                }

                if (op != OpFrame)
                    continue;

                Dictionary<string, object> frame = Json.ParseObject(payload);
                string evt = Json.Str(frame, "evt");

                if (string.Equals(evt, "READY", StringComparison.OrdinalIgnoreCase))
                {
                    UserName = Json.PathStr(frame, "data", "user", "username");
                    ready = true;

                    Diag.Log("ipc " + name + ": READY as "
                        + (string.IsNullOrEmpty(UserName) ? "(unnamed user)" : UserName));

                    return null;
                }

                if (string.Equals(evt, "ERROR", StringComparison.OrdinalIgnoreCase))
                {
                    string message = Json.PathStr(frame, "data", "message");

                    if (string.IsNullOrEmpty(message))
                        message = "the client rejected this application id";

                    Diag.Log("ipc " + name + ": error during handshake (" + message + ")");
                    CloseStream();
                    return "Discord said: " + message;
                }
            }

            Diag.Log("ipc " + name + ": no READY within 8 seconds");
            CloseStream();
            return name + " never sent a READY reply.";
        }

        /// <summary>Starts the background reader that notices the client going away.</summary>
        public void StartReader(Action closed)
        {
            closedCallback = closed;

            Task.Factory.StartNew(delegate
            {
                ReadLoop();
            }, TaskCreationOptions.LongRunning);
        }

        private void ReadLoop()
        {
            while (!disposed && IsConnected)
            {
                int op;
                string payload;
                string error = ReadFrame(0, out op, out payload);

                if (error != null)
                {
                    Diag.Log("ipc: connection ended (" + error + ")");
                    break;
                }

                if (payload == null)
                    break;

                if (op == OpPing)
                {
                    SendFrame(OpPong, payload);
                    continue;
                }

                if (op == OpClose)
                {
                    Diag.Log("ipc: client closed the connection (" + ReasonFrom(payload) + ")");
                    break;
                }
            }

            ready = false;

            Action callback = closedCallback;

            if (!disposed && callback != null)
            {
                try
                {
                    callback();
                }
                catch
                {
                    // The owner may already be tearing down.
                }
            }
        }

        /// <summary>Sends the presence. Returns null on success, or an error message.</summary>
        public string SetActivity(Dictionary<string, object> activity)
        {
            Dictionary<string, object> args = new Dictionary<string, object>();
            args["pid"] = (double)CurrentProcessId();
            args["activity"] = activity;

            Dictionary<string, object> command = new Dictionary<string, object>();
            command["cmd"] = "SET_ACTIVITY";
            command["args"] = args;
            command["nonce"] = Guid.NewGuid().ToString();

            if (!IsConnected)
                return "Not connected to Discord yet.";

            string error = SendFrame(OpFrame, Json.Serialize(command));

            if (error != null)
                Diag.Log("ipc: SET_ACTIVITY failed (" + error + ")");

            return error;
        }

        /// <summary>Removes the presence, ignoring any failure.</summary>
        public void Clear()
        {
            try
            {
                if (IsConnected)
                    SetActivity(null);
            }
            catch
            {
                // Clearing on the way out is optional.
            }
        }

        private static int CurrentProcessId()
        {
            try
            {
                return System.Diagnostics.Process.GetCurrentProcess().Id;
            }
            catch
            {
                return 0;
            }
        }

        private static string ReasonFrom(string payload)
        {
            try
            {
                Dictionary<string, object> frame = Json.ParseObject(payload);
                string message = Json.Str(frame, "message");

                if (!string.IsNullOrEmpty(message))
                    return message;
            }
            catch
            {
                // Fall through to the raw text.
            }

            return string.IsNullOrEmpty(payload) ? "no reason given" : payload;
        }

        private string SendFrame(int op, string json)
        {
            NamedPipeClientStream current = stream;

            if (current == null || !current.IsConnected)
                return "the pipe is closed";

            byte[] body = Encoding.UTF8.GetBytes(json == null ? "" : json);
            byte[] frame = new byte[8 + body.Length];

            Buffer.BlockCopy(BitConverter.GetBytes(op), 0, frame, 0, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(body.Length), 0, frame, 4, 4);
            Buffer.BlockCopy(body, 0, frame, 8, body.Length);

            try
            {
                // One writer at a time: the reader thread can send pongs while the UI updates presence.
                lock (sendGate)
                {
                    current.Write(frame, 0, frame.Length);
                    current.Flush();
                }

                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }

        /// <summary>
        /// Reads one frame. Returns an error message on failure. On a clean timeout it returns null
        /// with a null payload so the caller can decide whether to keep waiting.
        /// </summary>
        private string ReadFrame(int timeoutMs, out int op, out string payload)
        {
            op = -1;
            payload = null;

            byte[] header = new byte[8];
            bool timedOut;
            string error = ReadExact(header, 8, timeoutMs, out timedOut);

            if (error != null)
                return error;

            if (timedOut)
                return null;

            op = BitConverter.ToInt32(header, 0);
            int length = BitConverter.ToInt32(header, 4);

            if (length < 0 || length > MaxPayloadBytes)
                return "the reply was malformed";

            if (length == 0)
            {
                payload = "";
                return null;
            }

            byte[] body = new byte[length];

            // The header already arrived, so the body must follow: never abandon it half read.
            error = ReadExact(body, length, timeoutMs > 0 ? 10000 : 0, out timedOut);

            if (error != null)
                return error;

            if (timedOut)
                return "the reply was cut short";

            payload = Encoding.UTF8.GetString(body);
            return null;
        }

        private string ReadExact(byte[] buffer, int count, int timeoutMs, out bool timedOut)
        {
            timedOut = false;
            int offset = 0;

            while (offset < count)
            {
                NamedPipeClientStream current = stream;

                if (current == null)
                    return "the pipe is closed";

                try
                {
                    IAsyncResult pending = current.BeginRead(buffer, offset, count - offset, null, null);

                    bool signalled = timeoutMs > 0
                        ? pending.AsyncWaitHandle.WaitOne(timeoutMs)
                        : pending.AsyncWaitHandle.WaitOne();

                    if (!signalled)
                    {
                        // Nothing arrived at all: safe to retry later. A partial frame is not.
                        if (offset == 0)
                        {
                            timedOut = true;
                            return null;
                        }

                        return "the reply was cut short";
                    }

                    int read = current.EndRead(pending);

                    if (read <= 0)
                        return "the client closed the pipe";

                    offset += read;
                }
                catch (Exception ex)
                {
                    return ex.Message;
                }
            }

            return null;
        }

        private void CloseStream()
        {
            NamedPipeClientStream old = stream;
            stream = null;
            ready = false;

            try
            {
                if (old != null)
                    old.Dispose();
            }
            catch
            {
                // Disposing a broken pipe can throw; there is nothing left to do.
            }
        }

        public void Dispose()
        {
            disposed = true;
            closedCallback = null;
            CloseStream();
        }
    }
}
