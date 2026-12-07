using AngleSharp.Dom;

using RailworksForge.Core.Common;
using RailworksForge.Core.Extensions;

namespace RailworksForge.Core.Serialization;

internal static class SerzWriter
{
    // The XML is written beside the destination under a name of its own, so a Scenario.bin.xml the user exported
    // there isn't overwritten and two folders being saved at once never share a file.
    public static async Task Stage(StagedFiles staged, IDocument document, string destination)
    {
        var directory = Path.GetDirectoryName(destination)!;
        var name = Path.GetFileNameWithoutExtension(destination);
        var xmlPath = Path.Join(directory, $"{name}.forge-staging.bin.xml");

        Directory.CreateDirectory(directory);

        try
        {
            await document.ToXmlAsync(xmlPath);

            var converted = await Serz.Convert(xmlPath, force: true);

            try
            {
                staged.StageCopy(converted.OutputPath, destination);
            }
            finally
            {
                StagedFiles.TryDelete(converted.OutputPath);
            }
        }
        finally
        {
            StagedFiles.TryDelete(xmlPath);
        }
    }

    // A converted file waiting in the app's cache, which may be on another drive than the game.
    public static void Replace(string convertedPath, string destination, bool writeHash)
    {
        using var staged = new StagedFiles();

        staged.StageCopy(convertedPath, destination);

        if (writeHash)
        {
            staged.StageHash(destination);
        }

        staged.Commit();
    }
}
