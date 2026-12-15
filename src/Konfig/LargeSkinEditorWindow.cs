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
using Khameleon.LibCore.Primitives;
using Khameleon.LibCore.UI;

namespace Konfig;

internal sealed class LargeSkinEditorWindow : Window
{
    private const float MinimumObjectSize = 1.0f;

    private readonly Func<SkinScreen?> _getScreen;
    private readonly Func<Skin> _getSkin;
    private readonly Func<UIObject?> _getSelectedObject;
    private readonly Func<int> _getCanvasWidth;
    private readonly Func<int> _getCanvasHeight;
    private readonly Action<UIObject?> _selectObject;
    private readonly Action _changed;
    private readonly SkinEditorPreviewAssetService _previewAssets;
    private readonly Border _stage = new()
    {
        Background = Brushes.Black,
        BorderBrush = new SolidColorBrush(Color.FromRgb(104, 117, 133)),
        BorderThickness = new Thickness(1)
    };
    private readonly ListBox _objectList = new();
    private readonly CheckBox _showBackground = new() { Content = "Show Background", IsChecked = true };
    private readonly TextBox _nudgeAmount = new() { Text = "8", Width = 64 };
    private bool _refreshingList;
    private UIObject? _dragObject;
    private Point _dragStart;
    private KHRect _dragStartRect;
    private LargeEditorDragMode _dragMode;
    private bool _dragChanged;

    public LargeSkinEditorWindow(
        Func<SkinScreen?> getScreen,
        Func<Skin> getSkin,
        Func<UIObject?> getSelectedObject,
        Func<int> getCanvasWidth,
        Func<int> getCanvasHeight,
        Action<UIObject?> selectObject,
        Action changed,
        SkinEditorPreviewAssetService previewAssets)
    {
        _getScreen = getScreen;
        _getSkin = getSkin;
        _getSelectedObject = getSelectedObject;
        _getCanvasWidth = getCanvasWidth;
        _getCanvasHeight = getCanvasHeight;
        _selectObject = selectObject;
        _changed = changed;
        _previewAssets = previewAssets;

        Title = "Skin Editor Window";
        Width = 1280;
        Height = CalculateInitialHeight(Width, _getCanvasWidth(), _getCanvasHeight());
        MinWidth = 860;
        MinHeight = 580;
        Background = Brushes.WhiteSmoke;
        BuildUi();
        RefreshEditor();
    }

    public void RefreshEditor()
    {
        RefreshObjectList();
        RenderStage();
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
            Text = "Editor Window",
            FontSize = 22,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64)),
            VerticalAlignment = VerticalAlignment.Center
        });
        _showBackground.PropertyChanged += (_, args) =>
        {
            if (args.Property == CheckBox.IsCheckedProperty)
            {
                RenderStage();
            }
        };
        header.Children.Add(_showBackground);
        header.Children.Add(Button("Refresh", RefreshEditor));
        header.Children.Add(Button("Close", Close));
        DockPanel.SetDock(header, Dock.Top);
        shell.Children.Add(header);

        Grid grid = new()
        {
            ColumnDefinitions = new ColumnDefinitions("*,260"),
            ColumnSpacing = 12
        };
        shell.Children.Add(grid);

        _stage.SizeChanged += (_, _) => RenderStage();
        grid.Children.Add(_stage);

        StackPanel right = new()
        {
            Spacing = 8
        };
        right.Children.Add(new TextBlock { Text = "Objects", FontWeight = FontWeight.SemiBold });
        _objectList.SelectionChanged += (_, _) =>
        {
            if (_refreshingList)
            {
                return;
            }

            if (_objectList.SelectedItem is ListBoxItem item && item.Tag is UIObject obj)
            {
                _selectObject(obj);
                RenderStage();
            }
        };
        right.Children.Add(_objectList);
        right.Children.Add(BuildNudgeControls());
        right.Children.Add(new TextBlock
        {
            Text = "Drag objects to move them. Drag near an edge or corner to resize.",
            Foreground = Brushes.DimGray,
            TextWrapping = TextWrapping.Wrap
        });
        Grid.SetColumn(right, 1);
        grid.Children.Add(right);
    }

    private void RefreshObjectList()
    {
        SkinScreen? screen = _getScreen();
        UIObject? selected = _getSelectedObject();
        _refreshingList = true;
        try
        {
            _objectList.SelectedItem = null;
            _objectList.Items.Clear();
            if (screen is null)
            {
                return;
            }

            if (screen.BackgroundObject is not null)
            {
                AddObjectItem(screen.BackgroundObject, selected, "Background: ");
            }

            foreach (UIObject obj in screen.Objects)
            {
                AddObjectItem(obj, selected, string.Empty);
            }
        }
        finally
        {
            _refreshingList = false;
        }
    }

    private void AddObjectItem(UIObject obj, UIObject? selected, string prefix)
    {
        ListBoxItem item = new()
        {
            Content = prefix + GetObjectLabel(obj),
            Tag = obj
        };
        _objectList.Items.Add(item);
        if (ReferenceEquals(obj, selected))
        {
            _objectList.SelectedItem = item;
        }
    }

    private void RenderStage()
    {
        SkinScreen? screen = _getScreen();
        UIObject? selected = _getSelectedObject();
        bool showBackground = _showBackground.IsChecked == true;
        double width = _stage.Bounds.Width > 1.0 ? _stage.Bounds.Width : 640.0;
        double height = _stage.Bounds.Height > 1.0 ? _stage.Bounds.Height : 420.0;

        if (screen is null)
        {
            Canvas root = new()
            {
                Width = width,
                Height = height,
                Background = Brushes.Black
            };
            root.Children.Add(new TextBlock
            {
                Text = "No screen selected.",
                Foreground = Brushes.White,
                Margin = new Thickness(12)
            });
            _stage.Child = root;
            return;
        }

        SkinEditorCanvasTransform transform = SkinEditorCanvas.Fit(width, height, _getCanvasWidth(), _getCanvasHeight());
        Canvas canvas = new()
        {
            Width = transform.Width,
            Height = transform.Height,
            Background = showBackground ? ToBrush(screen.BackgroundColor) : Brushes.Black,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        foreach (UIObject obj in ObjectsForStage(screen, showBackground))
        {
            AddObjectVisual(canvas, screen, obj, selected, transform);
        }

        _stage.Child = canvas;
    }

    private static double CalculateInitialHeight(double windowWidth, double canvasWidth, double canvasHeight)
    {
        double stageWidth = Math.Max(1.0, windowWidth - 14.0 - 14.0 - 260.0 - 12.0);
        double stageHeight = stageWidth * Math.Max(1.0, canvasHeight) / Math.Max(1.0, canvasWidth);
        double headerAndMargins = 22.0 + 10.0 + 14.0 + 14.0 + 60.0;
        return Math.Max(580.0, stageHeight + headerAndMargins);
    }

    private void AddObjectVisual(Canvas canvas, SkinScreen screen, UIObject obj, UIObject? selected, SkinEditorCanvasTransform transform)
    {
        double x = transform.ToCanvasX(obj.Rect.X);
        double y = transform.ToCanvasY(obj.Rect.Y);
        double width = Math.Max(4.0, transform.ToCanvasX(obj.Rect.Width));
        double height = Math.Max(4.0, transform.ToCanvasY(obj.Rect.Height));
        bool isSelected = ReferenceEquals(obj, selected);
        bool isBackgroundObject = ReferenceEquals(screen.BackgroundObject, obj);
        IBrush? previewBrush = _previewAssets.CreatePreviewBrush(_getSkin(), screen, obj);

        Border visual = new()
        {
            Width = width,
            Height = height,
            Background = previewBrush
                ?? (isBackgroundObject
                    ? new SolidColorBrush(Color.FromArgb(70, 80, 150, 92))
                    : new SolidColorBrush(Color.FromArgb(46, 255, 255, 255))),
            BorderBrush = isSelected ? Brushes.DodgerBlue : Brushes.White,
            BorderThickness = new Thickness(isSelected ? 2 : 1),
            Child = new TextBlock
            {
                Text = GetObjectLabel(obj),
                Foreground = Brushes.White,
                FontSize = 12,
                Margin = new Thickness(4, 2),
                TextTrimming = TextTrimming.CharacterEllipsis,
                Background = new SolidColorBrush(Color.FromArgb(138, 0, 0, 0))
            }
        };

        visual.PointerPressed += (_, args) =>
        {
            Point local = args.GetPosition(visual);
            _selectObject(obj);
            SelectObjectItem(obj);
            _dragObject = obj;
            _dragMode = ResolveDragMode(local, width, height);
            _dragChanged = false;
            _dragStart = args.GetPosition(canvas);
            _dragStartRect = obj.Rect;
            args.Pointer.Capture(visual);
            args.Handled = true;
            visual.BorderBrush = Brushes.DodgerBlue;
            visual.BorderThickness = new Thickness(2);
        };
        visual.PointerMoved += (_, args) =>
        {
            if (!ReferenceEquals(_dragObject, obj))
            {
                return;
            }

            if (!args.GetCurrentPoint(canvas).Properties.IsLeftButtonPressed)
            {
                FinishDrag(obj, args.Pointer);
                args.Handled = true;
                return;
            }

            Point current = args.GetPosition(canvas);
            float dx = transform.ToEditorDeltaX(current.X - _dragStart.X);
            float dy = transform.ToEditorDeltaY(current.Y - _dragStart.Y);
            obj.Rect = ResolveDraggedBounds(_dragStartRect, _dragMode, dx, dy);
            SyncSceneFromRect(obj);
            Canvas.SetLeft(visual, transform.ToCanvasX(obj.Rect.X));
            Canvas.SetTop(visual, transform.ToCanvasY(obj.Rect.Y));
            visual.Width = Math.Max(4.0, transform.ToCanvasX(obj.Rect.Width));
            visual.Height = Math.Max(4.0, transform.ToCanvasY(obj.Rect.Height));
            _dragChanged = true;
            args.Handled = true;
        };
        visual.PointerReleased += (_, args) =>
        {
            FinishDrag(obj, args.Pointer);
            args.Handled = true;
        };
        visual.PointerCaptureLost += (_, _) => FinishDrag(obj);

        Canvas.SetLeft(visual, x);
        Canvas.SetTop(visual, y);
        canvas.Children.Add(visual);
        if (obj is UIGameList gameList)
        {
            SkinEditorGameListPreview.AddEntrySlots(canvas, gameList, transform);
        }
    }

    private void FinishDrag(UIObject obj, IPointer? pointer = null)
    {
        pointer?.Capture(null);
        if (!ReferenceEquals(_dragObject, obj))
        {
            return;
        }

        bool changed = _dragChanged;
        _dragObject = null;
        _dragMode = LargeEditorDragMode.None;
        _dragChanged = false;
        if (changed)
        {
            _changed();
        }
    }

    private void SelectObjectItem(UIObject obj)
    {
        _refreshingList = true;
        try
        {
            foreach (object? itemObject in _objectList.Items)
            {
                if (itemObject is ListBoxItem item && ReferenceEquals(item.Tag, obj))
                {
                    _objectList.SelectedItem = item;
                    return;
                }
            }
        }
        finally
        {
            _refreshingList = false;
        }
    }

    private static IEnumerable<UIObject> ObjectsForStage(SkinScreen screen, bool includeBackground)
    {
        if (includeBackground && screen.BackgroundObject is not null)
        {
            yield return screen.BackgroundObject;
        }

        foreach (UIObject obj in screen.Objects)
        {
            yield return obj;
        }
    }

    private static LargeEditorDragMode ResolveDragMode(Point local, double width, double height)
    {
        const double HandleSize = 12.0;
        bool left = local.X <= HandleSize;
        bool right = local.X >= Math.Max(0.0, width - HandleSize);
        bool top = local.Y <= HandleSize;
        bool bottom = local.Y >= Math.Max(0.0, height - HandleSize);

        LargeEditorDragMode mode = LargeEditorDragMode.None;
        if (left)
        {
            mode |= LargeEditorDragMode.Left;
        }
        else if (right)
        {
            mode |= LargeEditorDragMode.Right;
        }

        if (top)
        {
            mode |= LargeEditorDragMode.Top;
        }
        else if (bottom)
        {
            mode |= LargeEditorDragMode.Bottom;
        }

        return mode == LargeEditorDragMode.None ? LargeEditorDragMode.Move : mode;
    }

    private static KHRect ResolveDraggedBounds(KHRect start, LargeEditorDragMode mode, float dx, float dy)
    {
        float x = start.X;
        float y = start.Y;
        float width = start.Width;
        float height = start.Height;

        if (mode == LargeEditorDragMode.Move)
        {
            return new KHRect(x + dx, y + dy, Math.Max(MinimumObjectSize, width), Math.Max(MinimumObjectSize, height));
        }

        if ((mode & LargeEditorDragMode.Left) == LargeEditorDragMode.Left)
        {
            float right = start.Right;
            x = Math.Min(right - MinimumObjectSize, x + dx);
            width = right - x;
        }
        else if ((mode & LargeEditorDragMode.Right) == LargeEditorDragMode.Right)
        {
            width = Math.Max(MinimumObjectSize, start.Width + dx);
        }

        if ((mode & LargeEditorDragMode.Top) == LargeEditorDragMode.Top)
        {
            float bottom = start.Bottom;
            y = Math.Min(bottom - MinimumObjectSize, y + dy);
            height = bottom - y;
        }
        else if ((mode & LargeEditorDragMode.Bottom) == LargeEditorDragMode.Bottom)
        {
            height = Math.Max(MinimumObjectSize, start.Height + dy);
        }

        return new KHRect(x, y, Math.Max(MinimumObjectSize, width), Math.Max(MinimumObjectSize, height));
    }

    private Control BuildNudgeControls()
    {
        StackPanel panel = new()
        {
            Spacing = 6
        };
        StackPanel amount = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6
        };
        amount.Children.Add(new TextBlock
        {
            Text = "Nudge",
            Foreground = Brushes.DimGray,
            VerticalAlignment = VerticalAlignment.Center
        });
        amount.Children.Add(_nudgeAmount);
        panel.Children.Add(amount);

        WrapPanel buttons = new()
        {
            ItemSpacing = 6,
            LineSpacing = 6
        };
        buttons.Children.Add(SmallButton("X-", () => NudgeSelected(-ReadNudgeAmount(), 0.0f, 0.0f, 0.0f)));
        buttons.Children.Add(SmallButton("X+", () => NudgeSelected(ReadNudgeAmount(), 0.0f, 0.0f, 0.0f)));
        buttons.Children.Add(SmallButton("Y-", () => NudgeSelected(0.0f, -ReadNudgeAmount(), 0.0f, 0.0f)));
        buttons.Children.Add(SmallButton("Y+", () => NudgeSelected(0.0f, ReadNudgeAmount(), 0.0f, 0.0f)));
        buttons.Children.Add(SmallButton("W-", () => NudgeSelected(0.0f, 0.0f, -ReadNudgeAmount(), 0.0f)));
        buttons.Children.Add(SmallButton("W+", () => NudgeSelected(0.0f, 0.0f, ReadNudgeAmount(), 0.0f)));
        buttons.Children.Add(SmallButton("H-", () => NudgeSelected(0.0f, 0.0f, 0.0f, -ReadNudgeAmount())));
        buttons.Children.Add(SmallButton("H+", () => NudgeSelected(0.0f, 0.0f, 0.0f, ReadNudgeAmount())));
        panel.Children.Add(buttons);
        return panel;
    }

    private void NudgeSelected(float dx, float dy, float dw, float dh)
    {
        UIObject? obj = _getSelectedObject();
        if (obj is null)
        {
            return;
        }

        obj.Rect.X += dx;
        obj.Rect.Y += dy;
        obj.Rect.Width = Math.Max(MinimumObjectSize, obj.Rect.Width + dw);
        obj.Rect.Height = Math.Max(MinimumObjectSize, obj.Rect.Height + dh);
        SyncSceneFromRect(obj);
        _changed();
    }

    private float ReadNudgeAmount()
        => float.TryParse(
            _nudgeAmount.Text,
            System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture,
            out float amount)
            ? Math.Max(1.0f, amount)
            : 8.0f;

    private static void SyncSceneFromRect(UIObject obj)
    {
        obj.SceneParams.CenterX = obj.Rect.X + (obj.Rect.Width / 2.0f);
        obj.SceneParams.CenterY = obj.Rect.Y + (obj.Rect.Height / 2.0f);
        obj.SceneParams.SizeX = obj.Rect.Width;
        obj.SceneParams.SizeY = obj.Rect.Height;
        obj.Dirty = true;
    }

    private static string GetObjectLabel(UIObject obj)
        => string.IsNullOrWhiteSpace(obj.Name) ? obj.GetType().Name : $"{obj.Name} ({obj.GetType().Name})";

    private static SolidColorBrush ToBrush(KHColor color)
        => new(Color.FromArgb(color.A, color.R, color.G, color.B));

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

    private static Button SmallButton(string text, Action action)
    {
        Button button = new()
        {
            Content = text,
            Padding = new Thickness(8, 5),
            MinWidth = 48
        };
        button.Click += (_, _) => action();
        return button;
    }

    [Flags]
    private enum LargeEditorDragMode
    {
        None = 0,
        Move = 1,
        Left = 2,
        Right = 4,
        Top = 8,
        Bottom = 16
    }
}
