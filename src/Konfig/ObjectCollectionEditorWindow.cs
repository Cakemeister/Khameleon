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
using Khameleon.LibCore.Primitives;
using Khameleon.LibCore.UI;
using Khameleon.LibCore.Images;

namespace Konfig;

internal sealed class ObjectCollectionEditorWindow : Window
{
    private readonly List<UIObject> _objects;
    private readonly Func<IReadOnlyList<string>> _animationNames;
    private readonly string _animationDirectory;
    private readonly Action _animationLibraryChanged;
    private readonly Action _changed;
    private readonly ComboBox _newObjectType = new();
    private readonly ListBox _objectList = new();
    private readonly TextBlock _status = new();

    private static readonly string[] ObjectTypes =
    [
        nameof(UIImage),
        nameof(UIText),
        nameof(UIMultiline),
        nameof(UIMovie),
        nameof(UIGameList),
        nameof(UIShape),
        nameof(UIParticleSystem),
        nameof(UIButton),
        nameof(UIPanel),
        nameof(UIWindow),
        nameof(UIGrid)
    ];

    public ObjectCollectionEditorWindow(
        string title,
        List<UIObject> objects,
        Func<IReadOnlyList<string>> animationNames,
        string animationDirectory,
        Action animationLibraryChanged,
        Action changed)
    {
        _objects = objects;
        _animationNames = animationNames;
        _animationDirectory = animationDirectory;
        _animationLibraryChanged = animationLibraryChanged;
        _changed = changed;
        Title = title;
        Width = 760;
        Height = 680;
        MinWidth = 600;
        MinHeight = 460;
        Background = Brushes.WhiteSmoke;
        BuildUi(title);
        RefreshList();
    }

    private void BuildUi(string title)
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
            Text = title,
            FontSize = 20,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64)),
            VerticalAlignment = VerticalAlignment.Center
        });
        header.Children.Add(Button("Close", Close));
        DockPanel.SetDock(header, Dock.Top);
        shell.Children.Add(header);

        _status.Foreground = Brushes.DimGray;
        _status.Margin = new Thickness(0, 8, 0, 0);
        DockPanel.SetDock(_status, Dock.Bottom);
        shell.Children.Add(_status);

        Grid grid = new()
        {
            ColumnDefinitions = new ColumnDefinitions("*,220"),
            ColumnSpacing = 12
        };
        shell.Children.Add(grid);

        _objectList.DoubleTapped += (_, _) => OpenAdvanced();
        grid.Children.Add(_objectList);

        StackPanel actions = new()
        {
            Spacing = 8
        };
        actions.Children.Add(new TextBlock { Text = "New Child", FontWeight = FontWeight.SemiBold });
        _newObjectType.ItemsSource = ObjectTypes;
        _newObjectType.SelectedIndex = 0;
        actions.Children.Add(_newObjectType);
        actions.Children.Add(Button("Add", AddObject));
        actions.Children.Add(Button("Duplicate", DuplicateObject));
        actions.Children.Add(Button("Remove", RemoveObject));
        actions.Children.Add(Button("Move Up", () => MoveSelected(-1)));
        actions.Children.Add(Button("Move Down", () => MoveSelected(1)));
        actions.Children.Add(new TextBlock { Text = "Selected Child", FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 0) });
        actions.Children.Add(Button("Advanced...", OpenAdvanced));
        actions.Children.Add(Button("Condition...", OpenCondition));
        actions.Children.Add(Button("Animations...", OpenAnimations));
        actions.Children.Add(new TextBlock
        {
            Text = "Nested child objects are saved through LibCore with the parent Panel or Window.",
            Foreground = Brushes.DimGray,
            TextWrapping = TextWrapping.Wrap
        });
        Grid.SetColumn(actions, 1);
        grid.Children.Add(actions);
    }

    private void RefreshList()
    {
        UIObject? selected = SelectedObject();
        _objectList.Items.Clear();
        foreach (UIObject obj in _objects)
        {
            ListBoxItem item = new()
            {
                Content = GetObjectLabel(obj),
                Tag = obj
            };
            _objectList.Items.Add(item);
            if (ReferenceEquals(obj, selected))
            {
                _objectList.SelectedItem = item;
            }
        }

        _status.Text = $"{_objects.Count} child object(s).";
    }

    private UIObject? SelectedObject()
        => _objectList.SelectedItem is ListBoxItem item && item.Tag is UIObject obj ? obj : null;

    private void AddObject()
    {
        string typeName = _newObjectType.SelectedItem as string ?? nameof(UIImage);
        UIObject obj = CreateDefaultObject(typeName, _objects.Count + 1);
        _objects.Add(obj);
        MarkChanged("Child object added.");
        RefreshList();
        SelectObject(obj);
    }

    private void DuplicateObject()
    {
        UIObject? selected = SelectedObject();
        if (selected is null)
        {
            return;
        }

        UIObject duplicate = CloneObject(selected);
        duplicate.Name = BuildDuplicateName(selected.Name);
        duplicate.Rect.X += 64.0f;
        duplicate.Rect.Y += 64.0f;
        SyncSceneFromRect(duplicate);
        int index = _objects.IndexOf(selected);
        _objects.Insert(index < 0 ? _objects.Count : index + 1, duplicate);
        MarkChanged("Child object duplicated.");
        RefreshList();
        SelectObject(duplicate);
    }

    private void RemoveObject()
    {
        UIObject? selected = SelectedObject();
        if (selected is null)
        {
            return;
        }

        _objects.Remove(selected);
        MarkChanged("Child object removed.");
        RefreshList();
    }

    private void MoveSelected(int delta)
    {
        UIObject? selected = SelectedObject();
        if (selected is null)
        {
            return;
        }

        int index = _objects.IndexOf(selected);
        if (index < 0)
        {
            return;
        }

        int target = Math.Clamp(index + delta, 0, _objects.Count - 1);
        if (target == index)
        {
            return;
        }

        _objects.RemoveAt(index);
        _objects.Insert(target, selected);
        MarkChanged("Child order updated.");
        RefreshList();
        SelectObject(selected);
    }

    private void OpenAdvanced()
    {
        UIObject? selected = SelectedObject();
        if (selected is null)
        {
            return;
        }

        AdvancedElementOptionsWindow window = new(selected, () =>
        {
            selected.Dirty = true;
            MarkChanged("Child object updated.");
            RefreshList();
        });
        window.Show(this);
    }

    private void OpenCondition()
    {
        UIObject? selected = SelectedObject();
        if (selected is null)
        {
            return;
        }

        ConditionEditorWindow window = new(selected, () =>
        {
            selected.Dirty = true;
            MarkChanged("Child condition updated.");
            RefreshList();
        });
        window.Show(this);
    }

    private void OpenAnimations()
    {
        UIObject? selected = SelectedObject();
        if (selected is null)
        {
            return;
        }

        ObjectAnimationsWindow window = new(selected, _animationNames(), _animationDirectory, _animationLibraryChanged, () =>
        {
            selected.Dirty = true;
            MarkChanged("Child animations updated.");
            RefreshList();
        });
        window.Show(this);
    }

    private void SelectObject(UIObject obj)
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

    private void MarkChanged(string status)
    {
        _status.Text = status;
        _changed();
    }

    private static UIObject CreateDefaultObject(string typeName, int ordinal)
    {
        UIObject obj = typeName switch
        {
            nameof(UIText) => new UIText { Text = "Text", FontSize = 18.0f },
            nameof(UIMultiline) => new UIMultiline { Text = "Multiline text", FontSize = 16.0f },
            nameof(UIMovie) => new UIMovie { Subtype = "Snap" },
            nameof(UIGameList) => new UIGameList { Title = "Game List", VisibleItemCount = 9, TopCount = 4, BottomCount = 4 },
            nameof(UIShape) => new UIShape { Subtype = "Rectangle", FillColor = KHColor.FromArgb(120, 40, 80, 120), Opacity = 1.0f },
            nameof(UIParticleSystem) => new UIParticleSystem { ParticleSubtype = "Random2D", ParticleCount = 32, Lifetime = 2.0f, EmissionRate = 16.0f },
            nameof(UIButton) => new UIButton { Text = "Button" },
            nameof(UIPanel) => new UIPanel(),
            nameof(UIWindow) => new UIWindow(),
            nameof(UIGrid) => new UIGrid { Subtype = "Rectangle", HorizontalCount = 3, VerticalCount = 3 },
            _ => new UIImage { Subtype = "Static" }
        };

        obj.Name = $"{ToSkinTypeName(obj)}{ordinal}";
        obj.Rect = new KHRect(50.0f, 50.0f, 200.0f, 110.0f);
        obj.Visible = true;
        obj.Selected = true;
        obj.SceneParams.Opacity = 1.0f;
        SyncSceneFromRect(obj);
        return obj;
    }

    private static UIObject CloneObject(UIObject source)
    {
        UIObject clone = CreateDefaultObject(source.GetType().Name, 1);
        clone.CopySharedPropertiesFrom(source);
        switch (source, clone)
        {
            case (UIImage sourceImage, UIImage cloneImage):
                cloneImage.Subtype = sourceImage.Subtype;
                cloneImage.Asset = sourceImage.Asset.Clone();
                cloneImage.Opacity = sourceImage.Opacity;
                cloneImage.ScrollSpeedX = sourceImage.ScrollSpeedX;
                cloneImage.ScrollSpeedY = sourceImage.ScrollSpeedY;
                cloneImage.ScrollSpeedZ = sourceImage.ScrollSpeedZ;
                break;
            case (UIText sourceText, UIText cloneText):
                cloneText.Subtype = sourceText.Subtype;
                cloneText.Text = sourceText.Text;
                cloneText.Template = sourceText.Template;
                cloneText.FontName = sourceText.FontName;
                cloneText.FontSize = sourceText.FontSize;
                cloneText.FontStyle = sourceText.FontStyle;
                cloneText.Italic = sourceText.Italic;
                cloneText.Underline = sourceText.Underline;
                cloneText.Alignment = sourceText.Alignment;
                cloneText.ForeColor = sourceText.ForeColor;
                cloneText.BackColor = sourceText.BackColor;
                cloneText.HasShadow = sourceText.HasShadow;
                cloneText.ShadowDirection = sourceText.ShadowDirection;
                cloneText.ShadowDepth = sourceText.ShadowDepth;
                cloneText.BindingKind = sourceText.BindingKind;
                cloneText.UseImageIfAvailable = sourceText.UseImageIfAvailable;
                break;
            case (UIMultiline sourceMultiline, UIMultiline cloneMultiline):
                cloneMultiline.Text = sourceMultiline.Text;
                cloneMultiline.Citation = sourceMultiline.Citation;
                cloneMultiline.FontName = sourceMultiline.FontName;
                cloneMultiline.FontSize = sourceMultiline.FontSize;
                cloneMultiline.ForeColor = sourceMultiline.ForeColor;
                cloneMultiline.VerticalSpacing = sourceMultiline.VerticalSpacing;
                cloneMultiline.TimeIntervalMilliseconds = sourceMultiline.TimeIntervalMilliseconds;
                cloneMultiline.HasShadow = sourceMultiline.HasShadow;
                cloneMultiline.ShadowDirection = sourceMultiline.ShadowDirection;
                cloneMultiline.Alignment = sourceMultiline.Alignment;
                cloneMultiline.UseVerseLibrary = sourceMultiline.UseVerseLibrary;
                cloneMultiline.ShadowDepth = sourceMultiline.ShadowDepth;
                break;
            case (UIMovie sourceMovie, UIMovie cloneMovie):
                cloneMovie.Subtype = sourceMovie.Subtype;
                cloneMovie.Asset = sourceMovie.Asset.Clone();
                cloneMovie.Opacity = sourceMovie.Opacity;
                cloneMovie.Loop = sourceMovie.Loop;
                cloneMovie.IsBackgroundMovie = sourceMovie.IsBackgroundMovie;
                cloneMovie.FallbackImagePath = sourceMovie.FallbackImagePath;
                break;
            case (UIGameList sourceList, UIGameList cloneList):
                CopyGameList(sourceList, cloneList);
                break;
            case (UIGrid sourceGrid, UIGrid cloneGrid):
                CopyShape(sourceGrid, cloneGrid);
                cloneGrid.HorizontalCount = sourceGrid.HorizontalCount;
                cloneGrid.VerticalCount = sourceGrid.VerticalCount;
                cloneGrid.Spacing = sourceGrid.Spacing;
                cloneGrid.BoundaryX = sourceGrid.BoundaryX;
                cloneGrid.BoundaryY = sourceGrid.BoundaryY;
                cloneGrid.BoundaryZ = sourceGrid.BoundaryZ;
                cloneGrid.CursorX = sourceGrid.CursorX;
                cloneGrid.CursorY = sourceGrid.CursorY;
                cloneGrid.ShowTextWhenImageMissing = sourceGrid.ShowTextWhenImageMissing;
                cloneGrid.FallbackFontName = sourceGrid.FallbackFontName;
                cloneGrid.FallbackFontSize = sourceGrid.FallbackFontSize;
                cloneGrid.FallbackTextColor = sourceGrid.FallbackTextColor;
                cloneGrid.Frame = sourceGrid.Frame is null ? null : (UIShape)CloneObject(sourceGrid.Frame);
                break;
            case (UIShape sourceShape, UIShape cloneShape):
                CopyShape(sourceShape, cloneShape);
                break;
            case (UIParticleSystem sourceParticle, UIParticleSystem cloneParticle):
                CopyParticleSystem(sourceParticle, cloneParticle);
                break;
            case (UIButton sourceButton, UIButton cloneButton):
                cloneButton.Text = sourceButton.Text;
                cloneButton.FontName = sourceButton.FontName;
                cloneButton.FontSize = sourceButton.FontSize;
                cloneButton.ForeColor = sourceButton.ForeColor;
                cloneButton.BackgroundColor = sourceButton.BackgroundColor;
                cloneButton.PressedBackgroundColor = sourceButton.PressedBackgroundColor;
                break;
            case (UIPanel sourcePanel, UIPanel clonePanel):
                clonePanel.BackgroundColor = sourcePanel.BackgroundColor;
                clonePanel.BorderColor = sourcePanel.BorderColor;
                clonePanel.Children.AddRange(sourcePanel.Children.Select(CloneObject));
                break;
            case (UIWindow sourceWindow, UIWindow cloneWindow):
                cloneWindow.Title = sourceWindow.Title;
                cloneWindow.TitleBarColor = sourceWindow.TitleBarColor;
                cloneWindow.TitleColor = sourceWindow.TitleColor;
                cloneWindow.BackgroundColor = sourceWindow.BackgroundColor;
                cloneWindow.Moving = sourceWindow.Moving;
                cloneWindow.Children.AddRange(sourceWindow.Children.Select(CloneObject));
                break;
        }

        return clone;
    }

    private static void CopyShape(UIShape source, UIShape clone)
    {
        clone.Subtype = source.Subtype;
        clone.IsWireframe = source.IsWireframe;
        clone.TextureAsset = source.TextureAsset.Clone();
        clone.ModelAsset = source.ModelAsset.Clone();
        clone.FillColor = source.FillColor;
        clone.Opacity = source.Opacity;
        clone.StartAngle = source.StartAngle;
        clone.SweepAngle = source.SweepAngle;
        clone.StrokeWidth = source.StrokeWidth;
        clone.CylinderCapSegments = source.CylinderCapSegments;
        clone.CylinderCapSegmentAngle = source.CylinderCapSegmentAngle;
        clone.CylinderRotationStep = source.CylinderRotationStep;
        clone.CylinderCapSegmentColor = source.CylinderCapSegmentColor;
        clone.CylinderCapAlternateSegmentColor = source.CylinderCapAlternateSegmentColor;
    }

    private static void CopyParticleSystem(UIParticleSystem source, UIParticleSystem clone)
    {
        clone.ParticleType = source.ParticleType;
        clone.ParticleSubtype = source.ParticleSubtype;
        clone.ShapeTypes = source.ShapeTypes.Clone();
        clone.TextureContentKind = source.TextureContentKind;
        clone.TextureSubtype = source.TextureSubtype;
        clone.ParticleTextureStyle = source.ParticleTextureStyle;
        clone.TextureAsset = source.TextureAsset.Clone();
        clone.Lifetime = source.Lifetime;
        clone.SizeVariance = source.SizeVariance;
        clone.TranslationSpeed = source.TranslationSpeed;
        clone.TranslationSpeedZ = source.TranslationSpeedZ;
        clone.SpeedVariance = source.SpeedVariance;
        clone.SpeedVarianceZ = source.SpeedVarianceZ;
        clone.RotSpeedVariance = source.RotSpeedVariance;
        clone.RotSpeedVarianceZ = source.RotSpeedVarianceZ;
        clone.AllowFlatRandomRotation = source.AllowFlatRandomRotation;
        clone.PositionVariance = source.PositionVariance;
        clone.PositionVarianceZ = source.PositionVarianceZ;
        clone.Gravity = source.Gravity;
        clone.GravityZ = source.GravityZ;
        clone.ColorVariance = source.ColorVariance;
        clone.EmitSingleParticle = source.EmitSingleParticle;
        clone.ParticleCount = source.ParticleCount;
        clone.EmissionRate = source.EmissionRate;
        clone.EmissionInterval = source.EmissionInterval;
        clone.EmissionDelay = source.EmissionDelay;
        foreach (ParticleBouncePlane bouncePlane in source.BouncePlanes)
        {
            clone.BouncePlanes.Add(new ParticleBouncePlane
            {
                Friction = bouncePlane.Friction,
                Resilience = bouncePlane.Resilience,
                Cutoff = bouncePlane.Cutoff,
                Point = bouncePlane.Point,
                PointZ = bouncePlane.PointZ,
                Normal = bouncePlane.Normal,
                NormalZ = bouncePlane.NormalZ
            });
        }
    }

    private static void CopyGameList(UIGameList source, UIGameList clone)
    {
        clone.Title = source.Title;
        clone.ListKind = source.ListKind;
        clone.Items.AddRange(source.Items);
        clone.SelectedIndex = source.SelectedIndex;
        clone.VisibleItemCount = source.VisibleItemCount;
        clone.VerticalOrientation = source.VerticalOrientation;
        clone.Animated = source.Animated;
        clone.UseImageIfAvailable = source.UseImageIfAvailable;
        clone.WrapAround = source.WrapAround;
        clone.ShowTextWhenImageMissing = source.ShowTextWhenImageMissing;
        clone.FollowCylinderCurvature = source.FollowCylinderCurvature;
        clone.CylinderSurfaceInset = source.CylinderSurfaceInset;
        clone.CylinderDepthDiameter = source.CylinderDepthDiameter;
        clone.TopCount = source.TopCount;
        clone.BottomCount = source.BottomCount;
        clone.TopSpacing = source.TopSpacing;
        clone.CenterSpacing = source.CenterSpacing;
        clone.BottomSpacing = source.BottomSpacing;
        clone.TopAngleSpacing = source.TopAngleSpacing;
        clone.CenterAngleSpacing = source.CenterAngleSpacing;
        clone.BottomAngleSpacing = source.BottomAngleSpacing;
        clone.FontName = source.FontName;
        clone.FontSize = source.FontSize;
        clone.Alignment = source.Alignment;
        clone.ForeColor = source.ForeColor;
        clone.TopFontName = source.TopFontName;
        clone.TopFontSize = source.TopFontSize;
        clone.TopBold = source.TopBold;
        clone.TopItalic = source.TopItalic;
        clone.TopDrawBackground = source.TopDrawBackground;
        clone.TopColor = source.TopColor;
        clone.TopBackgroundColor = source.TopBackgroundColor;
        clone.TopHasShadow = source.TopHasShadow;
        clone.TopShadowDepth = source.TopShadowDepth;
        clone.TopShadowDirection = source.TopShadowDirection;
        clone.CenterFontName = source.CenterFontName;
        clone.CenterFontSize = source.CenterFontSize;
        clone.CenterBold = source.CenterBold;
        clone.CenterItalic = source.CenterItalic;
        clone.CenterDrawBackground = source.CenterDrawBackground;
        clone.HighlightColor = source.HighlightColor;
        clone.CenterBackgroundColor = source.CenterBackgroundColor;
        clone.CenterHasShadow = source.CenterHasShadow;
        clone.CenterShadowDepth = source.CenterShadowDepth;
        clone.CenterShadowDirection = source.CenterShadowDirection;
        clone.BottomFontName = source.BottomFontName;
        clone.BottomFontSize = source.BottomFontSize;
        clone.BottomBold = source.BottomBold;
        clone.BottomItalic = source.BottomItalic;
        clone.BottomDrawBackground = source.BottomDrawBackground;
        clone.BottomColor = source.BottomColor;
        clone.BottomBackgroundColor = source.BottomBackgroundColor;
        clone.BottomHasShadow = source.BottomHasShadow;
        clone.BottomShadowDepth = source.BottomShadowDepth;
        clone.BottomShadowDirection = source.BottomShadowDirection;
        clone.AccentColor = source.AccentColor;
        clone.PanelColor = source.PanelColor;
        clone.CenterSizeMultiplier = source.CenterSizeMultiplier;
        clone.TriggeredAnimationDurationOverride = source.TriggeredAnimationDurationOverride;
        clone.AllowGenericItemNavigation = source.AllowGenericItemNavigation;
        clone.ItemImagePaths.AddRange(source.ItemImagePaths);
    }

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

    private static string ToSkinTypeName(UIObject obj)
        => obj switch
        {
            UIImage => "Image",
            UIText => "Text",
            UIMultiline => "Multiline",
            UIMovie => "Movie",
            UIGameList => "GameList",
            UIGrid => "Grid",
            UIShape => "Shape",
            UIParticleSystem => "ParticleSystem",
            UIButton => "Button",
            UIPanel => "Panel",
            UIWindow => "Window",
            _ => "Object"
        };

    private static string BuildDuplicateName(string name)
    {
        string baseName = string.IsNullOrWhiteSpace(name) ? "Object" : name.Trim();
        return baseName.EndsWith("_copy", StringComparison.OrdinalIgnoreCase) ? baseName + "2" : baseName + "_copy";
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
