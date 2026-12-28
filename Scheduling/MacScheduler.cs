using System.Runtime.InteropServices;
using System.Security;

namespace Chitra.Scheduling;

/// <summary>A launchd agent of the current user; needs no administrator rights.</summary>
public sealed partial class MacScheduler : IScheduler
{
    private const string Label = "dev.kochar.chitra";
    private const string LaunchControl = "/bin/launchctl";

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "LaunchAgents", $"{Label}.plist");

    private static string Domain => $"gui/{GetUserId()}";

    public async Task EnableAsync()
    {
        var program = Environment.ProcessPath ?? throw new InvalidOperationException("Could not find the program file.");
        await StopAsync();
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        await File.WriteAllTextAsync(FilePath, Definition(program));
        await CommandRunner.RunAsync(LaunchControl, "bootstrap", Domain, FilePath);
    }

    public async Task DisableAsync()
    {
        await StopAsync();
        File.Delete(FilePath);
    }

    private static async Task StopAsync()
    {
        if (!File.Exists(FilePath))
        {
            return;
        }

        try
        {
            await CommandRunner.RunAsync(LaunchControl, "bootout", $"{Domain}/{Label}");
        }
        catch (InvalidOperationException)
        {
            // It was not running.
        }
    }

    // An hour missed during sleep runs when the Mac wakes up.
    private static string Definition(string program) => $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
        <plist version="1.0">
        <dict>
          <key>Label</key>
          <string>{Label}</string>
          <key>ProgramArguments</key>
          <array>
            <string>{SecurityElement.Escape(program)}</string>
            <string>{AutoChange.Argument}</string>
          </array>
          <key>StartCalendarInterval</key>
          <dict>
            <key>Minute</key>
            <integer>0</integer>
          </dict>
        </dict>
        </plist>
        """;

    [LibraryImport("libc", EntryPoint = "getuid")]
    private static partial uint GetUserId();
}
