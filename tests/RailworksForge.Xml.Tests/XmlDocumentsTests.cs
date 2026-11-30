using System.Text;

namespace RailworksForge.Xml.Tests;

public class XmlDocumentsTests
{
    [Fact]
    public void Parse_DropsCharactersXmlForbids()
    {
        var document = XmlDocuments.Parse("<Name>Bri\0stol\uFFFF</Name>");

        Assert.Equal("Bristol", document.Root!.Value);
    }

    [Theory]
    [InlineData("S&C 37", "S&C 37")]
    [InlineData("Tom & Jerry", "Tom & Jerry")]
    [InlineData("&nbsp;", "&nbsp;")]
    [InlineData("a &amp; b", "a & b")]
    [InlineData("&lt;&gt;&quot;&apos;", "<>\"'")]
    [InlineData("&#38;&#x26;", "&&")]
    public void Parse_EscapesAmpersandsThatStartNoReference(string text, string expected)
    {
        var document = XmlDocuments.Parse($"<Name>{text}</Name>");

        Assert.Equal(expected, document.Root!.Value);
    }

    [Fact]
    public void Parse_AcceptsReferencesToForbiddenCharacters()
    {
        var document = XmlDocuments.Parse("<Name>a&#0;b</Name>");

        Assert.Equal("a\0b", document.Root!.Value);
    }

    [Fact]
    public void Parse_KeepsCharactersOutsideTheBasicPlane()
    {
        var document = XmlDocuments.Parse("<Name>\U0001F682</Name>");

        Assert.Equal("\U0001F682", document.Root!.Value);
    }

    // The reader works in blocks of 8192 characters, so references are placed to straddle the first boundary.
    [Theory]
    [InlineData("&amp;", "&")]
    [InlineData("S&C", "S&C")]
    [InlineData("&#x26;", "&")]
    public void Parse_ReadsAmpersandsThatStraddleABlock(string text, string expected)
    {
        for (var offset = 8180; offset < 8200; offset++)
        {
            var padding = new string('x', offset - "<Name>".Length);
            var document = XmlDocuments.Parse($"<Name>{padding}{text}</Name>");

            Assert.Equal(padding + expected, document.Root!.Value);
        }
    }

    [Fact]
    public void Parse_ReadsAStreamAndLeavesItOpen()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("<Name>Settle &amp; Carlisle</Name>"));

        var document = XmlDocuments.Parse(stream);

        Assert.Equal("Settle & Carlisle", document.Root!.Value);
        Assert.True(stream.CanRead);
    }
}
