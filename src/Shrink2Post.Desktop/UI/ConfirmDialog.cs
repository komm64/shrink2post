using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Shrink2Post.Desktop.UI;

internal sealed class ConfirmDialog : Window
{
    private ConfirmDialog(string title, string message)
    {
        WindowBranding.ApplyIcon(this);
        Title = title;
        Width = 500;
        SizeToContent = SizeToContent.Height;
        MinHeight = 180;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var cancelButton = new Button
        {
            Content = "Cancel",
            Padding = new Thickness(16, 7),
        };
        cancelButton.Click += (_, _) => Close(false);
        var confirmButton = new Button
        {
            Content = "Delete",
            Padding = new Thickness(16, 7),
        };
        confirmButton.Click += (_, _) => Close(true);

        Content = new StackPanel
        {
            Margin = new Thickness(22),
            Spacing = 20,
            Children =
            {
                new TextBlock
                {
                    Text = message,
                    TextWrapping = TextWrapping.Wrap,
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Spacing = 8,
                    Children = { cancelButton, confirmButton },
                },
            },
        };
    }

    public static Task<bool> ShowAsync(
        Window owner,
        string title,
        string message)
    {
        var dialog = new ConfirmDialog(title, message);
        return dialog.ShowDialog<bool>(owner);
    }
}
