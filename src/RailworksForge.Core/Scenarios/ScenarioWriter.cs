using AngleSharp.Dom;

using RailworksForge.Core.Common;
using RailworksForge.Core.Extensions;
using RailworksForge.Core.Serialization;

namespace RailworksForge.Core.Scenarios;

public static class ScenarioWriter
{
    // A distinct name so a Scenario.bin.xml the user exported next to the scenario isn't overwritten.
    private const string StagingXmlFilename = "Scenario.forge-staging.bin.xml";

    public static async Task WriteBinary(Scenario scenario, IDocument document)
    {
        Directory.CreateDirectory(scenario.DirectoryPath);

        var binDestination = Paths.GetWritePath(Path.Join(scenario.DirectoryPath, "Scenario.bin"));
        var stagingXmlPath = Path.Join(scenario.DirectoryPath, StagingXmlFilename);

        try
        {
            await document.ToXmlAsync(stagingXmlPath);

            var converted = await Serz.Convert(stagingXmlPath, force: true);

            Paths.MoveIntoPlace(converted.OutputPath, binDestination);
        }
        finally
        {
            File.Delete(stagingXmlPath);
        }

        await Paths.CreateMd5HashFile(binDestination);
    }

    public static Task WritePropertiesDocument(Scenario scenario, IDocument document)
    {
        Directory.CreateDirectory(scenario.DirectoryPath);

        var destination = Paths.GetWritePath(Path.Join(scenario.DirectoryPath, "ScenarioProperties.xml"));

        return WritePropertiesDocument(destination, document);
    }

    internal static async Task WritePropertiesDocument(string destination, IDocument document)
    {
        XmlParser.ThrowIfMalformed(document);

        var stagingPath = $"{destination}.forge-staging";

        await document.ToXmlAsync(stagingPath);

        Paths.MoveIntoPlace(stagingPath, destination);

        await Paths.CreateMd5HashFile(destination);
    }
}
