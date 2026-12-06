using AngleSharp.Dom;

using RailworksForge.Core.Common;

namespace RailworksForge.Core.Tests.Support;

// Game files embedded from the Resources folder.
internal static class TestResources
{
    private const string Prefix = "RailworksForge.Core.Tests.Resources.";

    public static Stream Open(string name)
    {
        var resource = typeof(TestResources).Assembly.GetManifestResourceStream(Prefix + name);

        return resource ?? throw new InvalidOperationException($"Could not find resource {name}");
    }

    public static byte[] ReadBytes(string name)
    {
        using var resource = Open(name);
        using var buffer = new MemoryStream();

        resource.CopyTo(buffer);

        return buffer.ToArray();
    }

    public static IDocument ParseXml(string name)
    {
        using var resource = Open(name);

        return XmlParser.ParseDocument(resource);
    }
}
