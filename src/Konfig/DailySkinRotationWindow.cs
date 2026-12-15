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
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Khameleon.LibCore.Configuration;

namespace Konfig;

// Edits the daily skin rotation: the ordered list of skins the frontend steps through, one per day. The frontend
// starts on rotation[julian day number mod count], so the order here is the order the days follow.
internal sealed class DailySkinRotationWindow : Window
{
    private const int ScheduleDays = 7;

    private readonly List<string> _availableSkins;
    private readonly List<string> _rotation;
    private readonly Action<IReadOnlyList<string>> _saved;
    private readonly TextBox _filter = new();
    private readonly ListBox _availableList = new();
    private readonly ListBox _rotationList = new();
    private readonly TextBlock _schedule = new();

    public DailySkinRotationWindow(IEnumerable<string> availableSkins, IEnumerable<string> rotation, Action<IReadOnlyList<string>> saved)
    {
        Title = "Daily Skin Rotation";
        Width = 860;
        Height = 640;
        MinWidth = 640;
        MinHeight = 440;
        Background = Brushes.WhiteSmoke;
        _availableSkins = availableSkins
            .Where(static skin => !string.IsNullOrWhiteSpace(skin))
            .Select(static skin => Path.GetFileName(skin.Trim()))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(static skin => skin, StringComparer.OrdinalIgnoreCase)
            .ToList();
        _rotation = rotation
            .Where(static skin => !string.IsNullOrWhiteSpace(skin))
            .Select(static skin => skin.Trim())
            .ToList();
        _saved = saved;
        BuildUi();
        RefreshAvailable();
        RefreshRotation(selectedIndex: -1);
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
            Spacing = 4,
            Margin = new Thickness(0, 0, 0, 10)
        };
        header.Children.Add(new TextBlock
        {
            Text = Title,
            FontSize = 22,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64))
        });
        header.Children.Add(new TextBlock
        {
            Text = "Khameleon starts on a different skin each day, stepping through this list in order and wrapping " +
                   "around. Leave the list empty to always start on the configuration's Skin File. A skin given on " +
                   "the command line still takes precedence.",
            Foreground = Brushes.DimGray,
            TextWrapping = TextWrapping.Wrap
        });
        DockPanel.SetDock(header, Dock.Top);
        shell.Children.Add(header);

        StackPanel footer = new()
        {
            Spacing = 10,
            Margin = new Thickness(0, 10, 0, 0)
        };
        Border scheduleBorder = new()
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(190, 203, 216)),
            BorderThickness = new Thickness(1),
            Background = new SolidColorBrush(Color.FromRgb(251, 253, 255)),
            Padding = new Thickness(10, 8),
            Child = _schedule
        };
        _schedule.FontFamily = new FontFamily("Consolas, Menlo, DejaVu Sans Mono, monospace");
        _schedule.TextWrapping = TextWrapping.Wrap;
        footer.Children.Add(scheduleBorder);
        StackPanel buttons = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8
        };
        buttons.Children.Add(Button("OK", Save));
        buttons.Children.Add(Button("Cancel", Close));
        footer.Children.Add(buttons);
        DockPanel.SetDock(footer, Dock.Bottom);
        shell.Children.Add(footer);

        Grid lists = new()
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto,*")
        };
        shell.Children.Add(lists);

        DockPanel availablePanel = new();
        StackPanel availableTop = new()
        {
            Spacing = 4,
            Margin = new Thickness(0, 0, 0, 6)
        };
        availableTop.Children.Add(Label("Available Skins"));
        _filter.PlaceholderText = "Filter";
        _filter.TextChanged += (_, _) => RefreshAvailable();
        availableTop.Children.Add(_filter);
        DockPanel.SetDock(availableTop, Dock.Top);
        availablePanel.Children.Add(availableTop);
        StyleList(_availableList);
        _availableList.SelectionMode = SelectionMode.Multiple;
        _availableList.DoubleTapped += (_, _) => AddSelected();
        _availableList.KeyDown += (_, args) =>
        {
            if (args.Key == Key.Enter)
            {
                AddSelected();
                args.Handled = true;
            }
        };
        availablePanel.Children.Add(_availableList);
        lists.Children.Add(availablePanel);

        StackPanel moveButtons = new()
        {
            Spacing = 8,
            Margin = new Thickness(10, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        moveButtons.Children.Add(Button("Add >", AddSelected));
        moveButtons.Children.Add(Button("< Remove", RemoveSelected));
        moveButtons.Children.Add(Button("Move Up", () => MoveSelected(-1)));
        moveButtons.Children.Add(Button("Move Down", () => MoveSelected(1)));
        moveButtons.Children.Add(Button("Clear", ClearRotation));
        Grid.SetColumn(moveButtons, 1);
        lists.Children.Add(moveButtons);

        DockPanel rotationPanel = new();
        TextBlock rotationLabel = Label("Rotation Order");
        rotationLabel.Margin = new Thickness(0, 0, 0, 6);
        DockPanel.SetDock(rotationLabel, Dock.Top);
        rotationPanel.Children.Add(rotationLabel);
        StyleList(_rotationList);
        _rotationList.DoubleTapped += (_, _) => RemoveSelected();
        _rotationList.KeyDown += (_, args) =>
        {
            if (args.Key == Key.Delete)
            {
                RemoveSelected();
                args.Handled = true;
            }
        };
        rotationPanel.Children.Add(_rotationList);
        Grid.SetColumn(rotationPanel, 2);
        lists.Children.Add(rotationPanel);
    }

    private void RefreshAvailable()
    {
        string filterText = (_filter.Text ?? string.Empty).Trim();
        _availableList.ItemsSource = string.IsNullOrWhiteSpace(filterText)
            ? _availableSkins.ToList()
            : _availableSkins.Where(skin => skin.Contains(filterText, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    // The rotation list shows each entry's place in the order and marks today's; a skin may appear more than once to
    // take more days of the rotation.
    private void RefreshRotation(int selectedIndex)
    {
        int todayIndex = TodayIndex();
        List<string> rows = [];
        for (int i = 0; i < _rotation.Count; i++)
        {
            string row = $"{i + 1,2}. {_rotation[i]}";
            if (i == todayIndex)
            {
                row += "   (today)";
            }

            if (!_availableSkins.Contains(_rotation[i], StringComparer.OrdinalIgnoreCase))
            {
                row += "   (not found)";
            }

            rows.Add(row);
        }

        _rotationList.ItemsSource = rows;
        _rotationList.SelectedIndex = selectedIndex >= 0 && selectedIndex < rows.Count ? selectedIndex : -1;
        RefreshSchedule();
    }

    private void RefreshSchedule()
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        if (_rotation.Count == 0)
        {
            _schedule.Text = "No rotation: Khameleon always starts on the Skin File.";
            return;
        }

        Params rotation = new()
        {
            DailySkins = _rotation.ToList()
        };
        List<string> lines =
        [
            $"Julian day {Params.JulianDayNumber(today).ToString(CultureInfo.InvariantCulture)} mod {_rotation.Count} = {TodayIndex() + 1}",
        ];
        for (int day = 0; day < ScheduleDays; day++)
        {
            DateOnly date = today.AddDays(day);
            string when = day == 0 ? "Today" : day == 1 ? "Tomorrow" : date.ToString("dddd", CultureInfo.CurrentCulture);
            lines.Add($"{when,-10} {date.ToString("MMM d", CultureInfo.CurrentCulture),-7} {rotation.GetDailySkin(date)}");
        }

        _schedule.Text = string.Join(Environment.NewLine, lines);
    }

    private int TodayIndex()
    {
        if (_rotation.Count == 0)
        {
            return -1;
        }

        return (int)(Params.JulianDayNumber(DateOnly.FromDateTime(DateTime.Now)) % _rotation.Count);
    }

    private void AddSelected()
    {
        List<string> selected = _availableList.SelectedItems?.Cast<string>().ToList() ?? [];
        if (selected.Count == 0)
        {
            return;
        }

        // Kept in the available list's order, which is alphabetical, whatever order they were clicked in.
        selected = selected.OrderBy(static skin => skin, StringComparer.OrdinalIgnoreCase).ToList();
        int insertAt = _rotationList.SelectedIndex >= 0 ? _rotationList.SelectedIndex + 1 : _rotation.Count;
        _rotation.InsertRange(insertAt, selected);
        RefreshRotation(insertAt + selected.Count - 1);
    }

    private void RemoveSelected()
    {
        int index = _rotationList.SelectedIndex;
        if (index < 0 || index >= _rotation.Count)
        {
            return;
        }

        _rotation.RemoveAt(index);
        RefreshRotation(Math.Min(index, _rotation.Count - 1));
    }

    private void MoveSelected(int direction)
    {
        int index = _rotationList.SelectedIndex;
        int target = index + direction;
        if (index < 0 || index >= _rotation.Count || target < 0 || target >= _rotation.Count)
        {
            return;
        }

        (_rotation[index], _rotation[target]) = (_rotation[target], _rotation[index]);
        RefreshRotation(target);
    }

    private void ClearRotation()
    {
        _rotation.Clear();
        RefreshRotation(selectedIndex: -1);
    }

    private void Save()
    {
        _saved(_rotation.ToList());
        Close();
    }

    private static void StyleList(ListBox list)
    {
        list.Background = Brushes.White;
        list.BorderBrush = new SolidColorBrush(Color.FromRgb(190, 203, 216));
        list.BorderThickness = new Thickness(1);
        ScrollViewer.SetVerticalScrollBarVisibility(list, ScrollBarVisibility.Visible);
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Auto);
    }

    private static TextBlock Label(string text)
        => new()
        {
            Text = text,
            FontSize = 15,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64))
        };

    private static Button Button(string text, Action action)
    {
        Button button = new()
        {
            Content = text,
            Padding = new Thickness(12, 6),
            MinWidth = 96,
            HorizontalContentAlignment = HorizontalAlignment.Center
        };
        button.Click += (_, _) => action();
        return button;
    }
}
