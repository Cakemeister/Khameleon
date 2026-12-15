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
using Khameleon.LibCore.Input;
using Khameleon.LibCore.UI;

namespace Konfig;

internal sealed class ObjectAnimationsWindow : Window
{
    private readonly UIObject _object;
    private readonly IReadOnlyList<string> _animationNames;
    private readonly string _animationDirectory;
    private readonly Action _animationLibraryChanged;
    private readonly Action _changed;
    private readonly StackPanel _eventRows = new() { Spacing = 8 };
    private readonly StackPanel _cannedRows = new() { Spacing = 8 };
    private readonly TextBlock _status = new();

    public ObjectAnimationsWindow(
        UIObject obj,
        IReadOnlyList<string> animationNames,
        string animationDirectory,
        Action animationLibraryChanged,
        Action changed)
    {
        _object = obj;
        _animationNames = animationNames;
        _animationDirectory = animationDirectory;
        _animationLibraryChanged = animationLibraryChanged;
        _changed = changed;
        Title = "Object Animations";
        Width = 980;
        Height = 780;
        MinWidth = 760;
        MinHeight = 520;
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
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Margin = new Thickness(0, 0, 0, 10)
        };
        header.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(_object.Name) ? _object.GetType().Name : $"{_object.Name} ({_object.GetType().Name})",
            FontSize = 20,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64)),
            VerticalAlignment = VerticalAlignment.Center
        });
        header.Children.Add(Button("Add Event", AddEventAnimation));
        header.Children.Add(Button("Add Canned", AddCannedAnimation));
        header.Children.Add(Button("Close", Close));
        DockPanel.SetDock(header, Dock.Top);
        shell.Children.Add(header);

        _status.Foreground = Brushes.DimGray;
        _status.TextWrapping = TextWrapping.Wrap;
        _status.Margin = new Thickness(0, 8, 0, 0);
        DockPanel.SetDock(_status, Dock.Bottom);
        shell.Children.Add(_status);

        ScrollViewer scroller = new();
        StackPanel body = new()
        {
            Spacing = 14
        };
        scroller.Content = body;
        shell.Children.Add(scroller);

        body.Children.Add(Section("Event Animations"));
        body.Children.Add(new TextBlock
        {
            Text = "Event animations reference animation clips loaded by the skin's AnimationFiles list.",
            Foreground = Brushes.DimGray,
            TextWrapping = TextWrapping.Wrap
        });
        body.Children.Add(_eventRows);

        body.Children.Add(Section("Canned Animations"));
        body.Children.Add(new TextBlock
        {
            Text = "Canned animations preserve the XML attributes used by existing skins.",
            Foreground = Brushes.DimGray,
            TextWrapping = TextWrapping.Wrap
        });
        body.Children.Add(_cannedRows);

        RefreshRows();
    }

    private void RefreshRows()
    {
        _eventRows.Children.Clear();
        if (_object.EventAnimations.Count == 0)
        {
            _eventRows.Children.Add(EmptyText("No event animations."));
        }
        else
        {
            for (int i = 0; i < _object.EventAnimations.Count; i++)
            {
                _eventRows.Children.Add(BuildEventRow(_object.EventAnimations[i]));
            }
        }

        _cannedRows.Children.Clear();
        if (_object.CannedAnimations.Count == 0)
        {
            _cannedRows.Children.Add(EmptyText("No canned animations."));
        }
        else
        {
            for (int i = 0; i < _object.CannedAnimations.Count; i++)
            {
                _cannedRows.Children.Add(BuildCannedRow(_object.CannedAnimations[i]));
            }
        }
    }

    private Control BuildEventRow(UiEventAnimation animation)
    {
        Grid row = new()
        {
            ColumnDefinitions = new ColumnDefinitions("150,*,86,86"),
            ColumnSpacing = 8
        };

        ComboBox eventCode = new()
        {
            ItemsSource = Enum.GetValues<EventCode>(),
            SelectedItem = animation.EventCode
        };
        eventCode.SelectionChanged += (_, _) =>
        {
            if (eventCode.SelectedItem is EventCode selected)
            {
                Apply(() => animation.EventCode = selected);
            }
        };
        row.Children.Add(eventCode);

        ComboBox animationName = EditableAnimationName(animation.AnimationName);
        animationName.PropertyChanged += (_, args) =>
        {
            if (args.Property == ComboBox.TextProperty)
            {
                Apply(() => animation.AnimationName = animationName.Text?.Trim() ?? string.Empty);
            }
        };
        animationName.SelectionChanged += (_, _) =>
        {
            if (animationName.SelectedItem is string selected)
            {
                Apply(() => animation.AnimationName = selected.Trim());
            }
        };
        Grid.SetColumn(animationName, 1);
        row.Children.Add(animationName);

        Button edit = Button("Edit...", () => EditAnimation(animation.AnimationName));
        Grid.SetColumn(edit, 2);
        row.Children.Add(edit);

        Button remove = Button("Remove", () =>
        {
            _object.EventAnimations.Remove(animation);
            Apply(static () => { });
            RefreshRows();
        });
        Grid.SetColumn(remove, 3);
        row.Children.Add(remove);

        return row;
    }

    private Control BuildCannedRow(UiCannedAnimation animation)
    {
        Border frame = new()
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(190, 203, 216)),
            BorderThickness = new Thickness(1),
            Background = Brushes.White,
            Padding = new Thickness(10)
        };
        Grid grid = new()
        {
            ColumnDefinitions = new ColumnDefinitions("150,*,*,*,86"),
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto"),
            ColumnSpacing = 8,
            RowSpacing = 8
        };
        frame.Child = grid;

        ComboBox eventCode = new()
        {
            ItemsSource = Enum.GetValues<EventCode>(),
            SelectedItem = animation.EventCode
        };
        eventCode.SelectionChanged += (_, _) =>
        {
            if (eventCode.SelectedItem is EventCode selected)
            {
                Apply(() => animation.EventCode = selected);
            }
        };
        grid.Children.Add(eventCode);

        AddTextCell(grid, "Animation", animation.Animation, value => animation.Animation = value, 1, 0);
        AddTextCell(grid, "Type", animation.Type, value => animation.Type = value, 2, 0, "e.g. elastic, normal, pulse");
        AddTextCell(grid, "Start", animation.Start, value => animation.Start = value, 3, 0, "left, right, top or bottom");

        Button remove = Button("Remove", () =>
        {
            _object.CannedAnimations.Remove(animation);
            Apply(static () => { });
            RefreshRows();
        });
        Grid.SetColumn(remove, 4);
        grid.Children.Add(remove);

        AddTextCell(grid, "Rest", animation.Rest, value => animation.Rest = value, 0, 1, "e.g. pulse");
        AddTextCell(grid, "Time", animation.Time, value => animation.Time = value, 1, 1, "seconds, e.g. 1.2");
        AddTextCell(grid, "Delay", animation.Delay, value => animation.Delay = value, 2, 1, "seconds, e.g. 0.5");
        AddTextCell(grid, "In", animation.In, value => animation.In = value, 3, 1);
        AddTextCell(grid, "Out", animation.Out, value => animation.Out = value, 0, 2);
        AddTextCell(grid, "Length", animation.Length, value => animation.Length = value, 1, 2, "seconds, e.g. 1.2");
        AddTextCell(grid, "End (exit to side)", animation.End, value => animation.End = value, 2, 2, "left, right, top or bottom");

        return frame;
    }

    private void AddTextCell(Grid grid, string label, string value, Action<string> apply, int column, int row, string? hint = null)
    {
        StackPanel stack = new()
        {
            Spacing = 3
        };
        stack.Children.Add(new TextBlock { Text = label, Foreground = Brushes.DimGray });
        TextBox input = new()
        {
            Text = value,
            PlaceholderText = hint
        };
        input.TextChanged += (_, _) => Apply(() => apply(input.Text?.Trim() ?? string.Empty));
        stack.Children.Add(input);
        Grid.SetColumn(stack, column);
        Grid.SetRow(stack, row);
        grid.Children.Add(stack);
    }

    private void AddEventAnimation()
    {
        string animationName = _animationNames.Count > 0 ? _animationNames[0] : string.Empty;
        _object.EventAnimations.Add(new UiEventAnimation
        {
            EventCode = EventCode.Rest,
            AnimationName = animationName,
            Canned = false
        });
        Apply(static () => { });
        RefreshRows();
    }

    private void AddCannedAnimation()
    {
        _object.CannedAnimations.Add(new UiCannedAnimation
        {
            EventCode = EventCode.Rest
        });
        Apply(static () => { });
        RefreshRows();
    }

    private ComboBox EditableAnimationName(string value)
        => new()
        {
            IsEditable = true,
            ItemsSource = _animationNames.ToArray(),
            Text = value
        };

    private void EditAnimation(string animationName)
    {
        if (!AnimationClipEditorWindow.TryCreate(
                _animationDirectory,
                animationName,
                _animationLibraryChanged,
                out AnimationClipEditorWindow? window,
                out string error))
        {
            _status.Foreground = Brushes.Firebrick;
            _status.Text = error;
            return;
        }

        window!.Show(this);
        _status.Foreground = Brushes.DimGray;
        _status.Text = $"Editing animation clip {animationName}.";
    }

    private static TextBlock Section(string title)
        => new()
        {
            Text = title,
            FontSize = 17,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64))
        };

    private static TextBlock EmptyText(string text)
        => new()
        {
            Text = text,
            Foreground = Brushes.DimGray,
            FontStyle = FontStyle.Italic
        };

    private void Apply(Action apply)
    {
        apply();
        _object.Dirty = true;
        _changed();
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
