using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace LumaPresence
{
    internal static class UpdateService
    {
        private const string DefaultOwner = "kitazilla";
        private const string DefaultRepository = "LumaPresence";

        public static void CheckInBackground(Control owner)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string repoOwner = DefaultOwner, repository = DefaultRepository;
                    string configPath = Path.Combine(Application.StartupPath, "update-config.json");
                    if (File.Exists(configPath))
                    {
                        Dictionary<string, object> config = Json.ParseObject(File.ReadAllText(configPath));
                        string configuredOwner = Json.Str(config, "owner");
                        string configuredRepo = Json.Str(config, "repository");
                        if (configuredOwner.Length > 0) repoOwner = configuredOwner;
                        if (configuredRepo.Length > 0) repository = configuredRepo;
                    }
                    string baseUrl = "https://github.com/" + repoOwner + "/" + repository;
                    Dictionary<string, object> release = Json.ParseObject(Net.GetString("https://api.github.com/repos/" + repoOwner + "/" + repository + "/releases/latest"));
                    string tag = Json.Str(release, "tag_name").TrimStart('v', 'V');
                    Version latest, current;
                    if (!Version.TryParse(tag, out latest) || !Version.TryParse(Program.VersionText, out current) || latest <= current) return;
                    if (owner == null || owner.IsDisposed || !owner.IsHandleCreated) return;
                    owner.BeginInvoke(new MethodInvoker(delegate
                    {
                        if (MessageBox.Show(owner, Program.DisplayName + " " + latest + " is available. Open the verified GitHub release page?", "Update available", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                            Net.OpenInBrowser(baseUrl + "/releases/latest");
                    }));
                }
                catch { }
            });
        }
    }
}
