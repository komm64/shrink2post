using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Shrink2Post.Core;

namespace Shrink2Post.Desktop.UI;

internal sealed class AboutWindow : Window
{
    private const string RepositoryUrl =
        "https://github.com/komm64/shrink2post";

    public AboutWindow()
    {
        WindowBranding.ApplyIcon(this);
        Title = "About Shrink2Post";
        Width = 560;
        Height = 520;
        MinWidth = 480;
        MinHeight = 400;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Content = BuildLayout();
    }

    private Control BuildLayout()
    {
        SupporterData supporters = SupporterCatalog.Load();
        string version = Assembly.GetExecutingAssembly()
            .GetName()
            .Version?
            .ToString(3)
            ?? "development";

        var content = new StackPanel
        {
            Spacing = 12,
        };
        content.Children.Add(new TextBlock
        {
            Text = "Shrink2Post",
            FontSize = 28,
            FontWeight = FontWeight.SemiBold,
        });
        content.Children.Add(new TextBlock
        {
            Text = $"Version {version}\n"
                + "Right-click. Shrink. Paste.\n\n"
                + "To shrink a video, right-click it in your Linux file manager,\n"
                + "choose Shrink2Post, then choose a social target.\n"
                + "The result is copied to the clipboard.\n\n"
                + "Videos are processed locally. Nothing is uploaded.",
            TextWrapping = TextWrapping.Wrap,
        });

        var repositoryButton = new Button
        {
            Content = "Open GitHub repository",
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        repositoryButton.Click += async (_, _) =>
        {
            bool opened = await Launcher.LaunchUriAsync(
                new Uri(RepositoryUrl));
            if (!opened)
            {
                await MessageDialog.ShowAsync(
                    this,
                    "Shrink2Post",
                    "The desktop environment did not open the repository URL.");
            }
        };
        content.Children.Add(repositoryButton);
        content.Children.Add(new Separator
        {
            Margin = new Thickness(0, 8),
        });
        content.Children.Add(new TextBlock
        {
            Text = "Supporters",
            FontSize = 18,
            FontWeight = FontWeight.SemiBold,
        });
        content.Children.Add(new TextBlock
        {
            Text = supporters.Names.Count == 0
                ? "(no supporters data)"
                : string.Join(Environment.NewLine, supporters.Names),
            TextWrapping = TextWrapping.Wrap,
        });
        content.Children.Add(new Separator
        {
            Margin = new Thickness(0, 8),
        });
        content.Children.Add(new TextBlock
        {
            Text = "Built with .NET 10, Avalonia, FFmpeg, and libx264.\n"
                + "Copyright © 2026 komm64",
            Foreground = Brushes.Gray,
            TextWrapping = TextWrapping.Wrap,
        });

        var closeButton = new Button
        {
            Content = "Close",
            HorizontalAlignment = HorizontalAlignment.Right,
            Padding = new Thickness(18, 7),
        };
        closeButton.Click += (_, _) => Close();
        Grid.SetRow(closeButton, 1);

        return new Grid
        {
            Margin = new Thickness(22),
            RowDefinitions = new RowDefinitions("*,Auto"),
            RowSpacing = 16,
            Children =
            {
                new ScrollViewer { Content = content },
                closeButton,
            },
        };
    }
}
