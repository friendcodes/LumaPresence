using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace LumaPresence
{
    /// <summary>
    /// Everything needed to find a Discord-compatible client on this machine.
    /// The stock Discord app opens a named pipe (discord-ipc-0 .. discord-ipc-9), while custom
    /// clients such as Equibop, Vesktop, Legcord, ArmCord and Dorion expose arRPC over a local
    /// WebSocket on ports 6463-6472 instead, and often open no pipe whatsoever.
    /// </summary>
    internal static class LocalDiscord
    {
        public const int FirstBridgePort = 6463;
        public const int LastBridgePort = 6472;

        private const string PipePrefix = "discord-ipc-";

        private static readonly string[] ClientProcessNames =
        {
            "Discord", "DiscordPTB", "DiscordCanary", "DiscordDevelopment",
            "Equibop", "Vesktop", "ArmCord", "Legcord", "GoofCord", "Dorion", "WebCord"
        };

        /// <summary>
        /// Named pipes that look like a Discord IPC endpoint, lowest number first.
        /// <paramref name="reliable"/> is false when the pipe directory could not be listed,
        /// in which case every pipe number is returned so the old blind scan still happens.
        /// </summary>
        public static List<int> FindPipes(out bool reliable)
        {
            List<int> found = new List<int>();
            reliable = true;

            try
            {
                foreach (string path in Directory.GetFiles(@"\\.\pipe\"))
                {
                    string name = Path.GetFileName(path);

                    if (string.IsNullOrEmpty(name))
                        continue;

                    // Some clients namespace the pipe, for example "app/discord-ipc-0".
                    int cut = name.LastIndexOf(PipePrefix, StringComparison.OrdinalIgnoreCase);
                    if (cut < 0)
                        continue;

                    int number;
                    string tail = name.Substring(cut + PipePrefix.Length);

                    if (int.TryParse(tail, NumberStyles.Integer, CultureInfo.InvariantCulture, out number)
                        && number >= 0 && number <= 9 && !found.Contains(number))
                        found.Add(number);
                }
            }
            catch
            {
                reliable = false;
            }

            if (!reliable)
            {
                found.Clear();
                for (int i = 0; i <= 9; i++)
                    found.Add(i);

                return found;
            }

            found.Sort();
            return found;
        }

        public static List<int> FindPipes()
        {
            bool reliable;
            return FindPipes(out reliable);
        }

        /// <summary>True when something is listening on a local port, checked with a short timeout.</summary>
        public static bool PortOpen(int port)
        {
            try
            {
                using (TcpClient probe = new TcpClient())
                {
                    IAsyncResult attempt = probe.BeginConnect("127.0.0.1", port, null, null);

                    if (!attempt.AsyncWaitHandle.WaitOne(250))
                        return false;

                    probe.EndConnect(attempt);
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool AnyBridgePort()
        {
            for (int port = FirstBridgePort; port <= LastBridgePort; port++)
            {
                if (PortOpen(port))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// True when any Discord-compatible client appears to be usable. This checks the things that
        /// actually matter (a live pipe or a live arRPC port) as well as process names, so custom
        /// clients are no longer reported as "Discord is not running".
        /// </summary>
        public static bool AnyClientRunning()
        {
            bool reliable;
            List<int> pipes = FindPipes(out reliable);

            if (reliable && pipes.Count > 0)
                return true;

            if (AnyBridgePort())
                return true;

            foreach (string name in ClientProcessNames)
            {
                try
                {
                    if (Process.GetProcessesByName(name).Length > 0)
                        return true;
                }
                catch
                {
                    // Some machines block process listing; treat as unknown.
                }
            }

            return false;
        }

        /// <summary>A short, honest description of what was found, used by the help page.</summary>
        public static string Describe()
        {
            bool reliable;
            List<int> pipes = FindPipes(out reliable);

            if (reliable && pipes.Count > 0)
                return "Found a Discord pipe (discord-ipc-" + pipes[0] + ").";

            for (int port = FirstBridgePort; port <= LastBridgePort; port++)
            {
                if (PortOpen(port))
                    return "Found an arRPC bridge on port " + port + " (Equibop, Vesktop or similar).";
            }

            return "No Discord pipe and no arRPC bridge found.";
        }
    }

    /// <summary>
    /// Fallback transport for Discord clients that speak arRPC over a local WebSocket instead of a
    /// named pipe. The payloads are the same JSON the pipe carries, so nothing about the presence
    /// itself changes; only the way it reaches Discord does.
    /// </summary>
    internal class ArrpcClient : IDisposable
    {
        private ClientWebSocket socket;
        private CancellationTokenSource cancel;
        private readonly object sendGate = new object();

        private string applicationId = "";
        private volatile bool ready;
        private volatile bool disposed;
        private Action closedCallback;

        public string UserName = "";
        public int Port;

        public bool IsConnected
        {
            get { return ready && !disposed && socket != null && socket.State == WebSocketState.Open; }
        }

        /// <summary>Scans the arRPC ports on a background thread and reports the outcome once.</summary>
        public void Connect(string appId, Action<bool, string> completed, Action closed)
        {
            applicationId = appId == null ? "" : appId.Trim();
            closedCallback = closed;
            cancel = new CancellationTokenSource();

            Task.Factory.StartNew(delegate { Run(completed); }, TaskCreationOptions.LongRunning);
        }

        private void Run(Action<bool, string> completed)
        {
            string lastError = null;

            for (int port = LocalDiscord.FirstBridgePort; port <= LocalDiscord.LastBridgePort; port++)
            {
                if (disposed)
                    return;

                if (!LocalDiscord.PortOpen(port))
                    continue;

                try
                {
                    if (Handshake(port))
                    {
                        Port = port;
                        ready = true;

                        if (completed != null)
                            completed(true, null);

                        ReadLoop();
                        return;
                    }
                }
                catch (Exception ex)
                {
                    lastError = ex.Message;
                }

                CloseSocket();
            }

            if (disposed)
                return;

            if (completed != null)
            {
                completed(false, string.IsNullOrEmpty(lastError)
                    ? "No Discord pipe and no arRPC bridge answered. Start Discord, or in Equibop/Vesktop turn on Settings \u2192 Discord Rich Presence, then press Connect."
                    : "The arRPC bridge refused the connection: " + lastError);
            }
        }

        private bool Handshake(int port)
        {
            ClientWebSocket ws = new ClientWebSocket();

            // arRPC only accepts connections claiming a Discord origin, exactly like the web client.
            ws.Options.SetRequestHeader("Origin", "https://discord.com");

            Uri uri = new Uri("ws://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture)
                + "/?v=1&client_id=" + Uri.EscapeDataString(applicationId) + "&encoding=json");

            if (!ws.ConnectAsync(uri, cancel.Token).Wait(4000))
            {
                try { ws.Dispose(); } catch { }
                return false;
            }

            socket = ws;

            // Both arRPC and Discord itself greet with DISPATCH/READY, which carries the user.
            for (int i = 0; i < 4; i++)
            {
                string message = Receive(6000);

                if (message == null)
                    break;

                Dictionary<string, object> frame = Json.ParseObject(message);

                if (frame == null)
                    continue;

                if (string.Equals(Json.Str(frame, "cmd"), "DISPATCH", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(Json.Str(frame, "evt"), "READY", StringComparison.OrdinalIgnoreCase))
                {
                    UserName = Json.PathStr(frame, "data", "user", "username");
                    return true;
                }
            }

            CloseSocket();
            return false;
        }

        /// <summary>Reads one whole text frame. Pass 0 to wait indefinitely.</summary>
        private string Receive(int timeoutMs)
        {
            ClientWebSocket ws = socket;

            if (ws == null)
                return null;

            StringBuilder text = new StringBuilder();
            byte[] buffer = new byte[8192];

            while (true)
            {
                Task<WebSocketReceiveResult> task = ws.ReceiveAsync(new ArraySegment<byte>(buffer), cancel.Token);

                if (timeoutMs > 0)
                {
                    // A frame that never arrives must not wedge the connect scan.
                    if (!task.Wait(timeoutMs))
                        return null;
                }
                else
                {
                    task.Wait();
                }

                WebSocketReceiveResult result = task.Result;

                if (result.MessageType == WebSocketMessageType.Close)
                    return null;

                text.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));

                if (result.EndOfMessage)
                    return text.ToString();
            }
        }

        private void ReadLoop()
        {
            try
            {
                while (!disposed && socket != null && socket.State == WebSocketState.Open)
                {
                    if (Receive(0) == null)
                        break;
                }
            }
            catch
            {
                // The client went away; handled below.
            }

            ready = false;

            if (!disposed && closedCallback != null)
                closedCallback();
        }

        /// <summary>Sends one activity. Pass null to clear the presence. Returns an error, or null on success.</summary>
        public string SetActivity(Dictionary<string, object> activity)
        {
            if (!IsConnected)
                return "The arRPC bridge is not connected.";

            Dictionary<string, object> args = new Dictionary<string, object>();
            args["pid"] = (double)CurrentProcessId();
            args["activity"] = activity;

            Dictionary<string, object> frame = new Dictionary<string, object>();
            frame["cmd"] = "SET_ACTIVITY";
            frame["args"] = args;
            frame["nonce"] = Guid.NewGuid().ToString();

            return Send(Json.Serialize(frame));
        }

        public void Clear()
        {
            if (IsConnected)
                SetActivity(null);
        }

        private static int CurrentProcessId()
        {
            try
            {
                return Process.GetCurrentProcess().Id;
            }
            catch
            {
                return 0;
            }
        }

        private string Send(string json)
        {
            try
            {
                byte[] payload = Encoding.UTF8.GetBytes(json);

                lock (sendGate)
                {
                    ClientWebSocket ws = socket;

                    if (ws == null || ws.State != WebSocketState.Open)
                        return "The arRPC bridge closed.";

                    // One send at a time is a hard rule for ClientWebSocket.
                    if (!ws.SendAsync(new ArraySegment<byte>(payload), WebSocketMessageType.Text, true, cancel.Token).Wait(5000))
                        return "Discord did not accept the update in time.";
                }

                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }

        private void CloseSocket()
        {
            ClientWebSocket old = socket;
            socket = null;
            ready = false;

            try
            {
                if (old != null)
                    old.Dispose();
            }
            catch
            {
                // Nothing useful to do.
            }
        }

        public void Dispose()
        {
            disposed = true;
            ready = false;
            closedCallback = null;

            try
            {
                if (cancel != null)
                    cancel.Cancel();
            }
            catch
            {
                // Already finished.
            }

            CloseSocket();

            try
            {
                if (cancel != null)
                    cancel.Dispose();
            }
            catch
            {
                // Already disposed.
            }

            cancel = null;
        }
    }
}
