using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using DiscordRPC;
using DiscordRPC.Logging;
using DButton = DiscordRPC.Button;

namespace LumaPresence
{
    internal enum RpcStatus
    {
        Disconnected,
        Connecting,
        Connected,
        Error
    }

    /// <summary>
    /// Owns the Discord connection. All heavy work happens inside the RPC library's own thread,
    /// the service itself only keeps one lightweight reconnect timer alive and only while it is needed.
    /// </summary>
    internal class PresenceService : IDisposable
    {
        private DiscordRpcClient client;
        private readonly Control owner;
        private readonly Timer reconnectTimer;
        private readonly Timer pumpTimer;
        private int reconnectDelaySeconds = 5;
        private DateTime connectStartedAt = DateTime.UtcNow;
        private bool waitingForReady;
        private bool disposed;

        // What the user asked for, so a failed attempt can be retried sensibly.
        private string activeApplicationId = AppState.DefaultApplicationId;
        private int requestedPipe = -1;
        // The pipes found for the current connection attempt.
        private readonly List<int> pipeQueue = new List<int>();

        // The ordered plan for this connection: library pipe, then our own pipe client, then arRPC.
        // Kind 0 = DiscordRPC.dll on a pipe, 1 = our own IPC client on a pipe, 2 = arRPC WebSocket.
        private readonly List<int> attemptKinds = new List<int>();
        private readonly List<int> attemptPipes = new List<int>();
        private int attemptIndex = -1;
        private string lastFailure = "";
        private bool stoppedByUser;

        // Our own named pipe client, used when DiscordRPC.dll cannot handshake with the client.
        private IpcClient ipc;
        private bool usingIpc;

        // arRPC WebSocket fallback, used by clients that open no named pipe at all.
        private ArrpcClient bridge;
        private bool usingBridge;

        public readonly DateTime AppStarted = DateTime.UtcNow;
        public DateTime ConnectedAt = DateTime.UtcNow;
        public DateTime LastUpdatedAt = DateTime.UtcNow;

        public RpcStatus Status = RpcStatus.Disconnected;
        public string StatusMessage = "Not connected";
        public string DiscordUser = "";

        /// <summary>Raised on the UI thread whenever the status text or state changes.</summary>
        public event EventHandler StatusChanged;

        public PresenceService(Control owner)
        {
            this.owner = owner;

            reconnectTimer = new Timer();
            reconnectTimer.Interval = 5000;
            reconnectTimer.Tick += OnReconnectTick;

            // This timer only watches for a handshake timeout while a connection is pending.
            pumpTimer = new Timer();
            pumpTimer.Interval = 500;
            pumpTimer.Tick += OnPumpTick;
        }

        public bool IsRunning
        {
            get
            {
                if (usingIpc)
                    return ipc != null && ipc.IsConnected;

                if (usingBridge)
                    return bridge != null && bridge.IsConnected;

                return client != null && !client.IsDisposed;
            }
        }

        private void Report(RpcStatus status, string message)
        {
            Status = status;
            StatusMessage = message;

            RunOnUi(delegate
            {
                if (StatusChanged != null)
                    StatusChanged(this, EventArgs.Empty);
            });
        }

        private void RunOnUi(MethodInvoker action)
        {
            try
            {
                if (owner == null || owner.IsDisposed)
                    return;

                if (owner.InvokeRequired)
                {
                    if (owner.IsHandleCreated)
                        owner.BeginInvoke(action);
                }
                else
                {
                    action();
                }
            }
            catch
            {
                // The window can disappear between the check and the call.
            }
        }

        /// <summary>Connects using the given application id. Returns false when the connection could not be started.</summary>
        public bool Connect(string applicationId, int pipe)
        {
            string id = (applicationId == null ? "" : applicationId.Trim());

            // An empty or malformed box falls back to the built in application rather than failing.
            if (id.Length < 17 || id.Length > 20 || !IsDigits(id))
                id = AppState.DefaultApplicationId;

            activeApplicationId = id;
            requestedPipe = pipe < 0 ? -1 : pipe;
            reconnectDelaySeconds = 5;
            lastFailure = "";
            stoppedByUser = false;

            pipeQueue.Clear();
            attemptKinds.Clear();
            attemptPipes.Clear();
            attemptIndex = -1;

            if (requestedPipe >= 0)
            {
                pipeQueue.Add(requestedPipe);
            }
            else
            {
                pipeQueue.AddRange(LocalDiscord.FindPipes());

                // No pipe was found. Probe the common ones directly, because some clients
                // create their pipe after the directory listing and others hide it.
                if (pipeQueue.Count == 0)
                {
                    for (int candidate = 0; candidate <= 3; candidate++)
                        pipeQueue.Add(candidate);
                }
            }

            Diag.Log("connect: application " + activeApplicationId
                + ", pipe setting " + (requestedPipe < 0 ? "automatic" : requestedPipe.ToString())
                + ", pipes to try " + (pipeQueue.Count == 0 ? "none" : string.Join(",", pipeQueue.ConvertAll(delegate (int p) { return p.ToString(); }).ToArray())));

            // 1. Our own pipe client first. It speaks the same protocol as DiscordRPC.dll but also
            //    works with arRPC based clients (Equibop, Vesktop) that reject the library handshake.
            foreach (int found in pipeQueue)
            {
                attemptKinds.Add(1);
                attemptPipes.Add(found);
            }

            // 2. DiscordRPC.dll as a fallback. With -1 it scans every pipe itself.
            attemptKinds.Add(0);
            attemptPipes.Add(requestedPipe);

            // 3. The arRPC WebSocket bridge on 6463-6472, for clients that open no pipe at all.
            attemptKinds.Add(2);
            attemptPipes.Add(-1);

            return RunNextAttempt();
        }

        /// <summary>Runs the next transport in the plan, or gives up and schedules a retry.</summary>
        private bool RunNextAttempt()
        {
            if (disposed || stoppedByUser)
                return false;

            attemptIndex++;

            if (attemptIndex >= attemptKinds.Count)
            {
                Report(RpcStatus.Error, string.IsNullOrEmpty(lastFailure)
                    ? "No Discord client answered. Start Discord, or enable Rich Presence in Equibop/Vesktop, then try again."
                    : lastFailure);

                Diag.Log("connect: every transport failed. Last reason: " + lastFailure);
                ScheduleReconnect();
                return false;
            }

            int kind = attemptKinds[attemptIndex];
            int targetPipe = attemptPipes[attemptIndex];

            if (kind == 0)
                return StartClient(targetPipe);

            if (kind == 1)
                return StartOwnIpc(targetPipe);

            return StartBridge();
        }

        /// <summary>Connects with our own named pipe client, bypassing DiscordRPC.dll entirely.</summary>
        private bool StartOwnIpc(int targetPipe)
        {
            StopInternal(false);
            StopIpc();

            Report(RpcStatus.Connecting, "Talking to discord-ipc-" + targetPipe + " directly...");

            IpcClient candidate = new IpcClient();
            ipc = candidate;

            Task.Factory.StartNew(delegate
            {
                string error = candidate.TryConnect(targetPipe, activeApplicationId);

                // A newer attempt (or a shutdown) may have replaced this one while we waited.
                if (disposed || !ReferenceEquals(ipc, candidate))
                {
                    candidate.Dispose();
                    return;
                }

                if (error != null)
                {
                    candidate.Dispose();
                    HandleAttemptFailed(error);
                    return;
                }

                candidate.StartReader(OnIpcClosed);

                usingIpc = true;
                waitingForReady = false;
                reconnectDelaySeconds = 5;
                ConnectedAt = DateTime.UtcNow;
                DiscordUser = candidate.UserName;

                Report(RpcStatus.Connected, string.IsNullOrEmpty(DiscordUser)
                    ? "Connected on pipe " + targetPipe
                    : "Connected as " + DiscordUser);

                RunOnUi(delegate { Apply(AppState.Current); });
            }, TaskCreationOptions.LongRunning);

            return true;
        }

        private void OnIpcClosed()
        {
            if (disposed || !usingIpc)
                return;

            usingIpc = false;
            DiscordUser = "";
            Report(RpcStatus.Error, "Discord closed the connection.");
            ScheduleReconnect();
        }

        private void StopIpc()
        {
            IpcClient old = ipc;
            ipc = null;
            usingIpc = false;

            try
            {
                if (old != null)
                {
                    old.Clear();
                    old.Dispose();
                }
            }
            catch
            {
                // Closing a half-open pipe can throw; nothing useful to do.
            }
        }

        /// <summary>Opens the arRPC WebSocket bridge on ports 6463-6472.</summary>
        private bool StartBridge()
        {
            StopInternal(false);
            StopIpc();
            StopBridge();

            if (!LocalDiscord.AnyBridgePort())
            {
                HandleAttemptFailed("No Discord pipe answered and nothing is listening on the arRPC bridge (ports 6463-6472). "
                    + "In Equibop or Vesktop, enable Rich Presence in settings and restart the client.");
                return false;
            }

            Report(RpcStatus.Connecting, "Connecting through the arRPC bridge...");

            ArrpcClient candidate = new ArrpcClient();
            bridge = candidate;
            candidate.Connect(activeApplicationId,
                delegate(bool connected, string error)
                {
                    if (ReferenceEquals(bridge, candidate))
                        OnBridgeResult(connected, error);
                },
                delegate
                {
                    if (ReferenceEquals(bridge, candidate))
                        OnBridgeClosed();
                });
            return true;
        }

        private void OnBridgeResult(bool connected, string error)
        {
            if (disposed)
                return;

            if (!connected)
            {
                usingBridge = false;
                Report(RpcStatus.Error, error);
                ScheduleReconnect();
                return;
            }

            usingBridge = true;
            waitingForReady = false;
            reconnectDelaySeconds = 5;
            ConnectedAt = DateTime.UtcNow;
            DiscordUser = bridge == null ? "" : bridge.UserName;

            Report(RpcStatus.Connected, string.IsNullOrEmpty(DiscordUser)
                ? "Connected through arRPC"
                : "Connected as " + DiscordUser);

            RunOnUi(delegate { Apply(AppState.Current); });
        }

        private void OnBridgeClosed()
        {
            if (disposed || !usingBridge)
                return;

            usingBridge = false;
            DiscordUser = "";
            Report(RpcStatus.Error, "Discord closed the arRPC bridge.");
            ScheduleReconnect();
        }

        private void StopBridge()
        {
            ArrpcClient old = bridge;
            bridge = null;
            usingBridge = false;

            try
            {
                if (old != null)
                {
                    old.Clear();
                    old.Dispose();
                }
            }
            catch
            {
                // Closing a half-open socket can throw; nothing useful to do.
            }
        }

        /// <summary>
        /// Opens one client on one pipe. This mirrors the original (working) LumaPresence startup path
        /// exactly: the pipe number comes straight from the setting, and -1 lets the library scan
        /// discord-ipc-0 .. discord-ipc-9 itself. Nothing is forced to pipe 0 any more, which is why
        /// the previous build failed on Discord/Equibop installs that do not sit on ipc-0.
        /// </summary>
        private bool StartClient(int targetPipe)
        {
            StopInternal(false);

            try
            {
                client = new DiscordRpcClient(activeApplicationId, targetPipe);

                client.OnReady += OnReady;
                client.OnError += OnError;
                client.OnConnectionFailed += OnConnectionFailed;
                client.OnPresenceUpdate += OnPresenceUpdate;

                // Warnings and errors only, so a normal session writes nothing to disk.
                string logFolder = Path.Combine(AppState.FolderPath, "logs");
                client.Logger = new TimestampFileLogger(logFolder, DiscordRPC.Logging.LogLevel.Warning);

                connectStartedAt = DateTime.UtcNow;
                waitingForReady = true;

                Report(RpcStatus.Connecting, targetPipe < 0
                    ? "Looking for Discord..."
                    : "Connecting on Discord pipe " + targetPipe + "...");

                if (!client.Initialize())
                {
                    waitingForReady = false;
                    HandleAttemptFailed("Could not start the connection. Is the Discord desktop app running?");
                    return false;
                }

                RunOnUi(delegate { pumpTimer.Start(); });

                ConnectedAt = DateTime.UtcNow;
                return true;
            }
            catch (Exception ex)
            {
                HandleAttemptFailed(ex.Message);
                return false;
            }
        }

        /// <summary>Notices a handshake that never completed and moves on to the next pipe.</summary>
        private void OnPumpTick(object sender, EventArgs e)
        {
            if (!waitingForReady)
                return;

            if (Status == RpcStatus.Connected)
            {
                waitingForReady = false;
                pumpTimer.Stop();
                return;
            }

            // Give up on a silent pipe after a few seconds so the next transport can be tried.
            if (DateTime.UtcNow.Subtract(connectStartedAt).TotalSeconds > 8)
            {
                waitingForReady = false;
                pumpTimer.Stop();
                HandleAttemptFailed("Discord did not answer on that pipe.");
            }
        }

        /// <summary>
        /// One attempt failed. When the pipe setting is "Automatic" we walk pipes 0..9 explicitly
        /// before falling back to the retry timer; some clients (Equibop/arRPC, second Discord
        /// instances, Vesktop) only answer on a higher pipe number.
        /// </summary>
        private void HandleAttemptFailed(string message)
        {
            if (disposed || stoppedByUser)
                return;

            if (!string.IsNullOrEmpty(message))
                lastFailure = message;

            Diag.Log("attempt " + attemptIndex + " failed: " + message);

            // Move to the next transport in the plan. RunNextAttempt reports the final failure.
            RunOnUi(delegate { RunNextAttempt(); });
        }

        public void Stop()
        {
            stoppedByUser = true;
            waitingForReady = false;
            requestedPipe = -1;
            pipeQueue.Clear();
            attemptKinds.Clear();
            attemptPipes.Clear();
            attemptIndex = -1;
            StopIpc();
            StopBridge();
            StopInternal(true);
        }

        private void StopInternal(bool report)
        {
            RunOnUi(delegate
            {
                reconnectTimer.Stop();
                pumpTimer.Stop();
            });

            waitingForReady = false;

            DiscordRpcClient old = client;
            client = null;

            try
            {
                if (old != null && !old.IsDisposed)
                {
                    // Only a live connection can clear a presence; calling this on a dead pipe throws.
                    if (Status == RpcStatus.Connected)
                        old.ClearPresence();

                    old.Dispose();
                }
            }
            catch
            {
                // Disposing a half-open pipe can throw; nothing useful to do.
            }

            DiscordUser = "";

            if (report)
                Report(RpcStatus.Disconnected, "Not connected");
        }

        /// <summary>Pushes the given profile to Discord. Returns an error message, or null when everything went fine.</summary>
        public string Apply(PresenceProfile profile)
        {
            // Our own pipe client and the arRPC bridge both carry the raw activity payload.
            if (usingIpc)
            {
                if (ipc == null || !ipc.IsConnected)
                    return "Not connected to Discord yet.";

                string ipcError = ipc.SetActivity(BuildActivity(profile));

                if (ipcError == null)
                {
                    LastUpdatedAt = DateTime.UtcNow;
                    return null;
                }

                Report(RpcStatus.Error, ipcError);
                return ipcError;
            }

            if (usingBridge)
            {
                if (bridge == null || !bridge.IsConnected)
                    return "Not connected to Discord yet.";

                string bridgeError = bridge.SetActivity(BuildActivity(profile));

                if (bridgeError == null)
                {
                    LastUpdatedAt = DateTime.UtcNow;
                    return null;
                }

                Report(RpcStatus.Error, bridgeError);
                return bridgeError;
            }

            if (!IsRunning)
                return "Not connected to Discord yet.";

            try
            {
                RichPresence presence = Build(profile);
                client.SetPresence(presence);
                LastUpdatedAt = DateTime.UtcNow;
                return null;
            }
            catch (Exception ex)
            {
                Report(RpcStatus.Error, ex.Message);
                return ex.Message;
            }
        }

        public static string ComposeState(PresenceProfile p)
        {
            if (p == null) return "";
            string text = p.State == null ? "" : p.State.Trim();
            if (!p.ShowProgressAndPlatform) return text;
            List<string> parts = new List<string>();
            if ((p.ContentType == "TV series" || p.ContentType == "Anime") && p.EpisodeNumber > 0)
                parts.Add(p.SeasonNumber > 0 ? "S" + p.SeasonNumber + " E" + p.EpisodeNumber : "Episode " + p.EpisodeNumber);
            if (!string.IsNullOrEmpty(p.Edition)) parts.Add(p.Edition);
            if (!string.IsNullOrEmpty(p.Chapter)) parts.Add(p.Chapter);
            if (!string.IsNullOrEmpty(p.Platform) && p.Platform != "Automatic") parts.Add(p.Platform);
            if (!string.IsNullOrEmpty(p.DeviceLabel)) parts.Add(p.DeviceLabel);
            string extra = string.Join(" | ", parts.ToArray());
            if (text.Length == 0) return extra;
            return extra.Length == 0 ? text : text + " | " + extra;
        }

        private RichPresence Build(PresenceProfile p)
        {
            RichPresence presence = new RichPresence();

            presence.Name = Clip(p.ActivityName, 128);
            presence.Type = (ActivityType)p.ActivityType;
            presence.StatusDisplay = (StatusDisplayType)p.StatusDisplay;
            presence.Details = Clip(p.Details, 128);
            presence.State = Clip(ComposeState(p), 128);

            // Party (only meaningful for the "Playing" activity type)
            if (p.ActivityType == 0 && p.PartyMax > 0)
            {
                presence.Party = new Party();
                presence.Party.ID = "lumapresence-friendcodes";
                presence.Party.Size = Math.Max(1, Math.Min(p.PartySize, p.PartyMax));
                presence.Party.Max = p.PartyMax;
            }

            // Artwork: a pasted image URL is used directly as the asset key.
            Assets assets = new Assets();
            assets.LargeImageKey = NormaliseImage(p.LargeImage);
            assets.LargeImageText = Clip(p.LargeImageText, 128);
            assets.SmallImageKey = NormaliseImage(p.SmallImage);
            assets.SmallImageText = Clip(p.SmallImageText, 128);

            TrySet(delegate { assets.LargeImageUrl = NormaliseUrl(p.LargeImageLink); });
            TrySet(delegate { assets.SmallImageUrl = NormaliseUrl(p.SmallImageLink); });

            presence.Assets = assets;

            TrySet(delegate { presence.DetailsUrl = NormaliseUrl(p.DetailsUrl); });
            TrySet(delegate { presence.StateUrl = NormaliseUrl(p.StateUrl); });

            // Buttons
            List<DButton> buttons = new List<DButton>();

            if (!string.IsNullOrEmpty(p.Button1Text) && !string.IsNullOrEmpty(p.Button1Url))
            {
                DButton button = new DButton();
                button.Label = Clip(p.Button1Text, 31);
                button.Url = NormaliseUrl(p.Button1Url);
                buttons.Add(button);
            }

            if (!string.IsNullOrEmpty(p.Button2Text) && !string.IsNullOrEmpty(p.Button2Url))
            {
                DButton button = new DButton();
                button.Label = Clip(p.Button2Text, 31);
                button.Url = NormaliseUrl(p.Button2Url);
                buttons.Add(button);
            }

            if (buttons.Count > 0)
                presence.Buttons = buttons.ToArray();

            // Timestamps
            switch ((TimestampMode)p.Timestamp)
            {
                case TimestampMode.SinceAppStart:
                    presence.Timestamps = new Timestamps(AppStarted);
                    break;
                case TimestampMode.SinceConnected:
                    presence.Timestamps = new Timestamps(ConnectedAt);
                    break;
                case TimestampMode.SinceLastUpdate:
                    presence.Timestamps = Timestamps.Now;
                    break;
                case TimestampMode.LocalClock:
                    presence.Timestamps = new Timestamps(DateTime.UtcNow.Subtract(new TimeSpan(DateTime.Now.Hour, DateTime.Now.Minute, DateTime.Now.Second)));
                    break;
                case TimestampMode.Custom:
                    DateTime start = p.CustomStartValue.ToUniversalTime();

                    if (p.UseCustomEnd)
                        presence.Timestamps = new Timestamps(start, p.CustomEndValue.ToUniversalTime());
                    else
                        presence.Timestamps = new Timestamps(start);
                    break;
            }

            return presence;
        }

        /// <summary>The same presence expressed as the raw activity JSON that arRPC expects.</summary>
        private Dictionary<string, object> BuildActivity(PresenceProfile p)
        {
            Dictionary<string, object> activity = new Dictionary<string, object>();

            activity["name"] = Clip(p.ActivityName, 128);
            activity["type"] = (double)p.ActivityType;
            activity["status_display_type"] = (double)p.StatusDisplay;

            Put(activity, "details", Clip(p.Details, 128));
            Put(activity, "state", Clip(ComposeState(p), 128));
            Put(activity, "details_url", NormaliseUrl(p.DetailsUrl));
            Put(activity, "state_url", NormaliseUrl(p.StateUrl));

            Dictionary<string, object> assets = new Dictionary<string, object>();
            Put(assets, "large_image", NormaliseImage(p.LargeImage));
            Put(assets, "large_text", Clip(p.LargeImageText, 128));
            Put(assets, "small_image", NormaliseImage(p.SmallImage));
            Put(assets, "small_text", Clip(p.SmallImageText, 128));

            if (assets.Count > 0)
                activity["assets"] = assets;

            if (p.ActivityType == 0 && p.PartyMax > 0)
            {
                Dictionary<string, object> party = new Dictionary<string, object>();
                party["id"] = "lumapresence-friendcodes";
                party["size"] = new List<object>
                {
                    (double)Math.Max(1, Math.Min(p.PartySize, p.PartyMax)),
                    (double)p.PartyMax
                };

                activity["party"] = party;
            }

            List<object> buttons = new List<object>();
            AddButton(buttons, p.Button1Text, p.Button1Url);
            AddButton(buttons, p.Button2Text, p.Button2Url);

            if (buttons.Count > 0)
                activity["buttons"] = buttons;

            Dictionary<string, object> stamps = new Dictionary<string, object>();

            switch ((TimestampMode)p.Timestamp)
            {
                case TimestampMode.SinceAppStart:
                    stamps["start"] = EpochMs(AppStarted);
                    break;
                case TimestampMode.SinceConnected:
                    stamps["start"] = EpochMs(ConnectedAt);
                    break;
                case TimestampMode.SinceLastUpdate:
                    stamps["start"] = EpochMs(DateTime.UtcNow);
                    break;
                case TimestampMode.LocalClock:
                    stamps["start"] = EpochMs(DateTime.UtcNow.Subtract(
                        new TimeSpan(DateTime.Now.Hour, DateTime.Now.Minute, DateTime.Now.Second)));
                    break;
                case TimestampMode.Custom:
                    stamps["start"] = EpochMs(p.CustomStartValue.ToUniversalTime());

                    if (p.UseCustomEnd)
                        stamps["end"] = EpochMs(p.CustomEndValue.ToUniversalTime());
                    break;
            }

            if (stamps.Count > 0)
                activity["timestamps"] = stamps;

            return activity;
        }

        private static void Put(Dictionary<string, object> target, string key, string value)
        {
            if (!string.IsNullOrEmpty(value))
                target[key] = value;
        }

        private static void AddButton(List<object> buttons, string label, string url)
        {
            string text = Clip(label, 31);
            string link = NormaliseUrl(url);

            if (text.Length == 0 || link.Length == 0)
                return;

            Dictionary<string, object> button = new Dictionary<string, object>();
            button["label"] = text;
            button["url"] = link;
            buttons.Add(button);
        }

        private static double EpochMs(DateTime moment)
        {
            DateTime utc = moment.Kind == DateTimeKind.Utc ? moment : moment.ToUniversalTime();
            return Math.Floor(utc.Subtract(new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds);
        }

        private static void TrySet(MethodInvoker action)
        {
            try
            {
                action();
            }
            catch
            {
                // The library validates URLs itself; a bad value simply stays unset.
            }
        }

        private static string Clip(string text, int max)
        {
            if (string.IsNullOrEmpty(text))
                return "";

            string trimmed = text.Trim();
            return trimmed.Length <= max ? trimmed : trimmed.Substring(0, max);
        }

        /// <summary>Accepts either an uploaded asset name or a plain image URL.</summary>
        private static string NormaliseImage(string value)
        {
            if (string.IsNullOrEmpty(value))
                return "";

            string text = value.Trim();

            if (text.StartsWith("//", StringComparison.Ordinal))
                text = "https:" + text;

            if (text.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
                text = "https://" + text;

            return text;
        }

        private static string NormaliseUrl(string value)
        {
            if (string.IsNullOrEmpty(value))
                return "";

            string text = value.Trim();

            if (text.Length == 0)
                return "";

            if (!text.Contains("://"))
                text = "https://" + text;

            return text;
        }

        private static bool IsDigits(string text)
        {
            foreach (char c in text)
            {
                if (!char.IsDigit(c))
                    return false;
            }

            return true;
        }

        // ---------- reconnect ----------

        private void ScheduleReconnect()
        {
            if (disposed || stoppedByUser || !AppState.Options.AutoReconnect)
                return;

            reconnectDelaySeconds = Math.Min(60, Math.Max(5, reconnectDelaySeconds));

            // A WinForms timer only ticks on the thread that started it, and these callbacks arrive
            // on the RPC library's own thread, so the retry has to be armed on the UI thread.
            RunOnUi(delegate
            {
                if (disposed)
                    return;

                reconnectTimer.Interval = reconnectDelaySeconds * 1000;
                reconnectTimer.Stop();
                reconnectTimer.Start();
            });
        }

        private void OnReconnectTick(object sender, EventArgs e)
        {
            reconnectTimer.Stop();

            if (disposed || stoppedByUser || !AppState.Options.AutoReconnect || Status == RpcStatus.Connected)
                return;

            // Gentle backoff keeps the app idle instead of hammering the pipe.
            int nextDelay = Math.Min(60, reconnectDelaySeconds * 2);

            Connect(AppState.EffectiveApplicationId, AppState.Options.Pipe);

            reconnectDelaySeconds = nextDelay;
        }

        // ---------- library events ----------

        private void OnReady(object sender, DiscordRPC.Message.ReadyMessage args)
        {
            if (!ReferenceEquals(sender, client))
                return;

            reconnectDelaySeconds = 5;
            reconnectTimer.Stop();
            pumpTimer.Stop();
            waitingForReady = false;

            ConnectedAt = DateTime.UtcNow;
            DiscordUser = args != null && args.User != null ? args.User.Username : "";

            Report(RpcStatus.Connected, string.IsNullOrEmpty(DiscordUser) ? "Connected" : "Connected as " + DiscordUser);

            RunOnUi(delegate { Apply(AppState.Current); });
        }

        private void OnPresenceUpdate(object sender, DiscordRPC.Message.PresenceMessage args)
        {
            if (!ReferenceEquals(sender, client))
                return;

            Report(RpcStatus.Connected, string.IsNullOrEmpty(DiscordUser) ? "Presence is live" : "Live as " + DiscordUser);
        }

        private void OnError(object sender, DiscordRPC.Message.ErrorMessage args)
        {
            if (!ReferenceEquals(sender, client))
                return;

            // A bad application ID or a rejected payload is a real error: report it, do not walk pipes.
            Report(RpcStatus.Error, args == null ? "Discord reported an error" : args.Message);
            ScheduleReconnect();
        }

        private void OnConnectionFailed(object sender, DiscordRPC.Message.ConnectionFailedMessage args)
        {
            if (!ReferenceEquals(sender, client))
                return;

            // Discord is not listening on this pipe, so try the next transport.
            if (Status == RpcStatus.Connected)
                return;

            HandleAttemptFailed("Could not reach Discord on that pipe.");
        }

        public void Dispose()
        {
            disposed = true;
            StopIpc();
            StopBridge();
            reconnectTimer.Stop();
            reconnectTimer.Dispose();
            pumpTimer.Stop();
            pumpTimer.Dispose();

            try
            {
                if (client != null && !client.IsDisposed)
                    client.Dispose();
            }
            catch
            {
                // Ignore shutdown races.
            }

            client = null;
        }
    }
}
