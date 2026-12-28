using Avalonia;
using Chitra.Scheduling;

namespace Chitra;

public static class Program
{
    [STAThread]
    public static int Main(string[] args) => BuildAvaloniaApp(showInDock: !args.Contains(AutoChange.Argument)).StartWithClassicDesktopLifetime(args);

    public static AppBuilder BuildAvaloniaApp(bool showInDock = true) =>
        AppBuilder.Configure<App>().UsePlatformDetect()
            .With(new MacOSPlatformOptions { ShowInDock = showInDock }).WithInterFont().LogToTrace();
}
