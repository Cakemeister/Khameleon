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

internal sealed class ConfigLibraryWindow : Window
{
    private readonly KonfigState _state;
    private readonly Action _saved;
    private readonly List<string> _activeEmulators;
    private readonly List<string> _activeCategories;
    private readonly ListBox _availableEmulators = new();
    private readonly ListBox _configuredEmulators = new();
    private readonly ListBox _availableCategories = new();
    private readonly ListBox _configuredCategories = new();
    private readonly TextBlock _status = new();
    private bool _dirty;
    private bool _allowClose;
    private bool _closePromptOpen;

    public ConfigLibraryWindow(KonfigState state, Action saved)
    {
        _state = state;
        _saved = saved;
        _activeEmulators = string.IsNullOrWhiteSpace(state.Config.DefaultEmulator) ? [] : [state.Config.DefaultEmulator];
        _activeCategories = string.IsNullOrWhiteSpace(state.Config.DefaultGameCategory) ? [] : [state.Config.DefaultGameCategory];
        Title = "Configuration Defaults";
        Width = 940;
        Height = 680;
        MinWidth = 740;
        MinHeight = 520;
        Background = Brushes.WhiteSmoke;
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
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 0, 0, 10)
        };
        header.Children.Add(new TextBlock
        {
            Text = "Configuration Defaults",
            FontSize = 22,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64)),
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
        });
        header.Children.Add(Button("Save", Save));
        header.Children.Add(Button("Close", RequestClose));
        DockPanel.SetDock(header, Dock.Top);
        shell.Children.Add(header);

        _status.Foreground = Brushes.DimGray;
        _status.TextWrapping = TextWrapping.Wrap;
        _status.Margin = new Thickness(0, 8, 0, 0);
        DockPanel.SetDock(_status, Dock.Bottom);
        shell.Children.Add(_status);

        Grid grid = new()
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            RowDefinitions = new RowDefinitions("*,*"),
            ColumnSpacing = 12,
            RowSpacing = 12
        };
        grid.Children.Add(BuildLibraryPanel(
            "Emulators On Disk",
            _availableEmulators,
            Button("Set Default ->", () => SetDefault(_availableEmulators, _activeEmulators, ".emu"))));

        Control configuredEmulators = BuildDefaultPanel(
            "Default Emulator",
            _configuredEmulators,
            () => ClearDefault(_configuredEmulators, _activeEmulators));
        Grid.SetColumn(configuredEmulators, 1);
        grid.Children.Add(configuredEmulators);

        Control availableCategories = BuildLibraryPanel(
            "Categories On Disk",
            _availableCategories,
            Button("Set Default ->", () => SetDefault(_availableCategories, _activeCategories, ".kat")));
        Grid.SetRow(availableCategories, 1);
        grid.Children.Add(availableCategories);

        Control configuredCategories = BuildDefaultPanel(
            "Default Game Category",
            _configuredCategories,
            () => ClearDefault(_configuredCategories, _activeCategories));
        Grid.SetColumn(configuredCategories, 1);
        Grid.SetRow(configuredCategories, 1);
        grid.Children.Add(configuredCategories);

        shell.Children.Add(grid);
    }

    private static Control BuildLibraryPanel(string title, ListBox list, Button addButton)
    {
        DockPanel panel = PanelShell(title);
        DockPanel.SetDock(addButton, Dock.Bottom);
        addButton.Margin = new Thickness(0, 8, 0, 0);
        panel.Children.Add(addButton);
        panel.Children.Add(StyleList(list));
        return panel;
    }

    private static Control BuildDefaultPanel(string title, ListBox list, Action clear)
    {
        DockPanel panel = PanelShell(title);
        StackPanel buttons = new()
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(0, 8, 0, 0)
        };
        buttons.Children.Add(Button("Clear", clear));
        DockPanel.SetDock(buttons, Dock.Bottom);
        panel.Children.Add(buttons);
        panel.Children.Add(StyleList(list));
        return panel;
    }

    private static DockPanel PanelShell(string title)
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
        return panel;
    }

    private static ListBox StyleList(ListBox list)
    {
        list.Background = Brushes.White;
        list.BorderBrush = new SolidColorBrush(Color.FromRgb(190, 203, 216));
        list.BorderThickness = new Thickness(1);
        ScrollViewer.SetVerticalScrollBarVisibility(list, Avalonia.Controls.Primitives.ScrollBarVisibility.Visible);
        ScrollViewer.SetHorizontalScrollBarVisibility(list, Avalonia.Controls.Primitives.ScrollBarVisibility.Auto);
        return list;
    }

    private void RefreshLists()
    {
        _availableEmulators.ItemsSource = _state.GetFiles("emulators")
            .Where(file => !_activeEmulators.Any(active => string.Equals(active, file, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        _configuredEmulators.ItemsSource = _activeEmulators.ToList();
        _availableCategories.ItemsSource = _state.GetFiles("categories")
            .Where(file => !_activeCategories.Any(active => string.Equals(active, file, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        _configuredCategories.ItemsSource = _activeCategories.ToList();
    }

    private void SetDefault(ListBox source, List<string> target, string extension)
    {
        if (source.SelectedItem is not string selected)
        {
            return;
        }

        string normalized = NormalizeFileName(selected, extension);
        target.Clear();
        target.Add(normalized);

        RefreshLists();
        _dirty = true;
    }

    private void ClearDefault(ListBox list, List<string> target)
    {
        if (list.SelectedItem is not string selected)
        {
            return;
        }

        target.RemoveAll(item => string.Equals(item, selected, StringComparison.OrdinalIgnoreCase));
        RefreshLists();
        _dirty = true;
    }

    private void Save()
    {
        _state.SaveConfigLibraryLists(_activeEmulators, _activeCategories);
        _dirty = false;
        _saved();
        _status.Foreground = new SolidColorBrush(Color.FromRgb(45, 107, 65));
        _status.Text = _state.Status;
        RefreshLists();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (!_allowClose && _dirty)
        {
            e.Cancel = true;
            ShowUnsavedChangesPrompt();
        }

        base.OnClosing(e);
    }

    private void RequestClose()
        => Close();

    private void SaveAndClose()
    {
        Save();
        CloseAfterPrompt();
    }

    private void CloseAfterPrompt()
    {
        _allowClose = true;
        Close();
    }

    private void ShowUnsavedChangesPrompt()
    {
        if (_closePromptOpen)
        {
            return;
        }

        _closePromptOpen = true;
        UnsavedChangesWindow prompt = new(
            "configuration defaults",
            SaveAndClose,
            CloseAfterPrompt);
        prompt.Closed += (_, _) => _closePromptOpen = false;
        prompt.Show(this);
    }

    private static string NormalizeFileName(string value, string extension)
    {
        string fileName = Path.GetFileName((value ?? string.Empty).Trim());
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return string.Empty;
        }

        return fileName.EndsWith(extension, StringComparison.OrdinalIgnoreCase) ? fileName : fileName + extension;
    }

    private static Button Button(string text, Action action)
    {
        Button button = new()
        {
            Content = text,
            Padding = new Thickness(12, 6),
            MinWidth = 78
        };
        button.Click += (_, _) => action();
        return button;
    }
}
