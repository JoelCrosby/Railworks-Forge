using System.Globalization;
using System.IO.Compression;

using AngleSharp.Dom;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Extensions;

namespace RailworksForge.Core.Scenarios;

// A scenario is a folder named by its ID, and only ScenarioProperties.xml records that ID, so a copy of the folder
// with a new ID there is a separate scenario to the game.
internal static class ScenarioDuplicator
{
    private const string PropertiesFilename = "ScenarioProperties.xml";

    // The player's save of a scenario in progress belongs to the original.
    private static readonly HashSet<string> SkippedFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        "CurrentSave.bin",
        "CurrentSave.bin.MD5",
    };

    public static async Task<Scenario> Duplicate(Scenario scenario, string name, CancellationToken cancellationToken)
    {
        using var scenarioLock = await ScenarioLocks.Acquire(scenario, cancellationToken);

        var id = Guid.NewGuid();
        var destination = Path.Join(GetScenariosDirectory(scenario.Route.DirectoryPath), id.ToString());

        try
        {
            CopyArchivedFiles(scenario, destination, cancellationToken);
            CopyLooseFiles(scenario.DirectoryPath, destination, cancellationToken);

            var propertiesPath = await WriteProperties(destination, id, name);
            var propertiesAsset = new AssetPath { Path = propertiesPath };

            return Scenario.New(scenario.Route, propertiesAsset) ?? throw new InvalidDataException(
                "the copied scenario could not be read");
        }
        catch
        {
            if (Directory.Exists(destination))
            {
                Directory.Delete(destination, recursive: true);
            }

            throw;
        }
    }

    private static string GetScenariosDirectory(string routeDirectory)
    {
        var expected = Path.Join(routeDirectory, "Scenarios");

        return Paths.GetActualPathFromInsensitive(expected, routeDirectory) ?? expected;
    }

    // Loose files are copied over these afterwards, as the game prefers them to the archived ones. A file in more than
    // one archive is taken from the first, as the game reads it.
    private static void CopyArchivedFiles(Scenario scenario, string destination, CancellationToken cancellationToken)
    {
        var prefix = $"Scenarios/{scenario.Id}/";
        var copied = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var archivePath in Archives.GetRouteArchives(scenario.Route.DirectoryPath))
        {
            using var archive = ZipFile.OpenRead(archivePath);

            foreach (var entry in archive.Entries)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var entryName = entry.FullName.Replace('\\', '/');
                var isScenarioFile = entryName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                    && !entryName.EndsWith('/');

                if (!isScenarioFile || SkippedFiles.Contains(entry.Name))
                {
                    continue;
                }

                var relativePath = entryName[prefix.Length..];

                if (!copied.Add(relativePath))
                {
                    continue;
                }

                var target = Paths.ResolveWithin(destination, relativePath);

                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                entry.ExtractToFile(target, overwrite: true);
            }
        }
    }

    private static void CopyLooseFiles(string source, string destination, CancellationToken cancellationToken)
    {
        if (!Directory.Exists(source))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (SkippedFiles.Contains(Path.GetFileName(file)))
            {
                continue;
            }

            var target = Path.Join(destination, Path.GetRelativePath(source, file));

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: true);
            Paths.ClearReadOnly(target);
        }
    }

    private static async Task<string> WriteProperties(string directory, Guid id, string name)
    {
        var propertiesPath = Paths.GetActualPathFromInsensitive(Path.Join(directory, PropertiesFilename), directory)
            ?? throw new FileNotFoundException("the scenario has no ScenarioProperties.xml", PropertiesFilename);
        var text = await File.ReadAllTextAsync(propertiesPath);
        var document = await XmlParser.ParseEditableDocumentAsync(text, propertiesPath);
        var root = document.DocumentElement;

        WriteId(root, id);
        WriteName(document, name);
        ClearWorkshopId(root);

        await ScenarioWriter.WritePropertiesDocument(propertiesPath, document);

        return propertiesPath;
    }

    // The game reads the ID as two little-endian halves of the GUID's bytes, as well as the text form.
    private static void WriteId(IElement root, Guid id)
    {
        var guid = root.ChildElement("ID")?.ChildElement("cGUID") ?? throw new InvalidDataException(
            "the scenario has no ID");
        var devString = guid.ChildElement("DevString") ?? throw new InvalidDataException(
            "the scenario ID has no DevString");
        var halves = guid.ChildElement("UUID")?.Children;

        devString.SetTextContent(id.ToString());

        if (halves is not { Length: 2 })
        {
            return;
        }

        var bytes = id.ToByteArray();

        halves[0].SetTextContent(BitConverter.ToUInt64(bytes, 0).ToString(CultureInfo.InvariantCulture));
        halves[1].SetTextContent(BitConverter.ToUInt64(bytes, 8).ToString(CultureInfo.InvariantCulture));
    }

    // Every language that had a name gets the new one, so the copy can be told apart in any game language.
    private static void WriteName(IDocument document, string name)
    {
        var details = ScenarioDetails.Read(document);
        var languages = LocalisedText.Languages.Where(details.Name.HasText).DefaultIfEmpty(GameLanguage.English);
        var newName = languages.Aggregate(details.Name, (text, language) => text.With(language, name));

        (details with { Name = newName }).Write(document, details);
    }

    // A copy is the user's own scenario, not the Workshop item the original came from.
    private static void ClearWorkshopId(IElement root)
    {
        if (root.ChildElement("WorkshopId") is {} workshopId)
        {
            workshopId.SetTextContent("0");
        }
    }
}
