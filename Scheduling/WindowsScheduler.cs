using System.Security;
using System.Text;

namespace Chitra.Scheduling;

/// <summary>A Windows Task Scheduler task of the current user; needs no administrator rights.</summary>
public sealed class WindowsScheduler : IScheduler
{
    private const string TaskName = "Chitra";

    private static string Program => Path.Combine(Environment.SystemDirectory, "schtasks.exe");

    public async Task EnableAsync()
    {
        var program = Environment.ProcessPath ?? throw new InvalidOperationException("Could not find the program file.");
        var file = Path.Combine(Path.GetTempPath(), $"chitra-task-{Environment.ProcessId}.xml");
        try
        {
            await File.WriteAllTextAsync(file, Definition(program), Encoding.Unicode);
            await CommandRunner.RunAsync(Program, "/Create", "/TN", TaskName, "/XML", file, "/F");
        }
        finally
        {
            File.Delete(file);
        }
    }

    public async Task DisableAsync()
    {
        try
        {
            await CommandRunner.RunAsync(Program, "/Query", "/TN", TaskName);
        }
        catch (InvalidOperationException)
        {
            // There is no task to remove.
            return;
        }

        await CommandRunner.RunAsync(Program, "/Delete", "/TN", TaskName, "/F");
    }

    // StartWhenAvailable runs a missed hour as soon as the computer is on again.
    private static string Definition(string program) => $"""
        <?xml version="1.0" encoding="UTF-16"?>
        <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
          <RegistrationInfo>
            <Description>Checks every hour whether the wallpaper should change.</Description>
          </RegistrationInfo>
          <Triggers>
            <TimeTrigger>
              <Repetition>
                <Interval>PT1H</Interval>
              </Repetition>
              <StartBoundary>2026-01-01T00:00:00</StartBoundary>
              <Enabled>true</Enabled>
            </TimeTrigger>
          </Triggers>
          <Principals>
            <Principal id="Author">
              <UserId>{SecurityElement.Escape($@"{Environment.UserDomainName}\{Environment.UserName}")}</UserId>
              <LogonType>InteractiveToken</LogonType>
              <RunLevel>LeastPrivilege</RunLevel>
            </Principal>
          </Principals>
          <Settings>
            <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
            <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
            <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
            <StartWhenAvailable>true</StartWhenAvailable>
            <ExecutionTimeLimit>PT15M</ExecutionTimeLimit>
          </Settings>
          <Actions Context="Author">
            <Exec>
              <Command>{SecurityElement.Escape(program)}</Command>
              <Arguments>{AutoChange.Argument}</Arguments>
            </Exec>
          </Actions>
        </Task>
        """;
}
