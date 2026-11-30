using System.Text.Json;

using RailworksForge.Core.Config;
using RailworksForge.Core.Consists;

namespace RailworksForge.Core.Tests;

public class ConfigurationTests
{
    [Fact]
    public void MissingSetting_DefaultsToInternalSerz()
    {
        var options = JsonSerializer.Deserialize("{}", Configuration.JsonContext.ConfigurationOptions);

        Assert.NotNull(options);
        Assert.True(options.UseInternalSerz);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SerzPreference_SurvivesSettingsSerialization(bool useInternalSerz)
    {
        var options = new ConfigurationOptions { UseInternalSerz = useInternalSerz };
        var json = JsonSerializer.Serialize(options, Configuration.JsonContext.ConfigurationOptions);
        var restored = JsonSerializer.Deserialize(json, Configuration.JsonContext.ConfigurationOptions);

        Assert.NotNull(restored);
        Assert.Equal(useInternalSerz, restored.UseInternalSerz);
    }

    [Fact]
    public void Settings_AcceptTrailingCommasAndOmitNulls()
    {
        var typeInfo = Configuration.JsonContext.ConfigurationOptions;
        var options = JsonSerializer.Deserialize("""{ "UseInternalSerz": false, }""", typeInfo);
        var json = JsonSerializer.Serialize(options!, typeInfo);

        Assert.False(options!.UseInternalSerz);
        Assert.DoesNotContain("null", json);
    }

    [Fact]
    public void SavedConsists_SurviveSerialization()
    {
        var consist = new SavedConsist
        {
            Name = "Evening stopper",
            LocomotiveName = "Class 156",
            ConsistElement = "<cConsist />",
        };
        var json = JsonSerializer.Serialize([consist], Configuration.JsonContext.ListSavedConsist);
        var restored = JsonSerializer.Deserialize(json, Configuration.JsonContext.ListSavedConsist);

        Assert.Equal([consist], restored);
    }
}
