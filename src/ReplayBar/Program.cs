namespace ReplayBar;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        AppPaths.Init();
        Log.Init();
        Log.Write("ReplayBar starting, args: " + string.Join(' ', args));

        bool selfTest = args.Length > 0 && args[0] == "--selftest";
        if (selfTest) return SelfTest.Run(args);
        if (args.Length > 0 && args[0] == "--screenshots") return SelfTest.Screenshots(args);

        using var mutex = new Mutex(true, "ReplayBar_SingleInstance_8d1f", out bool first);
        if (!first)
        {
            MessageBox.Show("ReplayBar is already running (see the tray icon).", "ReplayBar", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return 0;
        }

        ApplicationConfiguration.Initialize();
        Application.ThreadException += (_, e) => Log.Write("UI exception: " + e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write("Unhandled: " + e.ExceptionObject);
        TaskScheduler.UnobservedTaskException += (_, e) => { Log.Write("Task exception: " + e.Exception); e.SetObserved(); };

        if (!Ffmpeg.Ensure(out string err))
        {
            MessageBox.Show(err, "ReplayBar", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }

        var settings = AppSettings.Load();
        settings.Save();
        using var engine = new CaptureEngine(settings);
        Application.Run(new BarForm(settings, engine));
        Log.Write("ReplayBar exiting");
        return 0;
    }
}
