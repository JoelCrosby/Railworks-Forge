using System;
using System.Threading;
using System.Threading.Tasks;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using RailworksForge.Services;

using Serilog;

namespace RailworksForge.ViewModels;

public partial class LoadingOperation : ObservableObject
{
    private CancellationTokenSource? _cancellation;
    private Func<Task>? _retry;
    private Exception? _exception;

    // Raised for failures with nowhere else to be shown, such as work (as opposed to a load) that fails after its
    // page was left, so they aren't silently lost.
    public static event Action<LoadingFailure>? UnobservedFailure;

    public static event Action<Exception>? DetailsRequested;

    public static void RequestDetails(Exception exception)
    {
        DetailsRequested?.Invoke(exception);
    }

    private static int _runningCount;

    public static event Action? RunningChanged;

    // Unlike IsLoading, this stays true for work that carries on after its page was left or its operation cancelled.
    public static bool IsAnyRunning => Volatile.Read(ref _runningCount) > 0;

    public static void ReportUnobservedFailure(LoadingFailure failure)
    {
        UnobservedFailure?.Invoke(failure);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyPropertyChangedFor(nameof(IsVisible))]
    [NotifyPropertyChangedFor(nameof(CanDismiss))]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    public partial string Message { get; set; } = string.Empty;

    // What LoadingState lists while this runs: the message as a single step, unless the work replaces them with its
    // own steps as it reports progress.
    public ProgressStepsViewModel Progress { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    [NotifyPropertyChangedFor(nameof(CanRetry))]
    [NotifyPropertyChangedFor(nameof(HasDetails))]
    [NotifyPropertyChangedFor(nameof(IsVisible))]
    [NotifyPropertyChangedFor(nameof(CanDismiss))]
    public partial string? ErrorMessage { get; set; }

    public bool IsIdle => !IsLoading;

    public bool HasError => ErrorMessage is not null;

    public bool IsVisible => IsLoading || HasError;

    public bool HasDetails => HasError && _exception is not null;

    public bool CanRetry => HasError && _retry is not null;

    public bool CanDismiss => HasError && !IsLoading;

    // Start on the UI thread so completion and property notifications return to that context.
    public async Task RunAsync<T>(
        string message,
        Func<CancellationToken, Task<T>> load,
        Action<T> apply,
        bool allowRetry = true,
        bool reportDetachedFailure = false)
    {
        Cancel();
        using var cancellation = new CancellationTokenSource();
        _cancellation = cancellation;
        _retry = allowRetry ? () => RunAsync(message, load, apply) : null;
        Message = message;
        Progress.Reset([message]);
        Progress.Show(0, 0, 0, string.Empty);
        ErrorMessage = null;
        IsLoading = true;
        ChangeRunningCount(1);

        try
        {
            var result = await Task.Run(() => load(cancellation.Token), cancellation.Token);

            var isCurrent = _cancellation == cancellation && !cancellation.IsCancellationRequested;

            if (isCurrent)
            {
                apply(result);
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            Log.Error(exception, "{Operation} failed", message);

            if (_cancellation == cancellation)
            {
                _exception = exception;
                ErrorMessage = ErrorMessages.Describe(exception);
            }
            else if (reportDetachedFailure)
            {
                ReportUnobservedFailure(new LoadingFailure($"{message}: {ErrorMessages.Describe(exception)}", exception));
            }
        }
        finally
        {
            ChangeRunningCount(-1);

            if (_cancellation == cancellation)
            {
                _cancellation = null;
                IsLoading = false;
            }
        }
    }

    private static void ChangeRunningCount(int change)
    {
        Interlocked.Add(ref _runningCount, change);
        RunningChanged?.Invoke();
    }

    // Null when the load failed or was cancelled; the failure is shown like any other.
    public async Task<T?> LoadAsync<T>(string message, Func<CancellationToken, Task<T>> load) where T : class
    {
        T? loaded = null;

        await RunAsync(message, load, result => loaded = result, allowRetry: false);

        return loaded;
    }

    public Task RunAsync(string message, Func<CancellationToken, Task> work)
    {
        return RunAsync(message, async token =>
        {
            await work(token);

            return true;
        }, _ => { }, allowRetry: false, reportDetachedFailure: true);
    }

    public void Cancel()
    {
        var cancellation = _cancellation;
        _cancellation = null;
        cancellation?.Cancel();
        _retry = null;
        ErrorMessage = null;
        IsLoading = false;
    }

    // Shows an error from outside this operation, so Retry must not re-run whatever this operation last ran.
    public void ShowError(string message)
    {
        ShowFailure(new LoadingFailure(message));
    }

    public void ShowFailure(LoadingFailure failure)
    {
        _retry = null;
        _exception = failure.Exception;
        ErrorMessage = failure.Message;

        // Raised even when the same message is already showing, since the error behind it may differ.
        OnPropertyChanged(nameof(HasDetails));
    }

    [RelayCommand]
    private void ShowDetails()
    {
        if (_exception is not null)
        {
            RequestDetails(_exception);
        }
    }

    [RelayCommand]
    private void Dismiss()
    {
        ErrorMessage = null;
    }

    [RelayCommand]
    private Task Retry()
    {
        return _retry?.Invoke() ?? Task.CompletedTask;
    }
}
