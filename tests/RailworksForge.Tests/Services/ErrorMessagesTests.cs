using System.Globalization;

using Echoes;

using RailworksForge.Core.Exceptions;
using RailworksForge.Services;
using RailworksForge.Tests.Support;
using RailworksForge.Translations;

namespace RailworksForge.Tests.Services;

[Collection(GlobalStateCollection.Name)]
public sealed class ErrorMessagesTests : IDisposable
{
    private readonly CultureInfo _previousCulture = TranslationProvider.Culture;

    public ErrorMessagesTests()
    {
        TranslationProvider.SetCulture(CultureInfo.GetCultureInfo("en-GB"));
    }

    public void Dispose()
    {
        TranslationProvider.SetCulture(_previousCulture);
    }

    [Fact]
    public void DeniedAccess_WrappedInAnotherError_ExplainsWhatToCheckAndNamesTheFile()
    {
        var denied = new UnauthorizedAccessException("Access to 'Scenario.bin' is denied.");
        var description = ErrorMessages.Describe(new Exception("unable to save", denied));

        Assert.StartsWith(Strings.error_access_denied.CurrentValue, description);
        Assert.Contains("Scenario.bin", description);
    }

    [Fact]
    public void FileInUse_AsksToCloseTheGame()
    {
        var description = ErrorMessages.Describe(new IOException("in use", unchecked((int)0x80070020)));

        Assert.StartsWith(Strings.error_file_in_use.CurrentValue, description);
    }

    [Fact]
    public void MissingGameFolderAndConverter_HaveTheirOwnMessages()
    {
        Assert.Equal(Strings.error_game_directory.CurrentValue, ErrorMessages.Describe(new GameDirectoryException("D:\\")));
        Assert.Contains("serz64.exe", ErrorMessages.Describe(new SerzNotFoundException("serz64.exe")));
    }

    [Fact]
    public void AnUnknownError_KeepsItsOwnMessage()
    {
        Assert.Equal("Something else", ErrorMessages.Describe(new InvalidOperationException("Something else")));
    }
}
