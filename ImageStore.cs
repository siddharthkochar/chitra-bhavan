namespace Chitra;

/// <summary>Keeps downloaded images in a permanent folder, because the desktop reads them from there.</summary>
public static class ImageStore
{
    private const int KeepNewest = 20;

    private static string Folder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "chitra", "images");

    public static string PathFor(string fileName) => Path.Combine(Folder, fileName);

    public static async Task SaveAsync(string path, byte[] image)
    {
        Directory.CreateDirectory(Folder);
        var partial = path + ".part";
        await File.WriteAllBytesAsync(partial, image);
        File.Move(partial, path, overwrite: true);
    }

    public static void DeleteOld(params string?[] inUse)
    {
        var old = new DirectoryInfo(Folder).GetFiles("*.png")
            .OrderByDescending(file => file.LastWriteTimeUtc)
            .Skip(KeepNewest)
            .Where(file => !inUse.Contains(file.FullName));
        foreach (var file in old)
        {
            file.Delete();
        }
    }
}
