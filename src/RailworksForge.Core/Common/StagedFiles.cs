using System.Security.Cryptography;

namespace RailworksForge.Core.Common;

// Files that must change together, such as a scenario's Scenario.bin and ScenarioProperties.xml. Each is written to a
// staging file beside its destination first, so moving it into place is a rename on the same drive rather than a copy
// that a crash or a full disk could leave half done. If any file can't be moved into place, the ones already moved
// are put back, so the set is never left half replaced.
internal sealed class StagedFiles : IDisposable
{
    private const string StagingSuffix = ".forge-staging";
    private const string PreviousSuffix = ".forge-previous";

    private readonly List<(string Staging, string Destination)> _files = [];

    public string Stage(string destination)
    {
        var staging = destination + StagingSuffix;

        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        DeleteIfExists(staging);

        _files.Add((staging, destination));

        return staging;
    }

    // A file converted elsewhere, such as in the app's cache on another drive, is copied beside its destination
    // before anything is replaced.
    public void StageCopy(string source, string destination)
    {
        var staging = Stage(destination);

        File.Copy(source, staging, overwrite: true);
        Paths.ClearReadOnly(staging);
    }

    // The game checks a file against the .MD5 beside it, so the hash is staged with the file and replaced with it.
    public void StageHash(string destination)
    {
        var (staging, _) = _files.Last(file => file.Destination == destination);
        var hash = MD5.HashData(File.ReadAllBytes(staging));
        var hashDestination = Path.Join(Path.GetDirectoryName(destination), $"{Path.GetFileName(destination)}.MD5");

        File.WriteAllBytes(Stage(hashDestination), hash);
    }

    public void Commit()
    {
        var committed = new List<CommittedFile>();

        try
        {
            foreach (var (staging, destination) in _files)
            {
                if (!File.Exists(staging))
                {
                    throw new FileNotFoundException("a staged file was not written", staging);
                }

                var hasPrevious = File.Exists(destination);

                if (!hasPrevious)
                {
                    committed.Add(new CommittedFile(destination, null, false));
                    File.Move(staging, destination);

                    continue;
                }

                // A single replace, so the destination never goes missing while a reader looks for it. The previous
                // file is kept beside it until every file is in place.
                var previous = destination + PreviousSuffix;
                var wasReadOnly = new FileInfo(destination).IsReadOnly;

                DeleteIfExists(previous);
                Paths.ClearReadOnly(destination);
                File.Replace(staging, destination, previous, ignoreMetadataErrors: true);
                committed.Add(new CommittedFile(destination, previous, wasReadOnly));
            }
        }
        catch
        {
            RollBack(committed);
            throw;
        }

        foreach (var file in committed)
        {
            if (file.Previous is not null)
            {
                TryDelete(file.Previous);
            }
        }
    }

    private sealed record CommittedFile(string Destination, string? Previous, bool WasReadOnly);

    // Renames back on the same drive. A file that can't be put back is left under its .forge-previous name rather
    // than lost.
    private static void RollBack(List<CommittedFile> committed)
    {
        for (var index = committed.Count - 1; index >= 0; index--)
        {
            var (destination, previous, wasReadOnly) = committed[index];

            try
            {
                if (previous is null)
                {
                    DeleteIfExists(destination);
                }
                else
                {
                    Paths.ClearReadOnly(destination);
                    File.Move(previous, destination, overwrite: true);
                    new FileInfo(destination).IsReadOnly = wasReadOnly;
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Serilog.Log.Error(exception, "Could not put back {Path} after a failed save", destination);
            }
        }
    }

    public void Dispose()
    {
        foreach (var (staging, _) in _files)
        {
            TryDelete(staging);
        }
    }

    private static void DeleteIfExists(string path)
    {
        if (File.Exists(path))
        {
            Paths.DeleteFile(path);
        }
    }

    internal static void TryDelete(string path)
    {
        try
        {
            DeleteIfExists(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Serilog.Log.Warning(exception, "Could not remove the leftover file {Path}", path);
        }
    }
}
