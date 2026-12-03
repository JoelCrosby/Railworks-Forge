using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

using RailworksForge.Core.Common;

using Serilog;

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

    private static readonly SettingsFile Settings = new(Path.Join(Paths.GetConfigurationFolder(), "settings.json"));

    // Kept in memory: settings are read on hot paths such as every Serz conversion, and only this app writes them.
    public static ConfigurationOptions Get()
    {
        return Settings.Get();
    }

    public static void Set(ConfigurationOptions options)
    {
        Settings.Set(options);
    }

    internal static TConfig GetConfigFromPath<TConfig>(
        string filename,
        TConfig defaultValue,
        JsonTypeInfo<TConfig> typeInfo)
    {
        var path = Path.Join(Paths.GetConfigurationFolder(), $"{filename}.json");

        try
        {
            return ReadConfigFile(path, defaultValue, typeInfo);
        }
        catch (Exception ex)
        {
            throw new Exception($"unable to read config for file {filename}", ex);
        }
    }

    // A file that is not valid JSON is set aside rather than stopping the app; the copy keeps the user's data.
    internal static TConfig ReadConfigFile<TConfig>(string path, TConfig defaultValue, JsonTypeInfo<TConfig> typeInfo)
    {
        if (File.Exists(path))
        {
            var content = File.ReadAllText(path);

            try
            {
                return JsonSerializer.Deserialize(content, typeInfo) ?? defaultValue;
            }
            catch (JsonException ex)
            {
                SetAsideUnreadable(path, ex);
            }
        }

        WriteConfigFile(path, defaultValue, typeInfo);

        return defaultValue;
    }

    private static void SetAsideUnreadable(string path, JsonException exception)
    {
        var unreadablePath = $"{path}.unreadable-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}";

        try
        {
            File.Move(path, unreadablePath);
            Log.Warning(exception, "Could not read {Path}, moved it to {UnreadablePath} and using defaults", path, unreadablePath);
        }
        catch (FileNotFoundException)
        {
            // Another reader of the same file has already set it aside.
        }
    }

    internal static void SaveConfig<TValue>(string filename, TValue value, JsonTypeInfo<TValue> typeInfo)
    {
        try
        {
            var path = Path.Join(Paths.GetConfigurationFolder(), $"{filename}.json");

            WriteConfigFile(path, value, typeInfo);
        }
        catch (Exception ex)
        {
            throw new Exception($"unable to save config for file {filename}", ex);
        }
    }

    internal static void WriteConfigFile<TValue>(string path, TValue value, JsonTypeInfo<TValue> typeInfo)
    {
        var json = JsonSerializer.Serialize(value, typeInfo);
        var directory = Path.GetDirectoryName(path) ?? throw new Exception($"failed to create config file {path}");

        Directory.CreateDirectory(directory);
        WriteAtomically(path, json);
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
