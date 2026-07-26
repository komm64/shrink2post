using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Shrink2Post.Desktop.UI;

internal sealed class MessageDialog : Window
{
    private MessageDialog(string title, string message)
    {
        WindowBranding.ApplyIcon(this);
        Title = title;
        Width = 460;
        SizeToContent = SizeToContent.Height;
        MinHeight = 160;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var closeButton = new Button
        {
            Content = "OK",
            HorizontalAlignment = HorizontalAlignment.Right,
            Padding = new Thickness(18, 7),
        };
        closeButton.Click += (_, _) => Close();

        Content = new StackPanel
        {
            Margin = new Thickness(22),
            Spacing = 20,
            Children =
            {
                new TextBlock
                {
                    Text = message,
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                },
                closeButton,
            },
        };
    }

    public static Task ShowAsync(
        Window owner,
        string title,
        string message)
    {
        var dialog = new MessageDialog(title, message);
        return dialog.ShowDialog(owner);
    }
}
