using System;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace VernierDNS
{
    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main(string[] args)
        {
            try
            {
                SetProcessDPIAware();
            }
            catch
            {
            }

            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls12;
            }
            catch
            {
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
            {
                LogFatal(e.Exception);
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                LogFatal(e.ExceptionObject as Exception);
            };

            bool createdNew;
            using (Mutex mutex = new Mutex(true, @"Local\VernierDNS_SingleInstance_v1", out createdNew))
            {
                EventWaitHandle showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\VernierDNS_ShowWindow_v1");
                if (!createdNew)
                {
                    showEvent.Set();
                    showEvent.Dispose();
                    return;
                }

                bool startMinimized = false;
                if (args != null)
                {
                    for (int i = 0; i < args.Length; i++)
                    {
                        if (string.Equals(args[i], "--minimized", StringComparison.OrdinalIgnoreCase))
                        {
                            startMinimized = true;
                        }
                    }
                }

                AppSettings settings = SettingsStore.Load(null);
                if (settings.StartMinimizedToTray)
                {
                    startMinimized = true;
                }

                using (MainForm form = new MainForm(startMinimized, showEvent))
                {
                    Application.Run(form);
                }

                showEvent.Dispose();
            }
        }

        private static void LogFatal(Exception ex)
        {
            if (ex == null)
            {
                return;
            }
            try
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "VernierDNS");
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                string path = Path.Combine(dir, "error.log");
                File.AppendAllText(path,
                    string.Format("[{0:yyyy-MM-dd HH:mm:ss}] {1}{2}{2}", DateTime.Now, ex, Environment.NewLine),
                    Encoding.UTF8);
            }
            catch
            {
            }
        }
    }
}
