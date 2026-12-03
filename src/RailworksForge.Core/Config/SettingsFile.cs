using Serilog;

namespace RailworksForge.Core.Config;

// Settings are read before any window exists, so a file that can't be read must not stop the app. Until it has been
// read, nothing is saved over it, or a file that was only locked for a moment would be replaced with defaults.
internal sealed class SettingsFile(string path)
{
    private readonly Lock _lock = new();
    private ConfigurationOptions? _options;
    private Exception? _readFailure;

    public ConfigurationOptions Get()
    {
        lock (_lock)
        {
            var isLoaded = _options is not null && _readFailure is null;

            if (!isLoaded)
            {
                _options = Read(_options ?? new ConfigurationOptions());
            }

            return _options!;
        }
    }

    public void Set(ConfigurationOptions options)
    {
        lock (_lock)
        {
            // Kept even when saving fails, so the choice still applies until the app closes.
            _options = options;

            if (_readFailure is not null)
            {
                throw new IOException($"{path} could not be read, so it was not replaced.", _readFailure);
            }

            Configuration.WriteConfigFile(path, options, Configuration.JsonContext.ConfigurationOptions);
        }
    }

    private ConfigurationOptions Read(ConfigurationOptions current)
    {
        try
        {
            var options = Configuration.ReadConfigFile(path, current, Configuration.JsonContext.ConfigurationOptions);

            _readFailure = null;

            return options;
        }
        catch (Exception exception)
        {
            if (_readFailure is null)
            {
                Log.Error(exception, "Could not read or create {Path}, using defaults", path);
            }

            _readFailure = File.Exists(path) ? exception : null;

            return current;
        }
    }
}
