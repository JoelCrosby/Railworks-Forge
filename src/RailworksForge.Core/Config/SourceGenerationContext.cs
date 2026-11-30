using System.Text.Json.Serialization;

using RailworksForge.Core.Consists;
using RailworksForge.Core.Content;
using RailworksForge.Core.Scenarios;

namespace RailworksForge.Core.Config;

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(SavedConsist))]
[JsonSerializable(typeof(List<SavedConsist>))]
[JsonSerializable(typeof(ConfigurationOptions))]
[JsonSerializable(typeof(ScenarioDatabaseCache))]
[JsonSerializable(typeof(SteamDatabaseFile))]
internal partial class SourceGenerationContext : JsonSerializerContext;
