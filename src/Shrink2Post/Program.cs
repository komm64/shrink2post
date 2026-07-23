using Shrink2Post.Shell;
using Shrink2Post.UI;

namespace Shrink2Post;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        if (args.Contains("--install-context-menu", StringComparer.OrdinalIgnoreCase))
        {
            ShellIntegration.Install(Application.ExecutablePath);
            MessageBox.Show(
                "Shrink2Post was added to the Explorer video context menu.",
                "Shrink2Post",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        if (args.Contains("--uninstall-context-menu", StringComparer.OrdinalIgnoreCase))
        {
            ShellIntegration.Uninstall();
            MessageBox.Show(
                "Shrink2Post was removed from the Explorer context menu.",
                "Shrink2Post",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        string? inputPath = args.FirstOrDefault(File.Exists);
        Application.Run(new MainForm(inputPath));
    }
}
