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

internal sealed class FileLibraryWindow : Window
{
    private readonly KonfigState _state;
    private readonly TextBlock _status = new();

    public FileLibraryWindow(KonfigState state)
    {
        _state = state;
        Title = "File Libraries";
        Width = 860;
        Height = 660;
        MinWidth = 620;
        MinHeight = 440;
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
            Text = "File Libraries",
            FontSize = 22,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64)),
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
        });
        header.Children.Add(Button("Refresh", BuildUi));
        header.Children.Add(Button("Close", Close));
        DockPanel.SetDock(header, Dock.Top);
        shell.Children.Add(header);

        _status.Foreground = Brushes.DimGray;
        _status.Margin = new Thickness(0, 8, 0, 0);
        DockPanel.SetDock(_status, Dock.Bottom);
        shell.Children.Add(_status);

        TabControl tabs = new();
        tabs.Items.Add(BuildTab("Images", "images"));
        tabs.Items.Add(BuildTab("Movies", "movies"));
        tabs.Items.Add(BuildTab("Models", "models"));
        tabs.Items.Add(BuildTab("Sounds", "sounds"));
        tabs.Items.Add(BuildTab("Fonts", "fonts"));
        tabs.Items.Add(BuildTab("Shaders", "shaders"));
        tabs.Items.Add(BuildTab("Lists", "lists"));
        tabs.Items.Add(BuildTab("Filters", "filters"));
        tabs.Items.Add(BuildTab("DAT", "data"));
        tabs.Items.Add(BuildTab("XML", "xml"));
        tabs.Items.Add(BuildTab("Executables", "executables"));
        shell.Children.Add(tabs);
    }

    private TabItem BuildTab(string title, string scope)
    {
        List<string> files = _state.GetFiles(scope);
        TextBox filter = new();
        ListBox list = new()
        {
            Background = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(190, 203, 216)),
            BorderThickness = new Thickness(1)
        };
        ScrollViewer.SetVerticalScrollBarVisibility(list, Avalonia.Controls.Primitives.ScrollBarVisibility.Visible);
        ScrollViewer.SetHorizontalScrollBarVisibility(list, Avalonia.Controls.Primitives.ScrollBarVisibility.Auto);
        TextBlock count = new()
        {
            Foreground = Brushes.DimGray,
            Margin = new Thickness(0, 0, 0, 8)
        };

        void RefreshFiltered()
        {
            string filterText = (filter.Text ?? string.Empty).Trim();
            List<string> filtered = string.IsNullOrWhiteSpace(filterText)
                ? files
                : files
                    .Where(file => file.Contains(filterText, StringComparison.OrdinalIgnoreCase))
                    .ToList();

            list.ItemsSource = filtered;
            count.Text = filtered.Count == files.Count
                ? $"{files.Count} item(s)"
                : $"{filtered.Count} of {files.Count} item(s)";
        }

        filter.TextChanged += (_, _) => RefreshFiltered();
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedItem is string selected)
            {
                _status.Text = selected;
            }
        };

        DockPanel panel = new();
        StackPanel top = new()
        {
            Spacing = 4,
            Margin = new Thickness(0, 0, 0, 8)
        };
        top.Children.Add(new TextBlock { Text = "Filter", Foreground = Brushes.DimGray });
        top.Children.Add(filter);
        top.Children.Add(count);
        DockPanel.SetDock(top, Dock.Top);
        panel.Children.Add(top);
        panel.Children.Add(list);
        RefreshFiltered();

        return new TabItem
        {
            Header = title,
            Content = panel
        };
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
