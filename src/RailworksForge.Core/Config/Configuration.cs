using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

using RailworksForge.Core.Common;

namespace RailworksForge.Core.Config;

public class Configuration
{
    private static readonly JsonSerializerOptions JsonSerializerOptions = new ()
    {
        AllowTrailingCommas = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    // Typed metadata, rather than options alone, is what lets native AOT see every type a config file holds.
    internal static readonly SourceGenerationContext JsonContext = new(JsonSerializerOptions);

    private static readonly Lock SettingsLock = new();
    private static ConfigurationOptions? _settings;

    // Kept in memory: settings are read on hot paths such as every Serz conversion, and only this app writes them.
    public static ConfigurationOptions Get()
    {
        lock (SettingsLock)
        {
            if (_settings is not null)
            {
                return _settings;
            }

            var defaults = new ConfigurationOptions();

            if (GetConfigFromPath("settings", defaults, JsonContext.ConfigurationOptions) is not {} options)
            {
                throw new Exception("Failed to read configuration settings.");
            }

            _settings = options;

            return options;
        }
    }

    public static void Set(ConfigurationOptions options)
    {
        lock (SettingsLock)
        {
            SaveConfig("settings", options, JsonContext.ConfigurationOptions);
            _settings = options;
        }
    }

    internal static TConfig GetConfigFromPath<TConfig>(
        string filename,
        TConfig defaultValue,
        JsonTypeInfo<TConfig> typeInfo)
    {
        try
        {
            var path = Path.Join(Paths.GetConfigurationFolder(), $"{filename}.json");

            if (File.Exists(path))
            {
                var content = File.ReadAllText(path);
                var deserialized = JsonSerializer.Deserialize(content, typeInfo);

                return deserialized ?? defaultValue;
            }

            var json = JsonSerializer.Serialize(defaultValue, typeInfo);

            if (Path.GetDirectoryName(path) is not {} directory)
            {
                throw new Exception($"failed to create config file {filename}");
            }

            Directory.CreateDirectory(directory);
            File.WriteAllText(path, json);

            return defaultValue;
        }
        catch (Exception ex)
        {
            throw new Exception($"unable to read config for file {filename}", ex);
        }
    }

    internal static void SaveConfig<TValue>(string filename, TValue value, JsonTypeInfo<TValue> typeInfo)
    {
        try
        {
            var path = Path.Join(Paths.GetConfigurationFolder(), $"{filename}.json");
            var json = JsonSerializer.Serialize(value, typeInfo);

            if (Path.GetDirectoryName(path) is not {} directory)
            {
                throw new Exception($"failed to create config file {filename}");
            }

            Directory.CreateDirectory(directory);
            WriteAtomically(path, json);
        }
        catch (Exception ex)
        {
            throw new Exception($"unable to save config for file {filename}", ex);
        }
    }

    private static void WriteAtomically(string path, string content)
    {
        var stagingPath = $"{path}.{Guid.NewGuid():N}.tmp";

        try
        {
            File.WriteAllText(stagingPath, content);
            File.Move(stagingPath, path, overwrite: true);
        }
        finally
        {
            File.Delete(stagingPath);
        }
    }
}
