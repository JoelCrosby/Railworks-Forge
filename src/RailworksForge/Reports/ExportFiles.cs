using System;
using System.IO;
using System.Threading.Tasks;

using RailworksForge.Services;
using RailworksForge.Translations;

namespace RailworksForge.Reports;

// What a save from an export dialog ended with: the message to close the dialog with, or an error to show in it.
// Both are null when the user cancelled the save.
public readonly record struct ExportSaveResult(string? SavedMessage, string? ErrorMessage);

// Shared by the export dialogs: the file suggested when saving, and saving it.
public static class ExportFiles
{
    // The file name is the format filled in with the subject's name, made safe, and the extension. CSV starts with a
    // byte order mark, so Excel reads it as UTF-8.
    public static TextFileSave CreateTextFile(
        string title,
        string fileNameFormat,
        string subjectName,
        string extension,
        string contents,
        bool isCsv)
    {
        var safeName = ToSafeFileName(subjectName);

        return new TextFileSave
        {
            Title = title,
            SuggestedFileName = string.Format(fileNameFormat, safeName, extension),
            FileType = new FileTypeFilter(extension.ToUpperInvariant(), [$"*.{extension}"]),
            Contents = contents,
            IncludeByteOrderMark = isCsv,
        };
    }

    public static async Task<ExportSaveResult> Save(IStoragePickerService picker, TextFileSave file)
    {
        try
        {
            var path = await picker.SaveTextFile(file);
            var savedMessage = path is null ? null : string.Format(Strings.export_saved.CurrentValue, path);

            return new ExportSaveResult(savedMessage, null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new ExportSaveResult(null, ErrorMessages.Describe(exception));
        }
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
