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
using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Khameleon.LibCore.Primitives;
using Khameleon.LibCore.UI;
using Khameleon.LibCore.Images;

namespace Konfig;

internal sealed class AdvancedElementOptionsWindow : Window
{
    private readonly UIObject _object;
    private readonly Action _changed;
    private readonly StackPanel _body = new() { Spacing = 10 };

    public AdvancedElementOptionsWindow(UIObject obj, Action changed)
    {
        _object = obj;
        _changed = changed;
        Title = "Advanced UI Element Options";
        Width = 820;
        Height = 900;
        MinWidth = 680;
        MinHeight = 520;
        Background = Brushes.WhiteSmoke;
        BuildUi();
        Opened += (_, _) => Dispatcher.UIThread.Post(BuildAdvancedFields, DispatcherPriority.Background);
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
        header.Children.Add(Button("Close", Close));
        DockPanel.SetDock(header, Dock.Top);
        shell.Children.Add(header);

        ScrollViewer scroller = new()
        {
            Content = _body
        };
        shell.Children.Add(scroller);

        _body.Children.Add(new TextBlock
        {
            Text = "Loading options...",
            Foreground = Brushes.DimGray
        });
    }

    private void BuildAdvancedFields()
    {
        _body.Children.Clear();
        AddSharedSection();
        AddTypeSection();
    }

    private void AddSharedSection()
    {
        Section("Common");
        AddCheck("Is Select Object", _object.IsSelectObject, value => _object.IsSelectObject = value);
        AddInt("List Offset", _object.ListOffset, value => _object.ListOffset = value);
        AddCheck("Color Set", _object.ColorSet, value => _object.ColorSet = value);
        AddColor("Color", _object.Color, value => { _object.Color = value; _object.ColorSet = true; });
        AddCheck("Transparent Color Set", _object.TransparentColorSet, value => _object.TransparentColorSet = value);
        AddColor("Transparent Color", _object.TransparentColor, value => { _object.TransparentColor = value; _object.TransparentColorSet = true; });
        AddEnum("Blend Mode", _object.BlendMode, value => _object.BlendMode = value);
        AddEnum("Aspect Constraint", _object.AspectConstraint, value => _object.AspectConstraint = value);
        AddInt("Pixel Alpha Position", _object.PixelAlphaPosition, value => _object.PixelAlphaPosition = value);
        AddVector("Rotation", _object.SceneParams.AngleX, _object.SceneParams.AngleY, _object.SceneParams.AngleZ, (x, y, z) =>
        {
            _object.SceneParams.AngleX = x;
            _object.SceneParams.AngleY = y;
            _object.SceneParams.AngleZ = z;
        });
        AddCheck("Rotation Center Set", _object.RotationCenterSet, value => _object.RotationCenterSet = value);
        AddVector("Rotation Center", _object.RotationCenter.X, _object.RotationCenter.Y, _object.RotationCenterZ, (x, y, z) =>
        {
            _object.RotationCenter = new KHPoint(x, y);
            _object.RotationCenterZ = z;
            _object.RotationCenterSet = true;
        });
        AddVector("Rotation Speed", _object.RotationSpeed.X, _object.RotationSpeed.Y, _object.RotationSpeedZ, (x, y, z) =>
        {
            _object.RotationSpeed = new KHPoint(x, y);
            _object.RotationSpeedZ = z;
        });
        AddFloat("Scene Opacity", _object.SceneParams.Opacity, value => _object.SceneParams.Opacity = value);
    }

    private void AddTypeSection()
    {
        switch (_object)
        {
            case UIGameList gameList:
                AddGameListSection(gameList);
                break;
            case UIText text:
                AddTextSection(text);
                break;
            case UIMultiline multiline:
                AddMultilineSection(multiline);
                break;
            case UIImage image:
                AddImageSection(image);
                break;
            case UIMovie movie:
                AddMovieSection(movie);
                break;
            case UIGrid grid:
                AddGridSection(grid);
                break;
            case UIShape shape:
                AddShapeSection(shape);
                break;
            case UIParticleSystem particleSystem:
                AddParticleSection(particleSystem);
                break;
            case UIButton button:
                AddButtonSection(button);
                break;
            case UIPanel panel:
                AddPanelSection(panel);
                break;
            case UIWindow window:
                AddWindowSection(window);
                break;
        }
    }

    private void AddGameListSection(UIGameList list)
    {
        Section("Game List");
        AddText("Title", list.Title, value => list.Title = value);
        AddEnum("List Kind", list.ListKind, value => list.ListKind = value);
        AddInt("Visible Items", list.VisibleItemCount, value => list.VisibleItemCount = Math.Max(1, value));
        AddInt("Top Count", list.TopCount, value => list.TopCount = value);
        AddInt("Bottom Count", list.BottomCount, value => list.BottomCount = value);
        AddCheck("Vertical Orientation", list.VerticalOrientation, value => list.VerticalOrientation = value);
        AddCheck("Animated", list.Animated, value => list.Animated = value);
        AddCheck("Use Image If Available", list.UseImageIfAvailable, value => list.UseImageIfAvailable = value);
        AddCheck("Wrap Around", list.WrapAround, value => list.WrapAround = value);
        AddCheck("Show Text When Image Missing", list.ShowTextWhenImageMissing, value => list.ShowTextWhenImageMissing = value);
        AddCheck("Follow Cylinder Curvature", list.FollowCylinderCurvature, value => list.FollowCylinderCurvature = value);
        AddFloat("Cylinder Surface Inset", list.CylinderSurfaceInset, value => list.CylinderSurfaceInset = Math.Max(0.0f, value));
        AddFloat("Cylinder Depth Diameter", list.CylinderDepthDiameter, value => list.CylinderDepthDiameter = Math.Max(0.0f, value));
        AddCheck("Allow Generic Item Navigation", list.AllowGenericItemNavigation, value => list.AllowGenericItemNavigation = value);
        AddEnum("Alignment", list.Alignment, value => list.Alignment = value);
        AddColor("Fore Color", list.ForeColor, value => list.ForeColor = value);
        AddColor("Highlight Color", list.HighlightColor, value => list.HighlightColor = value);
        AddColor("Accent Color", list.AccentColor, value => list.AccentColor = value);
        AddColor("Panel Color", list.PanelColor, value => list.PanelColor = value);
        AddFloat("Center Size Multiplier", list.CenterSizeMultiplier, value => list.CenterSizeMultiplier = value);
        AddFloat("Animation Duration Ms", (float)list.TriggeredAnimationDurationOverride.TotalMilliseconds, value => list.TriggeredAnimationDurationOverride = TimeSpan.FromMilliseconds(Math.Max(0, value)));
        AddVector("Top Spacing", list.TopSpacing.X, list.TopSpacing.Y, list.TopSpacing.Z, (x, y, z) => list.TopSpacing = new Vector3(x, y, z));
        AddVector("Center Spacing", list.CenterSpacing.X, list.CenterSpacing.Y, list.CenterSpacing.Z, (x, y, z) => list.CenterSpacing = new Vector3(x, y, z));
        AddVector("Bottom Spacing", list.BottomSpacing.X, list.BottomSpacing.Y, list.BottomSpacing.Z, (x, y, z) => list.BottomSpacing = new Vector3(x, y, z));
        AddVector("Top Angle Spacing", list.TopAngleSpacing.X, list.TopAngleSpacing.Y, list.TopAngleSpacing.Z, (x, y, z) => list.TopAngleSpacing = new Vector3(x, y, z));
        AddVector("Center Angle Spacing", list.CenterAngleSpacing.X, list.CenterAngleSpacing.Y, list.CenterAngleSpacing.Z, (x, y, z) => list.CenterAngleSpacing = new Vector3(x, y, z));
        AddVector("Bottom Angle Spacing", list.BottomAngleSpacing.X, list.BottomAngleSpacing.Y, list.BottomAngleSpacing.Z, (x, y, z) => list.BottomAngleSpacing = new Vector3(x, y, z));
        AddGameListTextBand("Top", list.TopFontName, list.TopFontSize, list.TopBold, list.TopItalic, list.TopDrawBackground, list.TopColor, list.TopBackgroundColor, list.TopHasShadow, list.TopShadowDepth, list.TopShadowDirection,
            font => list.TopFontName = font, size => list.TopFontSize = size, bold => list.TopBold = bold, italic => list.TopItalic = italic, draw => list.TopDrawBackground = draw, color => list.TopColor = color, back => list.TopBackgroundColor = back, shadow => list.TopHasShadow = shadow, depth => list.TopShadowDepth = depth, direction => list.TopShadowDirection = direction);
        AddGameListTextBand("Center", list.CenterFontName, list.CenterFontSize, list.CenterBold, list.CenterItalic, list.CenterDrawBackground, list.HighlightColor, list.CenterBackgroundColor, list.CenterHasShadow, list.CenterShadowDepth, list.CenterShadowDirection,
            font => list.CenterFontName = font, size => list.CenterFontSize = size, bold => list.CenterBold = bold, italic => list.CenterItalic = italic, draw => list.CenterDrawBackground = draw, color => list.HighlightColor = color, back => list.CenterBackgroundColor = back, shadow => list.CenterHasShadow = shadow, depth => list.CenterShadowDepth = depth, direction => list.CenterShadowDirection = direction);
        AddGameListTextBand("Bottom", list.BottomFontName, list.BottomFontSize, list.BottomBold, list.BottomItalic, list.BottomDrawBackground, list.BottomColor, list.BottomBackgroundColor, list.BottomHasShadow, list.BottomShadowDepth, list.BottomShadowDirection,
            font => list.BottomFontName = font, size => list.BottomFontSize = size, bold => list.BottomBold = bold, italic => list.BottomItalic = italic, draw => list.BottomDrawBackground = draw, color => list.BottomColor = color, back => list.BottomBackgroundColor = back, shadow => list.BottomHasShadow = shadow, depth => list.BottomShadowDepth = depth, direction => list.BottomShadowDirection = direction);
    }

    private void AddGameListTextBand(
        string name,
        string fontName,
        float fontSize,
        bool bold,
        bool italic,
        bool drawBackground,
        KHColor color,
        KHColor backgroundColor,
        bool hasShadow,
        int shadowDepth,
        int shadowDirection,
        Action<string> setFont,
        Action<float> setFontSize,
        Action<bool> setBold,
        Action<bool> setItalic,
        Action<bool> setDrawBackground,
        Action<KHColor> setColor,
        Action<KHColor> setBackgroundColor,
        Action<bool> setHasShadow,
        Action<int> setShadowDepth,
        Action<int> setShadowDirection)
    {
        Section($"{name} Item Text");
        AddText($"{name} Font", fontName, setFont);
        AddFloat($"{name} Font Size", fontSize, setFontSize);
        AddCheck($"{name} Bold", bold, setBold);
        AddCheck($"{name} Italic", italic, setItalic);
        AddCheck($"{name} Draw Background", drawBackground, setDrawBackground);
        AddColor($"{name} Color", color, setColor);
        AddColor($"{name} Background", backgroundColor, setBackgroundColor);
        AddCheck($"{name} Has Shadow", hasShadow, setHasShadow);
        AddInt($"{name} Shadow Depth", shadowDepth, setShadowDepth);
        AddInt($"{name} Shadow Direction", shadowDirection, setShadowDirection);
    }

    private void AddTextSection(UIText text)
    {
        Section("Text");
        AddText("Subtype", text.Subtype, value => text.Subtype = value);
        AddEnum("Font Style", text.FontStyle, value => text.FontStyle = value);
        AddCheck("Italic", text.Italic, value => text.Italic = value);
        AddCheck("Underline", text.Underline, value => text.Underline = value);
        AddEnum("Alignment", text.Alignment, value => text.Alignment = value);
        AddEnum("Binding Kind", text.BindingKind, value => text.BindingKind = value);
        AddCheck("Use Image If Available", text.UseImageIfAvailable, value => text.UseImageIfAvailable = value);
        AddColor("Fore Color", text.ForeColor, value => text.ForeColor = value);
        AddOptionalColor("Back Color", text.BackColor, value => text.BackColor = value);
        AddCheck("Has Shadow", text.HasShadow, value => text.HasShadow = value);
        AddInt("Shadow Direction", text.ShadowDirection, value => text.ShadowDirection = value);
        AddInt("Shadow Depth", text.ShadowDepth, value => text.ShadowDepth = value);
        AddInt("Extrude Depth", text.ExtrudeDepth, value => text.ExtrudeDepth = Math.Max(0, value));
        AddInt("Extrude Direction", text.ExtrudeDirection, value => text.ExtrudeDirection = value);
    }

    private void AddMultilineSection(UIMultiline multiline)
    {
        Section("Multiline Text");
        AddText("Citation", multiline.Citation, value => multiline.Citation = value);
        AddColor("Fore Color", multiline.ForeColor, value => multiline.ForeColor = value);
        AddFloat("Vertical Spacing", multiline.VerticalSpacing, value => multiline.VerticalSpacing = value);
        AddInt("Time Interval Ms", multiline.TimeIntervalMilliseconds, value => multiline.TimeIntervalMilliseconds = Math.Max(0, value));
        AddCheck("Has Shadow", multiline.HasShadow, value => multiline.HasShadow = value);
        AddInt("Shadow Direction", multiline.ShadowDirection, value => multiline.ShadowDirection = value);
        AddInt("Shadow Depth", multiline.ShadowDepth, value => multiline.ShadowDepth = value);
        AddEnum("Alignment", multiline.Alignment, value => multiline.Alignment = value);
    }

    private void AddImageSection(UIImage image)
    {
        Section("Image");
        AddTextureAsset(image.Asset);
        AddFloat("Opacity", image.Opacity, value => image.Opacity = value);
        AddVector("Scroll Speed", image.ScrollSpeedX, image.ScrollSpeedY, image.ScrollSpeedZ, (x, y, z) =>
        {
            image.ScrollSpeedX = x;
            image.ScrollSpeedY = y;
            image.ScrollSpeedZ = z;
        });
    }

    private void AddMovieSection(UIMovie movie)
    {
        Section("Movie");
        AddTextureAsset(movie.Asset);
        AddFloat("Opacity", movie.Opacity, value => movie.Opacity = value);
        AddCheck("Loop", movie.Loop, value => movie.Loop = value);
        AddCheck("Background Movie", movie.IsBackgroundMovie, value => movie.IsBackgroundMovie = value);
    }

    private void AddShapeSection(UIShape shape)
    {
        Section("Shape");
        AddTextWithOptions("Subtype", shape.Subtype, UIShape.BuiltInSubtypes, value => shape.Subtype = value);
        AddCheck("Wireframe", shape.IsWireframe, value => shape.IsWireframe = value);
        AddColor("Fill Color", shape.FillColor, value => shape.FillColor = value);
        AddFloat("Opacity", shape.Opacity, value => shape.Opacity = value);
        AddFloat("Start Angle", shape.StartAngle, value => shape.StartAngle = value);
        AddFloat("Sweep Angle", shape.SweepAngle, value => shape.SweepAngle = value);
        AddFloat("Stroke Width", shape.StrokeWidth, value => shape.StrokeWidth = value);
        AddInt("Cylinder Cap Segments", shape.CylinderCapSegments, value => shape.CylinderCapSegments = Math.Max(0, value));
        AddFloat("Cylinder Cap Segment Angle", shape.CylinderCapSegmentAngle, value => shape.CylinderCapSegmentAngle = Math.Max(0.1f, value));
        AddFloat("Cylinder Rotation Step", shape.CylinderRotationStep, value => shape.CylinderRotationStep = value);
        AddColor("Cylinder Cap Segment Color", shape.CylinderCapSegmentColor, value => shape.CylinderCapSegmentColor = value);
        AddColor("Cylinder Cap Alternate Segment Color", shape.CylinderCapAlternateSegmentColor, value => shape.CylinderCapAlternateSegmentColor = value);
        AddTextureAsset(shape.TextureAsset);
        AddModelAsset(shape.ModelAsset);
    }

    private void AddGridSection(UIGrid grid)
    {
        AddShapeSection(grid);
        Section("Grid");
        AddInt("Horizontal Count", grid.HorizontalCount, value => grid.HorizontalCount = Math.Max(0, value));
        AddInt("Vertical Count", grid.VerticalCount, value => grid.VerticalCount = Math.Max(0, value));
        AddVector("Spacing", grid.Spacing.X, grid.Spacing.Y, grid.Spacing.Z, (x, y, z) => grid.Spacing = new Vector3(x, y, z));
        AddVector("Boundary", grid.BoundaryX, grid.BoundaryY, grid.BoundaryZ, (x, y, z) =>
        {
            grid.BoundaryX = x;
            grid.BoundaryY = y;
            grid.BoundaryZ = z;
        });
        AddCheck("Show Text When Image Missing", grid.ShowTextWhenImageMissing, value => grid.ShowTextWhenImageMissing = value);
        AddText("Fallback Font Name", grid.FallbackFontName, value => grid.FallbackFontName = value);
        AddFloat("Fallback Font Size", grid.FallbackFontSize, value => grid.FallbackFontSize = Math.Max(1f, value));
        AddColor("Fallback Text Color", grid.FallbackTextColor, value => grid.FallbackTextColor = value);
    }

    private void AddParticleSection(UIParticleSystem particle)
    {
        Section("Particle System");
        AddText("Particle Type", particle.ParticleType, value => particle.ParticleType = value);
        AddTextWithOptions("Particle Subtype", particle.ParticleSubtype, UIParticleSystem.BuiltInShapeTypes, value => particle.ParticleSubtype = value);
        AddTextArea("Shape Types", particle.ShapeTypes.ToMultilineText(), value => particle.ShapeTypes.SetFromText(value));
        AddEnum("Texture Content Kind", particle.TextureContentKind, value => particle.TextureContentKind = value);
        AddText("Texture Subtype", particle.TextureSubtype, value => particle.TextureSubtype = value);
        AddTextWithOptions("Particle Texture Style", particle.ParticleTextureStyle, UIParticleSystem.TextureStyles, value => particle.ParticleTextureStyle = value);
        AddTextureAsset(particle.TextureAsset);
        AddColor("Color Variance", particle.ColorVariance, value => particle.ColorVariance = value);
        AddFloat("Lifetime", particle.Lifetime, value => particle.Lifetime = value);
        AddFloat("Size Variance", particle.SizeVariance, value => particle.SizeVariance = value);
        AddInt("Particle Count", particle.ParticleCount, value => particle.ParticleCount = Math.Max(0, value));
        AddFloat("Emission Rate", particle.EmissionRate, value => particle.EmissionRate = value);
        AddFloat("Emission Interval", particle.EmissionInterval, value => particle.EmissionInterval = value);
        AddFloat("Emission Delay", particle.EmissionDelay, value => particle.EmissionDelay = value);
        AddCheck("Allow Flat Random Rotation", particle.AllowFlatRandomRotation, value => particle.AllowFlatRandomRotation = value);
        AddCheck("Emit Single Particle", particle.EmitSingleParticle, value => particle.EmitSingleParticle = value);
        AddVector("Speed", particle.TranslationSpeed.X, particle.TranslationSpeed.Y, particle.TranslationSpeedZ, (x, y, z) =>
        {
            particle.TranslationSpeed = new KHPoint(x, y);
            particle.TranslationSpeedZ = z;
        });
        AddVector("Speed Variance", particle.SpeedVariance.X, particle.SpeedVariance.Y, particle.SpeedVarianceZ, (x, y, z) =>
        {
            particle.SpeedVariance = new KHPoint(x, y);
            particle.SpeedVarianceZ = z;
        });
        AddVector("Rotation Speed Variance", particle.RotSpeedVariance.X, particle.RotSpeedVariance.Y, particle.RotSpeedVarianceZ, (x, y, z) =>
        {
            particle.RotSpeedVariance = new KHPoint(x, y);
            particle.RotSpeedVarianceZ = z;
        });
        AddVector("Position Variance", particle.PositionVariance.X, particle.PositionVariance.Y, particle.PositionVarianceZ, (x, y, z) =>
        {
            particle.PositionVariance = new KHPoint(x, y);
            particle.PositionVarianceZ = z;
        });
        AddVector("Gravity", particle.Gravity.X, particle.Gravity.Y, particle.GravityZ, (x, y, z) =>
        {
            particle.Gravity = new KHPoint(x, y);
            particle.GravityZ = z;
        });
        AddText("Bounce Planes", $"{particle.BouncePlanes.Count} plane(s)", _ => { });
    }

    private void AddButtonSection(UIButton button)
    {
        Section("Button");
        AddText("Text", button.Text, value => button.Text = value);
        AddText("Font", button.FontName, value => button.FontName = value);
        AddFloat("Font Size", button.FontSize, value => button.FontSize = value);
        AddColor("Fore Color", button.ForeColor, value => button.ForeColor = value);
        AddColor("Background Color", button.BackgroundColor, value => button.BackgroundColor = value);
        AddColor("Pressed Background", button.PressedBackgroundColor, value => button.PressedBackgroundColor = value);
    }

    private void AddPanelSection(UIPanel panel)
    {
        Section("Panel");
        AddColor("Background Color", panel.BackgroundColor, value => panel.BackgroundColor = value);
        AddColor("Border Color", panel.BorderColor, value => panel.BorderColor = value);
        AddText("Children", $"{panel.Children.Count} child object(s)", _ => { });
    }

    private void AddWindowSection(UIWindow window)
    {
        Section("Window");
        AddText("Title", window.Title, value => window.Title = value);
        AddColor("Title Bar Color", window.TitleBarColor, value => window.TitleBarColor = value);
        AddColor("Title Color", window.TitleColor, value => window.TitleColor = value);
        AddColor("Background Color", window.BackgroundColor, value => window.BackgroundColor = value);
        AddCheck("Moving", window.Moving, value => window.Moving = value);
        AddText("Children", $"{window.Children.Count} child object(s)", _ => { });
    }

    private void AddTextureAsset(TextureAsset asset)
    {
        AddEnum("Texture Type", asset.ContentKind, value => asset.ContentKind = value);
        AddEnum("Texture Source", asset.SourceKind, value => asset.SourceKind = value);
        AddText("Texture Source Token", asset.SourceToken, value => asset.SourceToken = value);
        AddText("Texture Fixed File", asset.FixedFileName, value => asset.FixedFileName = value);
    }

    private void AddModelAsset(ModelAsset asset)
    {
        AddText("Model Source Token", asset.SourceToken, value => asset.SourceToken = value);
        AddText("Model Fixed File", asset.FixedFileName, value => asset.FixedFileName = value);
        AddEnum("Model Format", asset.Format, value => asset.Format = value);
    }

    private void Section(string title)
    {
        _body.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 16,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64)),
            Margin = new Thickness(0, 8, 0, 0)
        });
    }

    private void AddText(string label, string value, Action<string> apply)
    {
        TextBox input = new()
        {
            Text = value
        };
        input.TextChanged += (_, _) => Apply(() => apply(input.Text?.Trim() ?? string.Empty));
        AddField(label, input);
    }

    private void AddTextWithOptions(string label, string value, IEnumerable<string> options, Action<string> apply)
    {
        ComboBox input = new()
        {
            IsEditable = true,
            ItemsSource = options.ToArray(),
            Text = value
        };
        input.PropertyChanged += (_, args) =>
        {
            if (args.Property == ComboBox.TextProperty)
            {
                Apply(() => apply(input.Text?.Trim() ?? string.Empty));
            }
        };
        input.SelectionChanged += (_, _) =>
        {
            if (input.SelectedItem is string selected)
            {
                Apply(() => apply(selected));
            }
        };
        AddField(label, input);
    }

    private void AddTextArea(string label, string value, Action<string> apply)
    {
        TextBox input = new()
        {
            Text = value,
            AcceptsReturn = true,
            MinHeight = 86,
            TextWrapping = TextWrapping.Wrap
        };
        input.TextChanged += (_, _) => Apply(() => apply(input.Text ?? string.Empty));
        AddField(label, input);
    }

    private void AddFloat(string label, float value, Action<float> apply)
    {
        TextBox input = new()
        {
            Text = Format(value)
        };
        input.TextChanged += (_, _) =>
        {
            if (float.TryParse(input.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
            {
                Apply(() => apply(parsed));
            }
        };
        AddField(label, input);
    }

    private void AddInt(string label, int value, Action<int> apply)
    {
        TextBox input = new()
        {
            Text = value.ToString(CultureInfo.InvariantCulture)
        };
        input.TextChanged += (_, _) =>
        {
            if (int.TryParse(input.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
            {
                Apply(() => apply(parsed));
            }
        };
        AddField(label, input);
    }

    private void AddCheck(string label, bool value, Action<bool> apply)
    {
        CheckBox check = new()
        {
            Content = label,
            IsChecked = value
        };
        check.PropertyChanged += (_, args) =>
        {
            if (args.Property == CheckBox.IsCheckedProperty)
            {
                Apply(() => apply(check.IsChecked == true));
            }
        };
        _body.Children.Add(check);
    }

    private void AddEnum<T>(string label, T value, Action<T> apply)
        where T : struct, Enum
    {
        ComboBox input = new()
        {
            ItemsSource = Enum.GetValues<T>(),
            SelectedItem = value
        };
        input.SelectionChanged += (_, _) =>
        {
            if (input.SelectedItem is T selected)
            {
                Apply(() => apply(selected));
            }
        };
        AddField(label, input);
    }

    private void AddVector(string label, float x, float y, float z, Action<float, float, float> apply)
    {
        Grid row = new()
        {
            ColumnDefinitions = new ColumnDefinitions("120,24,*,24,*,24,*"),
            ColumnSpacing = 6
        };
        row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
        TextBox xInput = VectorInput(x);
        TextBox yInput = VectorInput(y);
        TextBox zInput = VectorInput(z);
        AddVectorPart(row, "X", xInput, 1);
        AddVectorPart(row, "Y", yInput, 3);
        AddVectorPart(row, "Z", zInput, 5);
        void Update()
        {
            if (float.TryParse(xInput.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedX)
                && float.TryParse(yInput.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedY)
                && float.TryParse(zInput.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedZ))
            {
                Apply(() => apply(parsedX, parsedY, parsedZ));
            }
        }

        xInput.TextChanged += (_, _) => Update();
        yInput.TextChanged += (_, _) => Update();
        zInput.TextChanged += (_, _) => Update();
        _body.Children.Add(row);
    }

    private void AddColor(string label, KHColor color, Action<KHColor> apply)
    {
        Grid row = new()
        {
            ColumnDefinitions = new ColumnDefinitions("120,24,*,24,*,24,*,24,*"),
            ColumnSpacing = 6
        };
        row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
        TextBox aInput = ByteInput(color.A);
        TextBox rInput = ByteInput(color.R);
        TextBox gInput = ByteInput(color.G);
        TextBox bInput = ByteInput(color.B);
        AddVectorPart(row, "A", aInput, 1);
        AddVectorPart(row, "R", rInput, 3);
        AddVectorPart(row, "G", gInput, 5);
        AddVectorPart(row, "B", bInput, 7);
        void Update()
        {
            if (int.TryParse(aInput.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int a)
                && int.TryParse(rInput.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int r)
                && int.TryParse(gInput.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int g)
                && int.TryParse(bInput.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int b))
            {
                Apply(() => apply(KHColor.FromArgb(a, r, g, b)));
            }
        }

        aInput.TextChanged += (_, _) => Update();
        rInput.TextChanged += (_, _) => Update();
        gInput.TextChanged += (_, _) => Update();
        bInput.TextChanged += (_, _) => Update();
        _body.Children.Add(row);
    }

    private void AddOptionalColor(string label, KHColor? color, Action<KHColor?> apply)
    {
        AddCheck($"{label} Set", color.HasValue, value => apply(value ? color ?? KHColor.Transparent : null));
        AddColor(label, color ?? KHColor.Transparent, value => apply(value));
    }

    private void AddField(string label, Control input)
    {
        Grid row = new()
        {
            ColumnDefinitions = new ColumnDefinitions("160,*"),
            ColumnSpacing = 8
        };
        row.Children.Add(new TextBlock
        {
            Text = label,
            Foreground = Brushes.DimGray,
            VerticalAlignment = VerticalAlignment.Center
        });
        Grid.SetColumn(input, 1);
        row.Children.Add(input);
        _body.Children.Add(row);
    }

    private static void AddVectorPart(Grid row, string label, TextBox input, int labelColumn)
    {
        TextBlock labelBlock = new()
        {
            Text = label,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(labelBlock, labelColumn);
        row.Children.Add(labelBlock);
        Grid.SetColumn(input, labelColumn + 1);
        row.Children.Add(input);
    }

    private static TextBox VectorInput(float value)
        => new()
        {
            Text = Format(value),
            MinWidth = 72
        };

    private static TextBox ByteInput(byte value)
        => new()
        {
            Text = value.ToString(CultureInfo.InvariantCulture),
            MinWidth = 58
        };

    private static string Format(float value)
        => value.ToString("0.##", CultureInfo.InvariantCulture);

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
