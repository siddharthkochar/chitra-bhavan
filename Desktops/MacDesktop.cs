namespace Chitra.Desktops;

/// <summary>macOS. It has no public way to set a separate lock screen picture.</summary>
public sealed class MacDesktop : IDesktop
{
    // Calls the system's own wallpaper function. Unlike asking Finder or System Events, it needs no extra permission.
    private const string WallpaperScript = """
        ObjC.import('AppKit');
        function run(arguments) {
            const url = $.NSURL.fileURLWithPath(arguments[0]);
            const screens = $.NSScreen.screens;
            for (let i = 0; i < screens.count; i++) {
                const error = $();
                const done = $.NSWorkspace.sharedWorkspace.setDesktopImageURLForScreenOptionsError(
                    url, screens.objectAtIndex(i), $({}), error);
                if (!done) {
                    throw new Error('macOS did not accept the picture.');
                }
            }
        }
        """;

    public bool HasLockScreen => false;

    public Task SetWallpaperAsync(string imagePath) =>
        CommandRunner.RunAsync("/usr/bin/osascript", "-l", "JavaScript", "-e", WallpaperScript, imagePath);

    public Task SetLockScreenAsync(string imagePath) =>
        throw new NotSupportedException("macOS does not let programs set the lock screen.");
}
