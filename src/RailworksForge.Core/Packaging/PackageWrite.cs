using System.IO.Compression;

namespace RailworksForge.Core.Packaging;

// A file the install writes: either an archive entry copied as it is, or a properties file split out of the
// package's combined Route.xml or ScenarioInfo.xml.
internal sealed record PackageWrite
{
    public required string TargetPath { get; init; }

    public ZipArchiveEntry? Entry { get; init; }

    public string? Content { get; init; }
}
