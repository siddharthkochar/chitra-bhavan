using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using Microsoft.Win32;

namespace Chitra.Desktops;

/// <summary>Windows 10 and 11.</summary>
[SupportedOSPlatform("windows")]
public sealed partial class WindowsDesktop : IDesktop
{
    private const uint SetDesktopWallpaper = 0x0014;
    private const uint SaveAndNotify = 0x0001 | 0x0002;

    // The lock screen can only be set through a Windows Runtime API. Windows PowerShell, which is part of Windows, can
    // call it without tying this whole program to a Windows-only build.
    private const string LockScreenScript = """
        $ErrorActionPreference = 'Stop'
        $ProgressPreference = 'SilentlyContinue'
        try {
            Add-Type -AssemblyName System.Runtime.WindowsRuntime
            $methods = [System.WindowsRuntimeSystemExtensions].GetMethods() |
                Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 }
            $operation = $methods | Where-Object { $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' } | Select-Object -First 1
            $action = $methods | Where-Object { $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncAction' } | Select-Object -First 1
            [void][Windows.Storage.StorageFile, Windows.Storage, ContentType = WindowsRuntime]
            [void][Windows.System.UserProfile.LockScreen, Windows.System.UserProfile, ContentType = WindowsRuntime]
            $open = [Windows.Storage.StorageFile]::GetFileFromPathAsync($env:CHITRA_IMAGE)
            $file = $operation.MakeGenericMethod([Windows.Storage.StorageFile]).Invoke($null, @($open)).GetAwaiter().GetResult()
            $set = [Windows.System.UserProfile.LockScreen]::SetImageFileAsync($file)
            [void]$action.Invoke($null, @($set)).GetAwaiter().GetResult()
        } catch {
            [Console]::Error.WriteLine($_.Exception.GetBaseException().Message)
            exit 1
        }
        """;

    public bool HasLockScreen => true;

    public Task SetWallpaperAsync(string imagePath) => Task.Run(() =>
    {
        using (var desktop = Registry.CurrentUser.CreateSubKey(@"Control Panel\Desktop"))
        {
            // 10 means "Fill".
            desktop.SetValue("WallpaperStyle", "10");
            desktop.SetValue("TileWallpaper", "0");
        }

        if (!SystemParametersInfo(SetDesktopWallpaper, 0, imagePath, SaveAndNotify))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    });

    public Task SetLockScreenAsync(string imagePath)
    {
        var powerShell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        var script = Convert.ToBase64String(Encoding.Unicode.GetBytes(LockScreenScript));
        return CommandRunner.RunAsync(
            powerShell,
            ["-NoProfile", "-NonInteractive", "-EncodedCommand", script],
            new Dictionary<string, string> { ["CHITRA_IMAGE"] = imagePath });
    }

    [LibraryImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SystemParametersInfo(uint action, uint parameter, string value, uint options);
}
