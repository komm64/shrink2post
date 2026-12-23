namespace Shrink2Post.Core;

internal static class FfmpegFilters
{
    public static async Task<bool> HasZscaleAsync(
        string ffmpegPath,
        CancellationToken cancellationToken)
    {
        try
        {
            string filters = await ProcessRunner.RunAsync(
                ffmpegPath,
                ["-hide_banner", "-filters"],
                cancellationToken);
            return ListsFilter(filters, "zscale");
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    internal static bool ListsFilter(string filterList, string name) =>
        filterList
            .Split('\n')
            .Select(line => line.Split(
                ' ',
                StringSplitOptions.RemoveEmptyEntries))
            .Any(columns => columns.Length >= 2
                && columns[1].Equals(name, StringComparison.Ordinal));
}
