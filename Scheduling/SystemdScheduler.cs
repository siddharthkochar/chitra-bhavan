namespace Chitra.Scheduling;

/// <summary>A systemd timer of the current user; needs no administrator rights.</summary>
public sealed class SystemdScheduler : IScheduler
{
    private const string TimerName = "chitra.timer";

    // Persistent runs a missed hour at the next login. A failed change, such as no network yet, is tried again.
    private const string Timer = """
        [Unit]
        Description=Check every hour whether the wallpaper should change

        [Timer]
        OnCalendar=hourly
        Persistent=true

        [Install]
        WantedBy=timers.target

        """;

    private static string Folder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "systemd", "user");

    private static string TimerPath => Path.Combine(Folder, TimerName);

    private static string ServicePath => Path.Combine(Folder, "chitra.service");

    public async Task EnableAsync()
    {
        var program = Environment.ProcessPath ?? throw new InvalidOperationException("Could not find the program file.");
        Directory.CreateDirectory(Folder);
        await File.WriteAllTextAsync(ServicePath, Service(program));
        await File.WriteAllTextAsync(TimerPath, Timer);
        await CommandRunner.RunAsync("systemctl", "--user", "daemon-reload");
        await CommandRunner.RunAsync("systemctl", "--user", "enable", "--now", TimerName);
    }

    public async Task DisableAsync()
    {
        if (!File.Exists(TimerPath))
        {
            return;
        }

        await CommandRunner.RunAsync("systemctl", "--user", "disable", "--now", TimerName);
        File.Delete(TimerPath);
        File.Delete(ServicePath);
        await CommandRunner.RunAsync("systemctl", "--user", "daemon-reload");
    }

    private static string Service(string program)
    {
        var escaped = program.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("%", "%%").Replace("$", "$$");
        return $"""
            [Unit]
            Description=Change the wallpaper when it is due
            After=graphical-session.target
            StartLimitIntervalSec=30min
            StartLimitBurst=5

            [Service]
            Type=oneshot
            ExecStart="{escaped}" {AutoChange.Argument}
            Restart=on-failure
            RestartSec=60

            """;
    }
}
