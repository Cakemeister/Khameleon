/* -------------------------------------------------------------------------
*    __  __  _                                   _
*   | | / / | |__     ___    ________      __   | |    __     __     _____
*   |  / /  |  _  \  /   \  /  _   _ \   /`__'\ | |  /`__'\  /   \  |  _  |
*   |  \ \  | | | | |  O  | | | | | | | |  ___/ | | |  ___/ |  O  | | | | |
*   |_| \_\ |_| |_|  \_/|_| |_| |_| |_|  \___\  |_|  \___\   \___/  |_| |_|
*
*
*   Khameleon (c) 2006-2026  - Universal Arcade Cabinet Front End
*
*   Written by Cakemeister: cakemeister1467@gmail.com
*
*   Licensed under the GNU General Public License, version 3 or
*   (at your option) any later version.
*
*   See README.md and LICENSE for more information
*
* --------------------------------------------------------------------------
*/

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Konfig;

internal sealed class ConfigValidationWindow : Window
{
    private readonly IReadOnlyList<string> _messages;

    public ConfigValidationWindow(IReadOnlyList<string> messages)
    {
        _messages = messages;
        Title = "Configuration Validation";
        Width = 720;
        Height = 520;
        MinWidth = 520;
        MinHeight = 360;
        Background = Brushes.WhiteSmoke;
        BuildUi();
    }

    private void BuildUi()
    {
        DockPanel shell = new()
        {
            Margin = new Thickness(14)
        };
        Content = shell;

        StackPanel header = new()
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 0, 0, 10)
        };
        header.Children.Add(new TextBlock
        {
            Text = "Configuration Validation",
            FontSize = 22,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64)),
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
        });
        header.Children.Add(Button("Close", Close));
        DockPanel.SetDock(header, Dock.Top);
        shell.Children.Add(header);

        StackPanel list = new()
        {
            Spacing = 8
        };
        foreach (string message in _messages)
        {
            bool success = message.StartsWith("No ", StringComparison.OrdinalIgnoreCase);
            list.Children.Add(new Border
            {
                BorderBrush = new SolidColorBrush(success ? Color.FromRgb(154, 205, 170) : Color.FromRgb(218, 173, 173)),
                BorderThickness = new Thickness(1),
                Background = new SolidColorBrush(success ? Color.FromRgb(245, 255, 247) : Color.FromRgb(255, 248, 248)),
                Padding = new Thickness(10, 7),
                Child = new TextBlock
                {
                    Text = message,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = new SolidColorBrush(success ? Color.FromRgb(45, 107, 65) : Color.FromRgb(132, 43, 43))
                }
            });
        }

        shell.Children.Add(new ScrollViewer
        {
            Content = list
        });
    }

    private static Button Button(string text, Action action)
    {
        Button button = new()
        {
            Content = text,
            Padding = new Thickness(12, 6),
            MinWidth = 86
        };
        button.Click += (_, _) => action();
        return button;
    }
}
