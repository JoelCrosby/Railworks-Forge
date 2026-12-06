using System.IO.Compression;

namespace RailworksForge.Core.Tests.Support;

internal static class TestFiles
{
    public static void WriteEntry(ZipArchive archive, string name, string content)
    {
        using var writer = new StreamWriter(archive.CreateEntry(name).Open());

        writer.Write(content);
    }

    public static void WriteEntry(ZipArchive archive, string name, byte[] content)
    {
        using var stream = archive.CreateEntry(name).Open();

        stream.Write(content);
    }

    // A blueprint's binary where the game looks for it, under Assets in the game folder. Its content is never read.
    public static void InstallBlueprint(string gameDirectory, string provider, string product, string blueprintId)
    {
        var blueprintFile = Path.ChangeExtension(blueprintId.Replace('\\', '/'), ".bin");
        var path = Path.Join(gameDirectory, "Assets", provider, product, blueprintFile);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "blueprint");
    }
}
