using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Chitra.Scheduling;

namespace Chitra;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            if (desktop.Args?.Contains(AutoChange.Argument) == true)
            {
                desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

                // This window is never shown; it only gives access to the screen sizes.
                Dispatcher.UIThread.Post(async () =>
                {
                    var window = new Window();
                    desktop.Shutdown(await AutoChange.RunAsync(() => ScreenReader.Read(window.Screens)));
                });
            }
            else
            {
                desktop.MainWindow = new MainWindow();
            }
        }

        base.OnFrameworkInitializationCompleted();
    }
}
