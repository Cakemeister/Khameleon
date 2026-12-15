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
* -------------------------------------------------------------------------- */
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace Konfig;

internal sealed class SkinCatalogEditorWindow : Window
{
    private readonly List<string> _availableFiles;
    private readonly List<string> _configuredFiles;
    private readonly string _extension;
    private readonly Action<IReadOnlyList<string>> _applied;
    private readonly ListBox _available = new();
    private readonly ListBox _configured = new();
    private readonly TextBlock _status = new();

    public SkinCatalogEditorWindow(
        string title,
        IEnumerable<string> availableFiles,
        IEnumerable<string> configuredFiles,
        string extension,
        Action<IReadOnlyList<string>> applied)
    {
        Title = title;
        Width = 820;
        Height = 620;
        MinWidth = 620;
        MinHeight = 420;
        Background = Brushes.WhiteSmoke;
        _extension = extension;
        _availableFiles = NormalizeFiles(availableFiles, sort: true);
        _configuredFiles = NormalizeFiles(configuredFiles, sort: false);
        _applied = applied;
        BuildUi();
        RefreshLists();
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
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 0, 0, 10)
        };
        header.Children.Add(new TextBlock
        {
            Text = Title,
            FontSize = 22,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64)),
            VerticalAlignment = VerticalAlignment.Center
        });
        header.Children.Add(Button("Apply", Apply));
        header.Children.Add(Button("Close", Close));
        DockPanel.SetDock(header, Dock.Top);
        shell.Children.Add(header);

        _status.Foreground = Brushes.DimGray;
        _status.TextWrapping = TextWrapping.Wrap;
        _status.Margin = new Thickness(0, 8, 0, 0);
        DockPanel.SetDock(_status, Dock.Bottom);
        shell.Children.Add(_status);

        Grid grid = new()
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto,*"),
            ColumnSpacing = 12
        };
        grid.Children.Add(BuildListPanel("Files On Disk", _available));

        StackPanel commands = new()
        {
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center
        };
        commands.Children.Add(Button("Add ->", AddSelected));
        commands.Children.Add(Button("Remove", RemoveSelected));
        commands.Children.Add(Button("Clear", Clear));
        Grid.SetColumn(commands, 1);
        grid.Children.Add(commands);

        Control configured = BuildListPanel("Used By Skin", _configured);
        Grid.SetColumn(configured, 2);
        grid.Children.Add(configured);
        shell.Children.Add(grid);
    }

    private static Control BuildListPanel(string title, ListBox list)
    {
        DockPanel panel = new();
        TextBlock heading = new()
        {
            Text = title,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64)),
            Margin = new Thickness(0, 0, 0, 6)
        };
        DockPanel.SetDock(heading, Dock.Top);
        panel.Children.Add(heading);

        list.Background = Brushes.White;
        list.BorderBrush = new SolidColorBrush(Color.FromRgb(190, 203, 216));
        list.BorderThickness = new Thickness(1);
        ScrollViewer.SetVerticalScrollBarVisibility(list, ScrollBarVisibility.Visible);
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Auto);
        panel.Children.Add(list);
        return panel;
    }

    private void AddSelected()
    {
        if (_available.SelectedItem is not string selected)
        {
            return;
        }

        AddUnique(_configuredFiles, selected);
        RefreshLists();
    }

    private void RemoveSelected()
    {
        if (_configured.SelectedItem is not string selected)
        {
            return;
        }

        _configuredFiles.RemoveAll(file => string.Equals(file, selected, StringComparison.OrdinalIgnoreCase));
        RefreshLists();
    }

    private void Clear()
    {
        _configuredFiles.Clear();
        RefreshLists();
    }

    private void Apply()
    {
        _applied(_configuredFiles.ToList());
        _status.Foreground = new SolidColorBrush(Color.FromRgb(45, 107, 65));
        _status.Text = "Skin catalog updated. Save the skin to keep these changes.";
    }

    private void RefreshLists()
    {
        _available.ItemsSource = _availableFiles.ToList();
        _configured.ItemsSource = _configuredFiles.ToList();
    }

    private List<string> NormalizeFiles(IEnumerable<string> files, bool sort)
    {
        List<string> normalized = [];
        foreach (string file in files)
        {
            AddUnique(normalized, NormalizeFileName(file));
        }

        return sort
            ? normalized.OrderBy(static file => file, StringComparer.OrdinalIgnoreCase).ToList()
            : normalized;
    }

    private string NormalizeFileName(string value)
    {
        string fileName = Path.GetFileName((value ?? string.Empty).Trim());
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return string.Empty;
        }

        return fileName.EndsWith(_extension, StringComparison.OrdinalIgnoreCase)
            ? fileName
            : fileName + _extension;
    }

    private static void AddUnique(List<string> target, string value)
    {
        if (!string.IsNullOrWhiteSpace(value)
            && !target.Any(existing => string.Equals(existing, value, StringComparison.OrdinalIgnoreCase)))
        {
            target.Add(value);
        }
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
