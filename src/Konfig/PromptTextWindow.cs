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
using Avalonia.Layout;
using Avalonia.Media;

namespace Konfig;

internal sealed class PromptTextWindow : Window
{
    private readonly TextBox _input = new();
    private readonly Action<string> _accepted;

    public PromptTextWindow(string title, string label, string value, Action<string> accepted)
    {
        Title = title;
        Width = 520;
        Height = 220;
        MinWidth = 420;
        MinHeight = 180;
        Background = Brushes.WhiteSmoke;
        _accepted = accepted;
        BuildUi(label, value);
    }

    private void BuildUi(string label, string value)
    {
        DockPanel shell = new()
        {
            Margin = new Thickness(14)
        };
        Content = shell;

        TextBlock heading = new()
        {
            Text = Title,
            FontSize = 20,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64)),
            Margin = new Thickness(0, 0, 0, 10)
        };
        DockPanel.SetDock(heading, Dock.Top);
        shell.Children.Add(heading);

        StackPanel buttons = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 12, 0, 0)
        };
        buttons.Children.Add(Button("OK", () =>
        {
            _accepted(_input.Text?.Trim() ?? string.Empty);
            Close();
        }));
        buttons.Children.Add(Button("Cancel", Close));
        DockPanel.SetDock(buttons, Dock.Bottom);
        shell.Children.Add(buttons);

        StackPanel body = new()
        {
            Spacing = 4
        };
        body.Children.Add(new TextBlock { Text = label, Foreground = Brushes.DimGray });
        _input.Text = value;
        body.Children.Add(_input);
        shell.Children.Add(body);
    }

    private static Button Button(string text, Action action)
    {
        Button button = new()
        {
            Content = text,
            Padding = new Thickness(12, 6),
            MinWidth = 80
        };
        button.Click += (_, _) => action();
        return button;
    }
}
