using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace LumaPresence
{
    internal enum TimestampMode
    {
        None = 0,
        SinceAppStart = 1,
        SinceConnected = 2,
        SinceLastUpdate = 3,
        LocalClock = 4,
        Custom = 5
    }

    /// <summary>
    /// Everything that makes up one rich presence. Presets are just saved copies of this.
    /// </summary>
    internal class PresenceProfile
    {
        public string Name = "";                 // preset name (not sent to Discord)
        public bool Favorite = false;
        public string ColorTag = "None";
        public string CreatedUtc = "";
        public string ModifiedUtc = "";
        public string LastUsedUtc = "";
        public string ApplicationId = "";
        public string ActivityName = "";
        public int ActivityType = 0;             // 0 Playing, 2 Listening, 3 Watching, 5 Competing
        public string ActivityTypeLabel = "";    // the label shown in the app, may be a custom one
        public int StatusDisplay = 0;            // 0 Name, 1 Details, 2 State

        public string Details = "";
        public string DetailsUrl = "";
        public string State = "";
        public string StateUrl = "";
        public string ContentType = "General";
        public int SeasonNumber = 0;
        public int EpisodeNumber = 0;
        public string Edition = "";
        public string Chapter = "";
        public string Platform = "Automatic";
        public string DeviceLabel = "";
        public bool ShowProgressAndPlatform = true;

        public string LargeImage = "";           // paste an image URL straight in here
        public string LargeImageText = "";
        public string LargeImageLink = "";
        public string SmallImage = "";
        public string SmallImageText = "";
        public string SmallImageLink = "";

        public string Button1Text = "";
        public string Button1Url = "";
        public string Button2Text = "";
        public string Button2Url = "";

        public int PartySize = 0;
        public int PartyMax = 0;

        public int Timestamp = (int)TimestampMode.None;
        public string CustomStart = "";          // ISO 8601, local time
        public string CustomEnd = "";
        public bool UseCustomEnd = false;

        public PresenceProfile Clone()
        {
            return FromDictionary(ToDictionary());
        }

        public Dictionary<string, object> ToDictionary()
        {
            Dictionary<string, object> d = new Dictionary<string, object>();

            d["name"] = Name;
            d["favorite"] = Favorite;
            d["colorTag"] = ColorTag;
            d["createdUtc"] = CreatedUtc;
            d["modifiedUtc"] = ModifiedUtc;
            d["lastUsedUtc"] = LastUsedUtc;
            d["applicationId"] = ApplicationId;
            d["activityName"] = ActivityName;
            d["activityType"] = (double)ActivityType;
            d["activityTypeLabel"] = ActivityTypeLabel;
            d["statusDisplay"] = (double)StatusDisplay;
            d["details"] = Details;
            d["detailsUrl"] = DetailsUrl;
            d["state"] = State;
            d["stateUrl"] = StateUrl;
            d["contentType"] = ContentType; d["seasonNumber"] = (double)SeasonNumber; d["episodeNumber"] = (double)EpisodeNumber;
            d["edition"] = Edition; d["chapter"] = Chapter; d["platform"] = Platform; d["deviceLabel"] = DeviceLabel; d["showProgressAndPlatform"] = ShowProgressAndPlatform;
            d["largeImage"] = LargeImage;
            d["largeImageText"] = LargeImageText;
            d["largeImageLink"] = LargeImageLink;
            d["smallImage"] = SmallImage;
            d["smallImageText"] = SmallImageText;
            d["smallImageLink"] = SmallImageLink;
            d["button1Text"] = Button1Text;
            d["button1Url"] = Button1Url;
            d["button2Text"] = Button2Text;
            d["button2Url"] = Button2Url;
            d["partySize"] = (double)PartySize;
            d["partyMax"] = (double)PartyMax;
            d["timestamp"] = (double)Timestamp;
            d["customStart"] = CustomStart;
            d["customEnd"] = CustomEnd;
            d["useCustomEnd"] = UseCustomEnd;

            return d;
        }

        public static PresenceProfile FromDictionary(Dictionary<string, object> d)
        {
            PresenceProfile p = new PresenceProfile();

            if (d == null)
                return p;

            p.Name = Json.Str(d, "name");
            p.Favorite = Json.Bool(d, "favorite", false);
            p.ColorTag = Json.Str(d, "colorTag", "None");
            p.CreatedUtc = Json.Str(d, "createdUtc");
            p.ModifiedUtc = Json.Str(d, "modifiedUtc");
            p.LastUsedUtc = Json.Str(d, "lastUsedUtc");
            p.ApplicationId = Json.Str(d, "applicationId");
            p.ActivityName = Json.Str(d, "activityName");
            p.ActivityType = Json.Int(d, "activityType");
            p.ActivityTypeLabel = Json.Str(d, "activityTypeLabel");
            p.StatusDisplay = Json.Int(d, "statusDisplay");
            p.Details = Json.Str(d, "details");
            p.DetailsUrl = Json.Str(d, "detailsUrl");
            p.State = Json.Str(d, "state");
            p.StateUrl = Json.Str(d, "stateUrl");
            p.ContentType = Json.Str(d, "contentType", p.ContentType); p.SeasonNumber = Json.Int(d, "seasonNumber"); p.EpisodeNumber = Json.Int(d, "episodeNumber");
            p.Edition = Json.Str(d, "edition"); p.Chapter = Json.Str(d, "chapter"); p.Platform = Json.Str(d, "platform", p.Platform); p.DeviceLabel = Json.Str(d, "deviceLabel"); p.ShowProgressAndPlatform = Json.Bool(d, "showProgressAndPlatform", true);
            p.LargeImage = Json.Str(d, "largeImage");
            p.LargeImageText = Json.Str(d, "largeImageText");
            p.LargeImageLink = Json.Str(d, "largeImageLink");
            p.SmallImage = Json.Str(d, "smallImage");
            p.SmallImageText = Json.Str(d, "smallImageText");
            p.SmallImageLink = Json.Str(d, "smallImageLink");
            p.Button1Text = Json.Str(d, "button1Text");
            p.Button1Url = Json.Str(d, "button1Url");
            p.Button2Text = Json.Str(d, "button2Text");
            p.Button2Url = Json.Str(d, "button2Url");
            p.PartySize = Json.Int(d, "partySize");
            p.PartyMax = Json.Int(d, "partyMax");
            p.Timestamp = Json.Int(d, "timestamp");
            p.CustomStart = Json.Str(d, "customStart");
            p.CustomEnd = Json.Str(d, "customEnd");
            p.UseCustomEnd = Json.Bool(d, "useCustomEnd");

            return p;
        }

        public DateTime CustomStartValue
        {
            get { return ParseDate(CustomStart, DateTime.Now); }
            set { CustomStart = value.ToString("s", CultureInfo.InvariantCulture); }
        }

        public DateTime CustomEndValue
        {
            get { return ParseDate(CustomEnd, DateTime.Now.AddHours(2)); }
            set { CustomEnd = value.ToString("s", CultureInfo.InvariantCulture); }
        }

        private static DateTime ParseDate(string text, DateTime fallback)
        {
            DateTime parsed;
            if (!string.IsNullOrEmpty(text) && DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
                return parsed;

            return fallback;
        }
    }

    /// <summary>
    /// A user defined entry in the activity type list.
    /// Discord itself only understands four verbs, so a custom entry is a friendly label
    /// plus the official verb it maps to (for example "Reading" mapped to "Watching").
    /// </summary>
    internal class CustomActivityType
    {
        public string Label = "";
        public int BaseType = 0;

        public Dictionary<string, object> ToDictionary()
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["label"] = Label;
            d["baseType"] = (double)BaseType;
            return d;
        }

        public static CustomActivityType FromDictionary(Dictionary<string, object> d)
        {
            CustomActivityType type = new CustomActivityType();

            if (d == null)
                return type;

            type.Label = Json.Str(d, "label");
            type.BaseType = Json.Int(d, "baseType");
            return type;
        }
    }

    /// <summary>App level options that are not part of a preset.</summary>
    internal class AppOptions
    {
        public bool StartWithWindows = false;
        public bool StartMinimised = false;
        public bool MinimiseToTray = true;
        public bool CloseToTray = true;
        public bool AutoConnect = true;
        public bool AutoReconnect = true;
        public bool LivePreview = true;
        public bool LowCpuMode = false;
        public bool ConfirmOnDelete = true;
        public int Pipe = -1;
        public string LastPreset = "";
        public bool AutoApplyLastPreset = false;
        public bool SimpleMode = false;
        public bool CheckForUpdates = true;
        public bool AutoInstallUpdates = true;
        public bool IncludePrereleases = false;
        public string UpdateRepository = BrandDefaults.Repository;

        // Remembering what you were doing last time
        public bool RememberLastConfig = true;
        public string LastPage = "Presence";
        public int WindowWidth = 1040;
        public int WindowHeight = 700;
        public bool WindowMaximised = false;

        // Type to search
        public bool AutofillEnabled = true;
        public bool AutoSuggest = false; // Enter-only by default; opt in to search while typing.
        public int SuggestSource = 0;            // 0 = search everything, otherwise MediaCategory + 1
        public bool SuggestFillLinks = true;
        public int SuggestDelayMs = 450;

        // Appearance is applied once at startup so custom-painted controls stay consistent.
        public string ThemeName = "Midnight";
        public string AccentColor = "#5865F2";
        public int UiScale = 100;

        // Branding. About always remains available; only the optional publisher line can be hidden.
        public string AppDisplayName = BrandDefaults.AppName;
        public string PublisherName = BrandDefaults.PublisherName;
        public bool ShowPublisherCredit = true;

        // Activity type list, including anything the user added themselves
        public List<CustomActivityType> CustomTypes = new List<CustomActivityType>();

        // Scraper templates (customisable, placeholders are filled from the search result)
        public string TemplateDetails = "{title}";
        public string TemplateState = "{subtitle}";
        public string TemplateLargeText = "{title} ({year})";
        public string TemplateButton = "View on {source}";
        public bool ScraperFillImage = true;
        public bool ScraperFillButton = true;
        public bool ScraperSetActivityName = true;

        public Dictionary<string, object> ToDictionary()
        {
            Dictionary<string, object> d = new Dictionary<string, object>();

            d["startWithWindows"] = StartWithWindows;
            d["startMinimised"] = StartMinimised;
            d["minimiseToTray"] = MinimiseToTray;
            d["closeToTray"] = CloseToTray;
            d["autoConnect"] = AutoConnect;
            d["autoReconnect"] = AutoReconnect;
            d["livePreview"] = LivePreview;
            d["lowCpuMode"] = LowCpuMode;
            d["confirmOnDelete"] = ConfirmOnDelete;
            d["pipe"] = (double)Pipe;
            d["lastPreset"] = LastPreset;
            d["autoApplyLastPreset"] = AutoApplyLastPreset;
            d["simpleMode"] = SimpleMode;
            d["checkForUpdates"] = CheckForUpdates;
            d["autoInstallUpdates"] = AutoInstallUpdates;
            d["includePrereleases"] = IncludePrereleases;
            d["updateRepository"] = UpdateRepository;
            d["rememberLastConfig"] = RememberLastConfig;
            d["lastPage"] = LastPage;
            d["windowWidth"] = (double)WindowWidth;
            d["windowHeight"] = (double)WindowHeight;
            d["windowMaximised"] = WindowMaximised;
            d["autofillEnabled"] = AutofillEnabled;
            d["autoSuggest"] = AutoSuggest;
            d["suggestSource"] = (double)SuggestSource;
            d["suggestFillLinks"] = SuggestFillLinks;
            d["suggestDelayMs"] = (double)SuggestDelayMs;
            d["themeName"] = ThemeName;
            d["accentColor"] = AccentColor;
            d["uiScale"] = (double)UiScale;
            d["appDisplayName"] = AppDisplayName;
            d["publisherName"] = PublisherName;
            d["showPublisherCredit"] = ShowPublisherCredit;

            List<object> customTypes = new List<object>();
            foreach (CustomActivityType type in CustomTypes)
                customTypes.Add(type.ToDictionary());

            d["customTypes"] = customTypes;
            d["templateDetails"] = TemplateDetails;
            d["templateState"] = TemplateState;
            d["templateLargeText"] = TemplateLargeText;
            d["templateButton"] = TemplateButton;
            d["scraperFillImage"] = ScraperFillImage;
            d["scraperFillButton"] = ScraperFillButton;
            d["scraperSetActivityName"] = ScraperSetActivityName;

            return d;
        }

        public static AppOptions FromDictionary(Dictionary<string, object> d)
        {
            AppOptions o = new AppOptions();

            if (d == null)
                return o;

            o.StartWithWindows = Json.Bool(d, "startWithWindows", o.StartWithWindows);
            o.StartMinimised = Json.Bool(d, "startMinimised", o.StartMinimised);
            o.MinimiseToTray = Json.Bool(d, "minimiseToTray", o.MinimiseToTray);
            o.CloseToTray = Json.Bool(d, "closeToTray", o.CloseToTray);
            o.AutoConnect = Json.Bool(d, "autoConnect", o.AutoConnect);
            o.AutoReconnect = Json.Bool(d, "autoReconnect", o.AutoReconnect);
            o.LivePreview = Json.Bool(d, "livePreview", o.LivePreview);
            o.LowCpuMode = Json.Bool(d, "lowCpuMode", o.LowCpuMode);
            o.ConfirmOnDelete = Json.Bool(d, "confirmOnDelete", o.ConfirmOnDelete);
            o.Pipe = Json.Int(d, "pipe", o.Pipe);
            o.LastPreset = Json.Str(d, "lastPreset");
            o.AutoApplyLastPreset = Json.Bool(d, "autoApplyLastPreset", o.AutoApplyLastPreset);
            o.SimpleMode = Json.Bool(d, "simpleMode", o.SimpleMode);
            o.CheckForUpdates = Json.Bool(d, "checkForUpdates", o.CheckForUpdates);
            o.AutoInstallUpdates = Json.Bool(d, "autoInstallUpdates", o.AutoInstallUpdates);
            o.IncludePrereleases = Json.Bool(d, "includePrereleases", o.IncludePrereleases);
            o.UpdateRepository = Json.Str(d, "updateRepository", o.UpdateRepository);
            o.RememberLastConfig = Json.Bool(d, "rememberLastConfig", o.RememberLastConfig);
            o.LastPage = Json.Str(d, "lastPage", o.LastPage);
            o.WindowWidth = Json.Int(d, "windowWidth", o.WindowWidth);
            o.WindowHeight = Json.Int(d, "windowHeight", o.WindowHeight);
            o.WindowMaximised = Json.Bool(d, "windowMaximised", o.WindowMaximised);
            o.AutofillEnabled = Json.Bool(d, "autofillEnabled", o.AutofillEnabled);
            o.AutoSuggest = Json.Bool(d, "autoSuggest", o.AutoSuggest);
            o.SuggestSource = Json.Int(d, "suggestSource", o.SuggestSource);
            o.SuggestFillLinks = Json.Bool(d, "suggestFillLinks", o.SuggestFillLinks);
            o.SuggestDelayMs = Json.Int(d, "suggestDelayMs", o.SuggestDelayMs);
            o.ThemeName = Json.Str(d, "themeName", o.ThemeName);
            o.AccentColor = Json.Str(d, "accentColor", o.AccentColor);
            o.UiScale = Math.Max(85, Math.Min(150, Json.Int(d, "uiScale", o.UiScale)));
            o.AppDisplayName = Json.Str(d, "appDisplayName", o.AppDisplayName);
            o.PublisherName = Json.Str(d, "publisherName", o.PublisherName);
            o.ShowPublisherCredit = Json.Bool(d, "showPublisherCredit", o.ShowPublisherCredit);

            List<object> savedTypes = Json.Arr(Json.Get(d, "customTypes"));
            if (savedTypes != null)
            {
                foreach (object entry in savedTypes)
                {
                    Dictionary<string, object> dict = Json.Obj(entry);
                    if (dict == null)
                        continue;

                    CustomActivityType type = CustomActivityType.FromDictionary(dict);
                    if (type.Label.Length > 0)
                        o.CustomTypes.Add(type);
                }
            }
            o.TemplateDetails = Json.Str(d, "templateDetails", o.TemplateDetails);
            o.TemplateState = Json.Str(d, "templateState", o.TemplateState);
            o.TemplateLargeText = Json.Str(d, "templateLargeText", o.TemplateLargeText);
            o.TemplateButton = Json.Str(d, "templateButton", o.TemplateButton);
            o.ScraperFillImage = Json.Bool(d, "scraperFillImage", o.ScraperFillImage);
            o.ScraperFillButton = Json.Bool(d, "scraperFillButton", o.ScraperFillButton);
            o.ScraperSetActivityName = Json.Bool(d, "scraperSetActivityName", o.ScraperSetActivityName);

            return o;
        }
    }

    /// <summary>Loads and saves everything to one readable JSON file in %AppData%.</summary>
    internal static class AppState
    {
        /// <summary>
        /// A ready made public Discord application, so the app works the moment you open it.
        /// Because every presence sent by this app also carries its own activity name,
        /// what people see is your text, not the name of this shared application.
        /// Put your own application ID in Settings if you would rather use one you control.
        /// </summary>
        public const string DefaultApplicationId = "896771305108553788";

        /// <summary>Startup registry value used by builds that still carried the old author name.</summary>
        public const string LegacyRunValue = "LumaPresence-Kitazilla";

        /// <summary>The ID actually used when connecting: yours if set, otherwise the built in one.</summary>
        public static string EffectiveApplicationId
        {
            get
            {
                string id = Current.ApplicationId == null ? "" : Current.ApplicationId.Trim();
                return id.Length == 0 ? DefaultApplicationId : id;
            }
        }

        public static bool UsingBuiltInApplication
        {
            get { return Current.ApplicationId == null || Current.ApplicationId.Trim().Length == 0; }
        }

        public static PresenceProfile Current = new PresenceProfile();
        public static AppOptions Options = new AppOptions();
        public static List<PresenceProfile> Presets = new List<PresenceProfile>();

        public static string FolderPath
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LumaPresence-FriendCodes");
            }
        }

        public static string ConfigPath
        {
            get { return Path.Combine(FolderPath, "config.json"); }
        }

        /// <summary>Copies settings from the old author folder once, so an update keeps every preset.</summary>
        private static void MigrateLegacyFolder()
        {
            try
            {
                if (File.Exists(ConfigPath))
                    return;

                string legacy = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "LumaPresence-Kitazilla");
                string oldConfig = Path.Combine(legacy, "config.json");

                if (!File.Exists(oldConfig))
                    return;

                Directory.CreateDirectory(FolderPath);
                File.Copy(oldConfig, ConfigPath, true);
            }
            catch
            {
                // Migration is a convenience; a fresh start is still fine.
            }
        }

        public static void Load()
        {
            try
            {
                MigrateLegacyFolder();

                if (!File.Exists(ConfigPath))
                {
                    SeedStarterPresets();
                    return;
                }

                Dictionary<string, object> root = TryReadConfig(ConfigPath);
                if (root == null && File.Exists(ConfigPath + ".bak"))
                    root = TryReadConfig(ConfigPath + ".bak");
                if (root == null)
                {
                    SeedStarterPresets();
                    return;
                }

                Current = PresenceProfile.FromDictionary(Json.Obj(Json.Get(root, "current")));
                Options = AppOptions.FromDictionary(Json.Obj(Json.Get(root, "options")));

                // Upgrade settings saved by builds that still pointed at the old author name.
                if (string.IsNullOrWhiteSpace(Options.UpdateRepository)
                    || Options.UpdateRepository.IndexOf("kitazilla", StringComparison.OrdinalIgnoreCase) >= 0)
                    Options.UpdateRepository = BrandDefaults.Repository;

                if (string.Equals((Options.PublisherName ?? "").Trim(), "kitazilla", StringComparison.OrdinalIgnoreCase))
                    Options.PublisherName = BrandDefaults.PublisherName;

                Presets = new List<PresenceProfile>();
                List<object> saved = Json.Arr(Json.Get(root, "presets"));

                if (saved != null)
                {
                    foreach (object item in saved)
                    {
                        Dictionary<string, object> dict = Json.Obj(item);
                        if (dict != null)
                            Presets.Add(PresenceProfile.FromDictionary(dict));
                    }
                }

                if (Presets.Count == 0)
                    SeedStarterPresets();
            }
            catch
            {
                Current = new PresenceProfile();
                Options = new AppOptions();
                SeedStarterPresets();
            }
        }

        private static Dictionary<string, object> TryReadConfig(string path)
        {
            try { return Json.ParseObject(File.ReadAllText(path)); }
            catch { return null; }
        }

        private static readonly object saveGate = new object();

        public static void Save()
        {
            lock (saveGate)
            {
                try
                {
                    Directory.CreateDirectory(FolderPath);

                    Dictionary<string, object> root = new Dictionary<string, object>();
                    root["version"] = 3d;
                    root["current"] = Current.ToDictionary();
                    root["options"] = Options.ToDictionary();

                    List<object> presets = new List<object>();
                    foreach (PresenceProfile preset in Presets)
                        presets.Add(preset.ToDictionary());

                    root["presets"] = presets;

                    string json = Json.SerializePretty(root);
                    string temporary = ConfigPath + ".tmp";
                    string backup = ConfigPath + ".bak";
                    System.Text.UTF8Encoding utf8 = new System.Text.UTF8Encoding(false);
                    File.WriteAllText(temporary, json, utf8);

                    if (File.Exists(ConfigPath))
                    {
                        try
                        {
                            File.Replace(temporary, ConfigPath, backup, true);
                        }
                        catch
                        {
                            // Some file systems and antivirus tools block File.Replace. Fall back to a copy.
                            File.Copy(temporary, ConfigPath, true);
                            File.Delete(temporary);
                        }
                    }
                    else
                    {
                        File.Move(temporary, ConfigPath);
                    }
                }
                catch
                {
                    // Saving is best effort; never crash the app over it.
                }
            }
        }

        public static PresenceProfile FindPreset(string name)
        {
            foreach (PresenceProfile preset in Presets)
            {
                if (string.Equals(preset.Name, name, StringComparison.OrdinalIgnoreCase))
                    return preset;
            }

            return null;
        }

        public static void SavePreset(string name)
        {
            PresenceProfile copy = Current.Clone();
            copy.Name = name;
            string now = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            copy.ModifiedUtc = now;
            if (string.IsNullOrEmpty(copy.CreatedUtc)) copy.CreatedUtc = now;

            PresenceProfile existing = FindPreset(name);
            if (existing != null)
            {
                copy.Favorite = existing.Favorite;
                copy.ColorTag = existing.ColorTag;
                copy.CreatedUtc = existing.CreatedUtc;
                Presets.Remove(existing);
            }
            Presets.Add(copy);

            Options.LastPreset = name;
            Save();
        }

        public static void DeletePreset(string name)
        {
            PresenceProfile existing = FindPreset(name);

            if (existing != null)
                Presets.Remove(existing);

            Save();
        }

        private static void SeedStarterPresets()
        {
            if (Presets == null)
                Presets = new List<PresenceProfile>();

            if (Presets.Count > 0)
                return;

            PresenceProfile film = new PresenceProfile();
            film.Name = "Example - Watching a film";
            film.ActivityName = "Cinema Night";
            film.ActivityType = 3;
            film.Details = "Spirited Away (2001)";
            film.State = "Rating 8.6 on IMDb";
            film.LargeImageText = "Spirited Away";
            film.Timestamp = (int)TimestampMode.SinceLastUpdate;
            Presets.Add(film);

            PresenceProfile vn = new PresenceProfile();
            vn.Name = "Example - Visual novel";
            vn.ActivityName = "Visual Novel";
            vn.ActivityType = 0;
            vn.Details = "Steins;Gate";
            vn.State = "Chapter 3";
            vn.Timestamp = (int)TimestampMode.SinceLastUpdate;
            Presets.Add(vn);
        }
    }
}

