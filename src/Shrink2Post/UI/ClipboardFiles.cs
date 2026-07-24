using System.Collections.Specialized;

namespace Shrink2Post.UI;

internal static class ClipboardFiles
{
    public static void Copy(string path)
    {
        var files = new StringCollection { path };
        Clipboard.SetFileDropList(files);
    }
}
