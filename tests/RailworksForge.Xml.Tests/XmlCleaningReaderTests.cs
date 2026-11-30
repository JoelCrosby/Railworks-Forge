using System.Text;

namespace RailworksForge.Xml.Tests;

// The parser reads in large chunks, so these read in small pieces to cover an escape split across reads.
public class XmlCleaningReaderTests
{
    private const string Source = "S&C\0 &amp; Tom & Jerry&";
    private const string Expected = "S&amp;C &amp; Tom &amp; Jerry&amp;";

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4096)]
    public void Read_CleansTheSameWhateverTheBufferSize(int bufferSize)
    {
        using var reader = new XmlCleaningReader(new StringReader(Source));
        var output = new StringBuilder();
        var buffer = new char[bufferSize];
        int read;

        while ((read = reader.Read(buffer, 0, buffer.Length)) > 0)
        {
            output.Append(buffer, 0, read);
        }

        Assert.Equal(Expected, output.ToString());
    }

    [Fact]
    public void PeekAndRead_ReturnTheCleanedCharactersInOrder()
    {
        using var reader = new XmlCleaningReader(new StringReader(Source));
        var output = new StringBuilder();

        while (reader.Peek() >= 0)
        {
            var peeked = reader.Peek();

            Assert.Equal(peeked, reader.Read());
            output.Append((char)peeked);
        }

        Assert.Equal(-1, reader.Read());
        Assert.Equal(Expected, output.ToString());
    }
}
