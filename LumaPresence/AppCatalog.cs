using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

namespace LumaPresence
{
    internal class AppCatalogProfile
    {
        public string Name = "";
        public string Profile = "";
        public string Category = "";
        public string Platform = "";
        public string Url = "";
        public string Favicon = "";
        public int ActivityType;

        public string DisplayName
        {
            get { return Name + " - " + Profile; }
        }

        public MediaItem ToMediaItem()
        {
            MediaItem item = new MediaItem();
            item.Title = Name;
            item.Subtitle = Profile;
            item.Kind = Category;
            item.Source = "Bundled app catalog";
            item.PageUrl = Url;
            item.ImageUrl = Favicon;
            item.Platform = Platform;
            item.SessionLabel = Profile;
            item.SuggestedActivityType = ActivityType;
            return item;
        }
    }

    internal static class AppCatalog
    {
        private static List<AppCatalogProfile> cached;

        public static List<AppCatalogProfile> Load()
        {
            if (cached != null)
                return cached;

            cached = new List<AppCatalogProfile>();
            string path = Path.Combine(Application.StartupPath, "app-catalog.json");
            if (!File.Exists(path))
                return cached;

            try
            {
                Dictionary<string, object> root = Json.ParseObject(File.ReadAllText(path));
                List<object> entries = Json.Arr(Json.Get(root, "entries"));
                if (entries == null)
                    return cached;

                foreach (object raw in entries)
                {
                    Dictionary<string, object> data = Json.Obj(raw);
                    if (data == null)
                        continue;
                    AppCatalogProfile profile = new AppCatalogProfile();
                    profile.Name = Json.Str(data, "name");
                    profile.Profile = Json.Str(data, "profile");
                    profile.Category = Json.Str(data, "category");
                    profile.Platform = Json.Str(data, "platform");
                    profile.Url = Json.Str(data, "url");
                    profile.Favicon = Json.Str(data, "favicon");
                    profile.ActivityType = Json.Int(data, "activityType");
                    if (profile.Name.Length > 0)
                        cached.Add(profile);
                }
            }
            catch
            {
                cached = new List<AppCatalogProfile>();
            }

            return cached;
        }
    }
}
