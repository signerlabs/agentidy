using AgenTidy.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace AgenTidy.App;

public partial class App : Application
{
    private readonly string[] arguments;

    public App(string[] arguments)
    {
        this.arguments = arguments;
        InitializeComponent();
        UnhandledException += (_, args) => args.Handled = Log.CanGoOnAfter(args.Exception);
        TaskScheduler.UnobservedTaskException += (_, args) => Log.CanGoOnAfter(args.Exception);
    }

    public static AppStore Store { get; private set; } = null!;
    public static Updater Updater { get; private set; } = null!;
    public static MainWindow Window { get; private set; } = null!;

    /// What Task Scheduler starts once a day.
    public static string Program => Environment.ProcessPath ?? "";

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var queue = DispatcherQueue.GetForCurrentThread();
        void Later(Action action) => queue.TryEnqueue(() => UiContext.Guard(action));

        Store = new AppStore(AgenTidy.App.Program.Launch, Later);
        Updater = new Updater(AgenTidy.App.Program.Launch.Settings, arguments);
        var notifier = new Notifier();
        Store.Reminder.Notifier = notifier;
        Window = new MainWindow(AgenTidy.App.Program.Launch.Settings, arguments);
        Window.Activate();
        notifier.Clicked += () => Later(Window.ComeForward);
        SingleInstance.StartedAgain += () => Later(Window.ComeForward);
        _ = Store.Reminder.RenewAfterUpdateAsync(Program);
    }
}
