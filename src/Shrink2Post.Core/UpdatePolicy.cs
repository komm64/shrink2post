namespace Shrink2Post.Core;

public static class UpdatePolicy
{
    public static readonly TimeSpan MinimumCheckInterval = TimeSpan.FromDays(1);

    public static bool ShouldCheck(
        bool enabled,
        DateTimeOffset? lastSuccessfulCheckUtc,
        DateTimeOffset nowUtc) =>
        enabled
        && (lastSuccessfulCheckUtc is null
            || nowUtc - lastSuccessfulCheckUtc >= MinimumCheckInterval);
}
