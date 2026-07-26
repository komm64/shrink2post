namespace Shrink2Post.Application;

public enum AppUpdateCheckStatus
{
    UpToDate,
    UpdateReady,
    NotInstalled,
    Busy,
    Failed,
}

public readonly record struct AppUpdateCheckResult(
    AppUpdateCheckStatus Status,
    string? Version = null,
    string? ErrorMessage = null);

public interface IAppUpdateService
{
    bool IsUpdateReady { get; }

    Task TriggerFromPostActionAsync();

    Task<AppUpdateCheckResult> CheckNowAsync();

    bool QueueUpdateForExit();
}
