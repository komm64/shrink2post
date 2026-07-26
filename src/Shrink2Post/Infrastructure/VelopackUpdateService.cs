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
    private readonly object _stateLock = new();
    private Task? _triggeredCheck;
    private UpdateManager? _manager;
    private VelopackAsset? _readyUpdate;
    private bool _applyQueued;
    private readonly IAppSettings _settings;
    private readonly IShellIntegration _shellIntegration;

    public VelopackUpdateService(
        IAppSettings settings,
        IShellIntegration shellIntegration)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(shellIntegration);

        _settings = settings;
        _shellIntegration = shellIntegration;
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
    {
        lock (_stateLock)
        {
            return _triggeredCheck ??= CheckAndDownloadAsync();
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
            manager = _manager;
            update = _readyUpdate;
        }

        try
        {
            _shellIntegration.PrepareForUpdate();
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
            }

            return false;
        }
    }

    private async Task CheckAndDownloadAsync()
    {
        DateTimeOffset nowUtc = DateTimeOffset.UtcNow;
        if (!UpdatePolicy.ShouldCheck(
                _settings.AutomaticUpdatesEnabled,
                _settings.LastUpdateCheckUtc,
                nowUtc))
        {
            return;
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
            return;
        }

        try
        {
            nowUtc = DateTimeOffset.UtcNow;
            if (!UpdatePolicy.ShouldCheck(
                    _settings.AutomaticUpdatesEnabled,
                    _settings.LastUpdateCheckUtc,
                    nowUtc))
            {
                return;
            }

            var source = new GithubSource(
                RepositoryUrl,
                accessToken: null!,
                prerelease: false,
                downloader: new UpdateFileDownloader());
            var manager = new UpdateManager(source);
            if (!manager.IsInstalled)
            {
                return;
            }

            // Record the attempt before network I/O so repeated post actions do
            // not hammer GitHub when the connection or release feed is down.
            _settings.LastUpdateCheckUtc = nowUtc;
            UpdateInfo? update = await manager.CheckForUpdatesAsync();
            if (update is null)
            {
                return;
            }

            await manager.DownloadUpdatesAsync(
                update,
                progress: null,
                cancelToken: CancellationToken.None);

            lock (_stateLock)
            {
                _manager = manager;
                _readyUpdate = update.TargetFullRelease;
            }
        }
        catch (Exception exception)
        {
            // Updates must never delay or break the post action that triggered them.
            Debug.WriteLine($"Shrink2Post update check failed: {exception}");
        }
        finally
        {
            mutex.ReleaseMutex();
        }
    }

    private sealed class UpdateFileDownloader : HttpClientFileDownloader
    {
        private const double MetadataTimeoutMinutes = 10d / 60d;

        public override Task<byte[]> DownloadBytes(
            string url,
            IDictionary<string, string>? headers,
            double timeout) =>
            base.DownloadBytes(
                url,
                headers,
                Math.Min(timeout, MetadataTimeoutMinutes));

        public override Task<string> DownloadString(
            string url,
            IDictionary<string, string>? headers,
            double timeout) =>
            base.DownloadString(
                url,
                headers,
                Math.Min(timeout, MetadataTimeoutMinutes));
    }
}
