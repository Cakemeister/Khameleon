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
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Konfig;

internal sealed class OptionPickerWindow : Window
{
    private readonly List<string> _allOptions;
    private readonly Action<string> _selected;
    private readonly TextBox _filter = new();
    private readonly ListBox _list = new();

    public OptionPickerWindow(string title, IEnumerable<string> options, string currentValue, Action<string> selected)
    {
        Title = title;
        Width = 620;
        Height = 620;
        MinWidth = 440;
        MinHeight = 360;
        Background = Brushes.WhiteSmoke;
        _allOptions = options
            .Where(static option => !string.IsNullOrWhiteSpace(option))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(static option => option, StringComparer.OrdinalIgnoreCase)
            .ToList();
        _selected = selected;
        BuildUi(currentValue);
        RefreshList();
    }

    private void BuildUi(string currentValue)
    {
        DockPanel shell = new()
        {
            Margin = new Thickness(14)
        };
        Content = shell;

        TextBlock heading = new()
        {
            Text = Title,
            FontSize = 22,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64)),
            Margin = new Thickness(0, 0, 0, 10)
        };
        DockPanel.SetDock(heading, Dock.Top);
        shell.Children.Add(heading);

        StackPanel top = new()
        {
            Spacing = 8,
            Margin = new Thickness(0, 0, 0, 10)
        };
        top.Children.Add(Field("Filter", _filter));
        if (!string.IsNullOrWhiteSpace(currentValue))
        {
            top.Children.Add(new TextBlock
            {
                Text = "Current: " + currentValue,
                Foreground = Brushes.DimGray,
                TextWrapping = TextWrapping.Wrap
            });
        }

        _filter.TextChanged += (_, _) => RefreshList();
        DockPanel.SetDock(top, Dock.Top);
        shell.Children.Add(top);

        StackPanel buttons = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 10, 0, 0)
        };
        buttons.Children.Add(Button("Select", SelectCurrent));
        buttons.Children.Add(Button("Cancel", Close));
        DockPanel.SetDock(buttons, Dock.Bottom);
        shell.Children.Add(buttons);

        _list.Background = Brushes.White;
        _list.BorderBrush = new SolidColorBrush(Color.FromRgb(190, 203, 216));
        _list.BorderThickness = new Thickness(1);
        ScrollViewer.SetVerticalScrollBarVisibility(_list, Avalonia.Controls.Primitives.ScrollBarVisibility.Visible);
        ScrollViewer.SetHorizontalScrollBarVisibility(_list, Avalonia.Controls.Primitives.ScrollBarVisibility.Auto);
        _list.DoubleTapped += (_, _) => SelectCurrent();
        _list.KeyDown += (_, args) =>
        {
            if (args.Key == Key.Enter)
            {
                SelectCurrent();
                args.Handled = true;
            }
        };
        shell.Children.Add(_list);
    }

    private void RefreshList()
    {
        string filterText = (_filter.Text ?? string.Empty).Trim();
        IEnumerable<string> filtered = _allOptions;
        if (!string.IsNullOrWhiteSpace(filterText))
        {
            filtered = filtered.Where(option => option.Contains(filterText, StringComparison.OrdinalIgnoreCase));
        }

        _list.ItemsSource = filtered.ToList();
    }

    private void SelectCurrent()
    {
        if (_list.SelectedItem is not string selected)
        {
            return;
        }

        _selected(selected);
        Close();
    }

    private static Control Field(string label, Control input)
    {
        StackPanel stack = new()
        {
            Spacing = 3
        };
        stack.Children.Add(new TextBlock { Text = label, Foreground = Brushes.DimGray });
        stack.Children.Add(input);
        return stack;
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
