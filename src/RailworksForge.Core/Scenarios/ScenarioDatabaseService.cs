using System.Diagnostics;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using System.Text.Json;

using RailworksForge.Core.Common;
using RailworksForge.Core.Config;

using Serilog;

namespace RailworksForge.Core.Scenarios;

public class ScenarioDatabaseService : IScenarioDatabaseService, IDisposable
{
    // The game rewrites the database and its MD5 file in several steps, so wait for writes to settle.
    private static readonly TimeSpan ChangeSettleDelay = TimeSpan.FromSeconds(2);

    private const int MaxReadAttempts = 4;

    private readonly Func<string> _getContentDirectory;
    private readonly Func<string> _getCacheDirectory;
    private readonly SemaphoreSlim _loadLock = new (1, 1);
    private readonly Subject<Unit> _databaseChanges = new ();
    private readonly IDisposable _changeSubscription;

    private Dictionary<string, ScenarioPlayerInfo> _scenarios = new (StringComparer.OrdinalIgnoreCase);
    private bool _hasScenarios;
    private DateTime? _recordedAt;
    private FileSystemWatcher? _watcher;

    public ScenarioDatabaseService() : this(Paths.GetContentDirectory, Paths.GetCacheFolder)
    {
    }

    internal ScenarioDatabaseService(Func<string> getContentDirectory, Func<string> getCacheDirectory)
    {
        _getContentDirectory = getContentDirectory;
        _getCacheDirectory = getCacheDirectory;

        _changeSubscription = _databaseChanges
            .Throttle(ChangeSettleDelay)
            .Select(_ => Observable.FromAsync(ReloadAfterChange))
            .Concat()
            .Subscribe();
    }

    public event Action? Updated;

    public event Action? StatusChanged;

    public ScenarioProgressStatus Status { get; private set; } = ScenarioProgressStatus.Initial;

    internal TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(1);

    public async Task Load(CancellationToken cancellationToken = default)
    {
        await _loadLock.WaitAsync(cancellationToken);

        var previousStatus = Status;

        try
        {
            SetStatus(ScenarioProgressState.Loading);

            // Watching first means progress still updates after a failed load, and no write is missed during one.
            WatchForChanges();

            var state = await ReadWithRetries(cancellationToken);

            SetStatus(state);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            SetStatus(previousStatus.State, previousStatus.Exception);

            throw;
        }
        catch (Exception e)
        {
            Log.Error(e, "failed to load the scenario database");
            SetStatus(ScenarioProgressState.Failed, e);
        }
        finally
        {
            _loadLock.Release();
        }
    }

    public ScenarioPlayerInfo GetScenario(string id)
    {
        return _scenarios.GetValueOrDefault(id) ?? ScenarioPlayerInfo.Empty;
    }

    public void Dispose()
    {
        _changeSubscription.Dispose();
        _watcher?.Dispose();
        _databaseChanges.Dispose();
        _loadLock.Dispose();
        GC.SuppressFinalize(this);
    }

    private void WatchForChanges()
    {
        if (_watcher is not null)
        {
            return;
        }

        var databasePath = GetDatabasePath();

        try
        {
            _watcher = CreateWatcher(databasePath);

            Log.Information("watching scenario database for changes @ {Path}", databasePath);
        }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException)
        {
            Log.Warning(e, "cannot watch the scenario database for changes @ {Path}", databasePath);
        }
    }

    private FileSystemWatcher CreateWatcher(string databasePath)
    {
        var watcher = new FileSystemWatcher(Path.GetDirectoryName(databasePath)!, Path.GetFileName(databasePath))
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName,
        };

        watcher.Changed += (_, _) => _databaseChanges.OnNext(Unit.Default);
        watcher.Created += (_, _) => _databaseChanges.OnNext(Unit.Default);
        watcher.Renamed += (_, _) => _databaseChanges.OnNext(Unit.Default);

        try
        {
            watcher.EnableRaisingEvents = true;
        }
        catch
        {
            watcher.Dispose();

            throw;
        }

        return watcher;
    }

    // The game can hold the file open or be part way through writing it.
    private async Task<ScenarioProgressState> ReadWithRetries(CancellationToken cancellationToken)
    {
        for (var attempt = 1;; attempt++)
        {
            try
            {
                return await ReadLatestScenarios(cancellationToken);
            }
            catch (Exception e) when (attempt < MaxReadAttempts && e is (IOException or InvalidDataException))
            {
                Log.Warning(e, "failed to read the scenario database on attempt {Attempt}, retrying", attempt);
            }

            await Task.Delay(RetryDelay, cancellationToken);
        }
    }

    private async Task<ScenarioProgressState> ReadLatestScenarios(CancellationToken cancellationToken)
    {
        var databasePath = GetDatabasePath();

        // The game writes the database the first time it runs, and the watcher picks it up then.
        if (!Paths.Exists(databasePath))
        {
            // The game may be replacing the file, or its drive may be disconnected, so keep the progress already read.
            if (_hasScenarios)
            {
                throw new FileNotFoundException("The scenario database is missing.", databasePath);
            }

            Log.Information("no scenario database @ {Path}, so scenarios have no player progress", databasePath);

            return ScenarioProgressState.NoDatabase;
        }

        var fingerprint = GetFingerprint(databasePath);
        var recordedAt = File.GetLastWriteTimeUtc(databasePath);

        if (!_hasScenarios && ReadCache() is {} cache)
        {
            var isCurrent = cache.Fingerprint == fingerprint;

            SetScenarios(cache.Scenarios, isCurrent ? recordedAt : cache.RecordedAt);

            if (isCurrent)
            {
                Log.Information("using cached scenario database");

                return ScenarioProgressState.Loaded;
            }

            SetStatus(ScenarioProgressState.Loading);
        }

        var sw = Stopwatch.StartNew();
        var data = await ReadWhileTheGameMayWrite(databasePath, cancellationToken);
        var scenarios = await Task.Run(() => ScenarioDatabaseReader.Read(data, cancellationToken), cancellationToken);

        Log.Information("read {Count} scenarios from scenario database in {Elapsed}ms", scenarios.Count, sw.ElapsedMilliseconds);

        SetScenarios(scenarios, recordedAt);

        var updatedCache = new ScenarioDatabaseCache
        {
            Fingerprint = fingerprint,
            RecordedAt = recordedAt,
            Scenarios = scenarios,
        };

        try
        {
            await WriteCache(updatedCache, cancellationToken);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Warning(e, "failed to cache the scenario database");
        }

        return ScenarioProgressState.Loaded;
    }

    private async Task ReloadAfterChange()
    {
        try
        {
            Log.Information("scenario database changed, reloading");
            await Load();
        }
        catch (Exception e)
        {
            Log.Warning(e, "failed to reload changed scenario database");
        }
    }

    private void SetScenarios(Dictionary<string, ScenarioPlayerInfo> scenarios, DateTime? recordedAt)
    {
        _scenarios = new Dictionary<string, ScenarioPlayerInfo>(scenarios, StringComparer.OrdinalIgnoreCase);
        _recordedAt = recordedAt;
        _hasScenarios = true;

        Updated?.Invoke();
    }

    private void SetStatus(ScenarioProgressState state, Exception? exception = null)
    {
        var isLoaded = state is ScenarioProgressState.Loaded;
        var isLoading = state is ScenarioProgressState.Loading;
        var hasFailedSinceLoad = Status.State is ScenarioProgressState.Failed || Status.IsRetry;

        Status = new ScenarioProgressStatus
        {
            State = state,
            HasProgress = _hasScenarios,
            IsRetry = isLoading && hasFailedSinceLoad,
            RecordedAt = _recordedAt,
            LoadedAt = isLoaded ? DateTime.UtcNow : Status.LoadedAt,
            Exception = exception,
        };

        StatusChanged?.Invoke();
    }

    // On Windows a file open for reading can't be written unless the reader shares write access, which would stop the
    // game saving its progress while the database is being read.
    private static async Task<byte[]> ReadWhileTheGameMayWrite(string path, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete,
            bufferSize: 4096,
            useAsync: true);
        using var buffer = new MemoryStream();

        await stream.CopyToAsync(buffer, cancellationToken);

        return buffer.ToArray();
    }

    // Size and modified time catch almost every rewrite; the game's own MD5 also catches a restored file with an old timestamp.
    private static string GetFingerprint(string databasePath)
    {
        var info = new FileInfo(databasePath);
        var hashPath = databasePath + ".MD5";
        var hash = File.Exists(hashPath) ? Convert.ToHexString(File.ReadAllBytes(hashPath)) : string.Empty;

        return $"{hash}:{info.Length}:{info.LastWriteTimeUtc.Ticks}";
    }

    private ScenarioDatabaseCache? ReadCache()
    {
        var cachePath = GetCachePath();

        if (!File.Exists(cachePath))
        {
            return null;
        }

        try
        {
            using var json = File.OpenRead(cachePath);

            return JsonSerializer.Deserialize(json, SourceGenerationContext.Default.ScenarioDatabaseCache);
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            Log.Warning(e, "ignoring unreadable scenario database cache @ {Path}", cachePath);

            return null;
        }
    }

    private async Task WriteCache(ScenarioDatabaseCache cache, CancellationToken cancellationToken)
    {
        var cachePath = GetCachePath();
        var temporaryPath = cachePath + ".tmp";

        await using (var output = File.Create(temporaryPath))
        {
            await JsonSerializer.SerializeAsync(output, cache, SourceGenerationContext.Default.ScenarioDatabaseCache, cancellationToken);
        }

        File.Move(temporaryPath, cachePath, true);
    }

    private string GetDatabasePath()
    {
        return Path.Join(_getContentDirectory(), "SDBCache.bin");
    }

    private string GetCachePath()
    {
        var cacheDirectory = _getCacheDirectory();

        Directory.CreateDirectory(cacheDirectory);

        return Path.Join(cacheDirectory, "ScenarioDatabase.json");
    }
}
