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

internal sealed class UnsavedChangesWindow : Window
{
    public UnsavedChangesWindow(string itemName, Action save, Action discard)
    {
        Title = "Unsaved Changes";
        Width = 500;
        Height = 230;
        MinWidth = 420;
        MinHeight = 190;
        Background = Brushes.WhiteSmoke;
        BuildUi(itemName, save, discard);
    }

    private void BuildUi(string itemName, Action save, Action discard)
    {
        DockPanel shell = new()
        {
            Margin = new Thickness(14)
        };
        Content = shell;

        TextBlock heading = new()
        {
            Text = "Unsaved Changes",
            FontSize = 20,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64)),
            Margin = new Thickness(0, 0, 0, 8)
        };
        DockPanel.SetDock(heading, Dock.Top);
        shell.Children.Add(heading);

        StackPanel buttons = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 12, 0, 0)
        };
        buttons.Children.Add(Button("Save", () => Resolve(save)));
        buttons.Children.Add(Button("Discard", () => Resolve(discard)));
        buttons.Children.Add(Button("Cancel", Close));
        DockPanel.SetDock(buttons, Dock.Bottom);
        shell.Children.Add(buttons);

        shell.Children.Add(new TextBlock
        {
            Text = $"Save changes to {itemName} before closing?",
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brushes.DimGray
        });
    }

    private void Resolve(Action action)
    {
        Close();
        action();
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
