namespace Shrink2Post.Application;

public interface IAppUpdateService
{
    bool IsUpdateReady { get; }

    Task TriggerFromPostActionAsync();

    bool QueueUpdateForExit();
}
