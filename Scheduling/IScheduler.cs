namespace Chitra.Scheduling;

/// <summary>
/// Makes the operating system start this program with <see cref="AutoChange.Argument"/> every hour, also when the
/// window is closed. The program itself then decides whether a change is due.
/// </summary>
public interface IScheduler
{
    Task EnableAsync();

    Task DisableAsync();
}

public static class Scheduler
{
    /// <summary>The scheduler of this system, or null when it is not supported yet.</summary>
    public static IScheduler? Current { get; } =
#if ANDROID
        new Chitra.Phone.AndroidScheduler();
#else
        OperatingSystem.IsWindows() ? new WindowsScheduler()
        : OperatingSystem.IsMacOS() ? new MacScheduler()
        : Directory.Exists("/run/systemd/system") ? new SystemdScheduler()
        : null;
#endif
}
