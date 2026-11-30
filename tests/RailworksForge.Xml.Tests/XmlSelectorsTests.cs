using System.Xml.Linq;

namespace RailworksForge.Xml.Tests;

public class XmlSelectorsTests
{
    private static readonly XDocument Document = XmlDocuments.Parse("""
        <Root>
          <Driver>
            <ServiceName><Key>first</Key></ServiceName>
          </Driver>
          <Outer>
            <Wrapper>
              <Driver><PlayerDriver>1</PlayerDriver></Driver>
            </Wrapper>
          </Outer>
          <cBlueprintLoader>
            <Blueprint><Name>direct</Name></Blueprint>
            <Other><Blueprint><Name>nested</Name></Blueprint></Other>
          </cBlueprintLoader>
          <Multiline>
            line one
            line two
          </Multiline>
        </Root>
        """);

    [Fact]
    public void QuerySelector_MatchesADescendantChain()
    {
        Assert.Equal("first", Document.SelectTextContent("Driver ServiceName Key"));
    }

    [Fact]
    public void QuerySelector_MatchesAncestorsOutsideTheElementSearched()
    {
        var serviceName = Document.QuerySelector("ServiceName")!;

        Assert.Equal("first", serviceName.SelectTextContent("Driver Key"));
    }

    [Fact]
    public void QuerySelector_DoesNotMatchTheElementSearchedFrom()
    {
        var driver = Document.QuerySelector("Driver")!;

        Assert.Null(driver.QuerySelector("Driver"));
    }

    [Fact]
    public void QuerySelectorAll_ChildCombinatorMatchesDirectChildrenOnly()
    {
        var blueprints = Document.QuerySelectorAll("cBlueprintLoader > Blueprint");
        var names = blueprints.Select(element => element.SelectTextContent());

        Assert.Equal(["direct"], names);
    }

    [Fact]
    public void QuerySelectorAll_ChildCombinatorTriesEveryAncestorForTheDescendantStep()
    {
        var matches = Document.QuerySelectorAll("Outer Wrapper > Driver PlayerDriver");

        Assert.Equal("1", Assert.Single(matches).Value);
    }

    [Fact]
    public void QuerySelectorAll_ListReturnsMatchesInDocumentOrder()
    {
        var names = Document.QuerySelectorAll("PlayerDriver, Key").Select(element => element.Name.LocalName);

        Assert.Equal(["Key", "PlayerDriver"], names);
    }

    [Fact]
    public void SelectTextContent_TrimsAndRemovesLineBreaks()
    {
        Assert.Equal("line one    line two", Document.SelectTextContent("Multiline"));
    }

    [Fact]
    public void QuerySelector_LeavesTextOnlyElementsReadableWithoutAllocating()
    {
        var document = XmlDocuments.Parse("<Root><Key>first</Key></Root>");
        var key = document.Root!.Element("Key")!;

        document.QuerySelector("Missing");

        Assert.Same(key.Value, key.Value);
    }

    [Fact]
    public void SelectTextContent_IsEmptyWhenNothingMatches()
    {
        Assert.Equal(string.Empty, Document.SelectTextContent("Missing"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(".class")]
    [InlineData("Driver[id]")]
    [InlineData("d:nil")]
    [InlineData("*")]
    [InlineData("> Driver")]
    [InlineData("Driver >")]
    [InlineData("Driver > > Key")]
    [InlineData("Driver, ")]
    public void QuerySelector_RejectsUnsupportedSelectors(string selector)
    {
        Assert.Throws<NotSupportedException>(() => Document.QuerySelector(selector));
    }
}
