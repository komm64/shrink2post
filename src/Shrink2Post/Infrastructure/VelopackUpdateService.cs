using System.Diagnostics;
using Velopack;
using Velopack.Sources;
using Shrink2Post.Application;
using Shrink2Post.Core;

namespace Shrink2Post.Infrastructure;

internal sealed class VelopackUpdateService : IAppUpdateService
{
    private const string RepositoryUrl = "https://github.com/komm64/shrink2post";
    private const string UpdateMutexName =
        @"Local\komm64.Shrink2Post.UpdateCheck";
    // A post action may keep a hidden Shrink2Post process alive while the
    // update downloads; never let a stalled connection keep it alive forever.
    // Ten minutes lets a full package with .NET inside finish at 2 Mbit/s.
    private static readonly TimeSpan DownloadTimeout = TimeSpan.FromMinutes(10);
    private readonly object _stateLock = new();
    private Task<AppUpdateCheckResult>? _activeCheck;
    private UpdateManager? _manager;
    private VelopackAsset? _readyUpdate;
    private bool _applyQueued;
    private string? _queueErrorMessage;
    private readonly IAppSettings _settings;

    public VelopackUpdateService(IAppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        _settings = settings;
    }

    public bool IsUpdateReady
    {
        get
        {
            lock (_stateLock)
            {
                return _readyUpdate is not null;
            }
        }
    }

    public Task TriggerFromPostActionAsync()
        => StartCheck(force: false);

    public Task<AppUpdateCheckResult> CheckNowAsync()
        => StartCheck(force: true);

    private Task<AppUpdateCheckResult> StartCheck(bool force)
    {
        lock (_stateLock)
        {
            if (_activeCheck is { IsCompleted: false })
            {
                return _activeCheck;
            }

            _activeCheck = CheckAndDownloadAsync(force);
            return _activeCheck;
        }
    }

    public bool QueueUpdateForExit()
    {
        UpdateManager? manager;
        VelopackAsset? update;
        lock (_stateLock)
        {
            if (_applyQueued || _manager is null || _readyUpdate is null)
            {
                return false;
            }

            _applyQueued = true;
            _queueErrorMessage = null;
            manager = _manager;
            update = _readyUpdate;
        }

        try
        {
            manager.WaitExitThenApplyUpdates(
                update,
                silent: true,
                restart: false);
            return true;
        }
        catch (Exception exception)
        {
            Debug.WriteLine($"Could not queue Shrink2Post update: {exception}");
            lock (_stateLock)
            {
                _applyQueued = false;
                _queueErrorMessage = exception.Message;
            }

            return false;
        }
    }

    private async Task<AppUpdateCheckResult> CheckAndDownloadAsync(bool force)
    {
        DateTimeOffset nowUtc = DateTimeOffset.UtcNow;
        if (!force && !UpdatePolicy.ShouldCheck(
                _settings.AutomaticUpdatesEnabled,
                _settings.LastUpdateCheckUtc,
                nowUtc))
        {
            return new AppUpdateCheckResult(AppUpdateCheckStatus.UpToDate);
        }

        using var mutex = new Mutex(initiallyOwned: false, UpdateMutexName);
        bool ownsMutex;
        try
        {
            ownsMutex = mutex.WaitOne(TimeSpan.Zero);
        }
        catch (AbandonedMutexException)
        {
            ownsMutex = true;
        }

        if (!ownsMutex)
        {
            return new AppUpdateCheckResult(AppUpdateCheckStatus.Busy);
        }

        try
        {
            nowUtc = DateTimeOffset.UtcNow;
            if (!force && !UpdatePolicy.ShouldCheck(
                    _settings.AutomaticUpdatesEnabled,
                    _settings.LastUpdateCheckUtc,
                    nowUtc))
            {
                return new AppUpdateCheckResult(AppUpdateCheckStatus.UpToDate);
            }

            var source = new GithubSource(
                RepositoryUrl,
                accessToken: null!,
                prerelease: false);
            var manager = new UpdateManager(source);
            if (!manager.IsInstalled)
            {
                return new AppUpdateCheckResult(
                    AppUpdateCheckStatus.NotInstalled);
            }

            UpdateInfo? update = await manager.CheckForUpdatesAsync();
            if (update is null)
            {
                _settings.LastUpdateCheckUtc = nowUtc;
                return new AppUpdateCheckResult(AppUpdateCheckStatus.UpToDate);
            }

            using (var downloadTimeout = new CancellationTokenSource(DownloadTimeout))
            {
                await manager.DownloadUpdatesAsync(
                    update,
                    progress: null,
                    cancelToken: downloadTimeout.Token);
            }

            lock (_stateLock)
            {
                _manager = manager;
                _readyUpdate = update.TargetFullRelease;
            }

            bool queued = QueueUpdateForExit();
            lock (_stateLock)
            {
                if (!queued && !_applyQueued)
                {
                    return new AppUpdateCheckResult(
                        AppUpdateCheckStatus.Failed,
                        ErrorMessage: _queueErrorMessage
                            ?? "The update was downloaded but could not be scheduled.");
                }
            }

            _settings.LastUpdateCheckUtc = nowUtc;
            return new AppUpdateCheckResult(
                AppUpdateCheckStatus.UpdateReady,
                update.TargetFullRelease.Version.ToString());
        }
        catch (Exception exception)
        {
            // Updates must never delay or break the post action that triggered them.
            Debug.WriteLine($"Shrink2Post update check failed: {exception}");
            return new AppUpdateCheckResult(
                AppUpdateCheckStatus.Failed,
                ErrorMessage: exception.Message);
        }
        finally
        {
            mutex.ReleaseMutex();
        }
    }
}
