using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace LumaPresence
{
    internal static class Program
    {
        public const string VersionText = "1.1.0";
        public const string AppTitle = "LumaPresence";

        public static string DisplayName
        {
            get
            {
                if (AppState.Options == null || string.IsNullOrWhiteSpace(AppState.Options.AppDisplayName))
                    return BrandDefaults.AppName;
                return AppState.Options.AppDisplayName.Trim();
            }
        }

        private static Mutex singleInstance;

        [STAThread]
        private static void Main()
        {
            bool createdNew;
            singleInstance = new Mutex(true, "LumaPresence-FriendCodes-SingleInstance", out createdNew);

            if (!createdNew)
            {
                MessageBox.Show(
                    BrandDefaults.AppName + " is already running. Look for the icon in the notification area next to the clock.",
                    BrandDefaults.AppName,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Application.ThreadException += OnThreadException;
            AppDomain.CurrentDomain.UnhandledException += OnDomainException;

            AppState.Load();
            Theme.Apply(AppState.Options.ThemeName, AppState.Options.AccentColor, AppState.Options.UiScale);
            MediaSearch.OptionalTmdbKey = "";

            try
            {
                Application.Run(new MainForm());
            }
            finally
            {
                AppState.Save();
                GC.KeepAlive(singleInstance);
            }
        }

        private static void OnThreadException(object sender, ThreadExceptionEventArgs e)
        {
            ShowCrash(e.Exception);
        }

        private static void OnDomainException(object sender, UnhandledExceptionEventArgs e)
        {
            ShowCrash(e.ExceptionObject as Exception);
        }

        private static void ShowCrash(Exception ex)
        {
            if (ex == null)
                return;

            try
            {
                Directory.CreateDirectory(AppState.FolderPath);

                string path = Path.Combine(AppState.FolderPath, "last-error.log");
                File.WriteAllText(path, DateTime.Now.ToString("u") + Environment.NewLine + ex);

                MessageBox.Show(
                    "Something went wrong:" + Environment.NewLine + Environment.NewLine
                    + ex.Message + Environment.NewLine + Environment.NewLine
                    + "The details were written to:" + Environment.NewLine + path,
                    DisplayName + " - unexpected error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
            catch
            {
                // Nothing sensible left to do.
            }
        }
    }
}
