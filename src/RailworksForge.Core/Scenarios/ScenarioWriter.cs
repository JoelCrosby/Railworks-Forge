using AngleSharp.Dom;

using RailworksForge.Core.Common;
using RailworksForge.Core.Extensions;
using RailworksForge.Core.Serialization;

namespace RailworksForge.Core.Scenarios;

public static class ScenarioWriter
{
    // Scenario.bin and ScenarioProperties.xml describe the same services, so they are replaced together or not at
    // all: a save that fails part way leaves both as they were. The binary is only rewritten when a consist changed,
    // since converting it is the slow part.
    public static async Task Save(Scenario scenario, IDocument? scenarioDocument, IDocument propertiesDocument)
    {
        XmlParser.ThrowIfMalformed(propertiesDocument);

        var binaryDestination = Paths.GetWritePath(Path.Join(scenario.DirectoryPath, "Scenario.bin"));
        var propertiesDestination = Paths.GetWritePath(Path.Join(scenario.DirectoryPath, "ScenarioProperties.xml"));

        using (var staged = new StagedFiles())
        {
            if (scenarioDocument is not null)
            {
                await SerzWriter.Stage(staged, scenarioDocument, binaryDestination);
                staged.StageHash(binaryDestination);
            }

            await propertiesDocument.ToXmlAsync(staged.Stage(propertiesDestination));
            staged.StageHash(propertiesDestination);

            staged.Commit();
        }
    }

    internal static async Task WritePropertiesDocument(string destination, IDocument document)
    {
        XmlParser.ThrowIfMalformed(document);

        using var staged = new StagedFiles();

        await document.ToXmlAsync(staged.Stage(destination));
        staged.StageHash(destination);

        staged.Commit();
    }
}
