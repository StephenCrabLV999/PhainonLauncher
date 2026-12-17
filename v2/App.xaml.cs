using System;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.UI.Xaml;

namespace Phainon
{
    public partial class App : Application
    {
        internal static MainWindow Window;
        internal static OnboardingWindow Guide;
        internal static SetupWindow Setup;
        internal static App CurrentInstance;
        private Mutex singleton;
        internal static bool RestartRequested;
        internal static DeltaHost221.Request DeltaFallbackRequest;
        internal const string Version = "2.4.5";
        internal const string DisplayVersion = "2.4.5";
        public App()
        {
            CurrentInstance = this;
            var args = Environment.GetCommandLineArgs();
            int session = Array.IndexOf(args, "--plugin-session");
            if (session >= 0 && session + 1 < args.Length)
                Environment.Exit(LauncherState.RunPluginSession(args[session + 1]));
            InitializeComponent();
            ResourceManagerRequested += (s, e) => e.CustomResourceManager = new Microsoft.Windows.ApplicationModel.Resources.ResourceManager(Path.Combine(AppContext.BaseDirectory, "resources.pri"));
            UnhandledException += (sender, e) =>
            {
                Program.Log("UI " + e.Exception);
                if (Window != null) { e.Handled = true; Window.ShowNotice("操作未完成：" + e.Message, true); }
                else if (Setup != null) { e.Handled = true; Setup.ShowError(e.Exception); }
            };
        }
        protected override void OnLaunched(LaunchActivatedEventArgs args)
        {
            var arguments = Environment.GetCommandLineArgs();
            if (DeltaFallbackRequest != null) { var fallback = new DeltaFallbackWindow221(DeltaFallbackRequest); fallback.Activate(); return; }
            if (arguments.Contains("--setup")) { Setup = new SetupWindow(arguments); Setup.Activate(); return; }
            string data = Environment.GetEnvironmentVariable("PHAINONLAUNCHER_DATA_DIR");
            if (string.IsNullOrWhiteSpace(data)) data = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhainonLauncher");
            data = Path.TrimEndingDirectorySeparator(Path.GetFullPath(data));
            Directory.CreateDirectory(data);
            singleton = new Mutex(true, "Local\\PhainonLauncher." + StableHash(data), out bool first);
            Game requested = GameNavigation.Parse(Environment.GetCommandLineArgs());
            if (!first) { NativeWindow.ActivateExisting(data, requested); Exit(); return; }
            BackupData(data);
            try
            {
                var state = new LauncherState(data, AppContext.BaseDirectory); if (state.IsGameVisible(requested)) state.Select(requested);
                void Open()
                {
                    Window = new MainWindow(state, data); Window.Activate(); Guide = null;
                    int window244 = Array.IndexOf(arguments, "--validate-window-244");
                    if (window244 >= 0 && window244 + 1 < arguments.Length) _ = Window.ValidateWindow244(arguments[window244 + 1]);
                    if(arguments.Contains("--preview-toolbox-231"))Window.DispatcherQueue.TryEnqueue(()=>Window.OpenToolboxPreview231());
                    int window241=Array.IndexOf(arguments,"--validate-window-241");
                    if(window241>=0&&window241+1<arguments.Length)_ = Window.ValidateWindow241(arguments[window241+1]);
                    int window24 = Array.IndexOf(arguments, "--validate-window-24");
                    if (window24 >= 0 && window24 + 1 < arguments.Length) _ = Window.ValidateWindow24(arguments[window24 + 1]);
                    int windowTest = Array.IndexOf(arguments, "--validate-window-22");
                    if (windowTest >= 0 && windowTest + 1 < arguments.Length) _ = Window.ValidateWindowRuntime22(Path.GetFullPath(arguments[windowTest + 1]));
                    int updateWindowTest = Array.IndexOf(arguments, "--validate-update-exit-222");
                    if (updateWindowTest >= 0 && updateWindowTest + 1 < arguments.Length) _ = Window.ValidateUpdateExit222(Path.GetFullPath(arguments[updateWindowTest + 1]));
                    if (requested != null && !state.IsGameVisible(requested)) Window.DispatcherQueue.TryEnqueue(() => Window.OpenGameHome(requested));
                }
                if (state.NeedsOnboarding) { Guide = new OnboardingWindow(state, Open); Guide.Activate(); }
                else Open();
            }
            catch (Exception error) { Program.Log("Window creation " + error); Exit(); }
        }
        internal void ReleaseInstance() { if (singleton != null) { try { singleton.ReleaseMutex(); } catch (ApplicationException) { } singleton.Dispose(); singleton = null; } }
        internal static string StableHash(string value)
        {
            byte[] bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value.ToUpperInvariant()));
            return Convert.ToHexString(bytes.AsSpan(0, 12));
        }
        private static void BackupData(string data)
        {
            string folder = Path.Combine(data, "Backups", "before-" + Version);
            if (Directory.Exists(folder)) return;
            Directory.CreateDirectory(folder);
            foreach (string file in Directory.GetFiles(data, "*.json"))
                File.Copy(file, Path.Combine(folder, Path.GetFileName(file)), false);
        }
    }
}
