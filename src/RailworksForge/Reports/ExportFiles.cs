using System;
using System.IO;

using RailworksForge.Translations;

namespace RailworksForge.Reports;

// Shared by the export dialogs: the size shown beside the preview and the file name suggested when saving.
public static class ExportFiles
{
    public static string FormatSize(int bytes)
    {
        if (bytes < 1024)
        {
            return string.Format(Strings.export_size_bytes.CurrentValue, bytes);
        }

        var kilobytes = bytes / 1024.0;

        return string.Format(Strings.export_size_kb.CurrentValue, kilobytes);
    }

    // Route and scenario names can hold characters a file name can't, such as a slash.
    public static string ToSafeFileName(string name)
    {
        var invalidCharacters = Path.GetInvalidFileNameChars();

        return string.Create(name.Length, name, (characters, source) =>
        {
            for (var index = 0; index < source.Length; index++)
            {
                var character = source[index];
                var isInvalid = Array.IndexOf(invalidCharacters, character) >= 0;

                characters[index] = isInvalid ? '_' : character;
            }
        });
    }
}
