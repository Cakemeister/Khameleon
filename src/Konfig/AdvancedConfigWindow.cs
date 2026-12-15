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
using Khameleon.LibCore.Configuration;
using Khameleon.LibCore.IO;

namespace Konfig;

internal sealed class AdvancedConfigWindow : Window
{
    private readonly KonfigState _state;
    private readonly Action? _saved;
    private readonly List<Action> _applyActions = [];
    private readonly TextBlock _status = new();
    private bool _dirty;
    private bool _allowClose;
    private bool _closePromptOpen;

    public AdvancedConfigWindow(KonfigState state, Action? saved = null)
    {
        _state = state;
        _saved = saved;
        Title = "Advanced Configuration";
        Width = 860;
        Height = 720;
        MinWidth = 720;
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
            Text = "Advanced Configuration",
            FontSize = 22,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64)),
            VerticalAlignment = VerticalAlignment.Center
        });
        header.Children.Add(Button("Save", Save));
        header.Children.Add(Button("Close", RequestClose));
        DockPanel.SetDock(header, Dock.Top);
        shell.Children.Add(header);

        _status.Foreground = Brushes.DimGray;
        _status.Margin = new Thickness(0, 8, 0, 0);
        DockPanel.SetDock(_status, Dock.Bottom);
        shell.Children.Add(_status);

        StackPanel fields = new()
        {
            Spacing = 12
        };
        AddSection(fields, "Frontend Defaults");
        AddTextWithPicker(fields, "Default Emulator", _state.Config.DefaultEmulator, "emulators", value => _state.Config.DefaultEmulator = NormalizeFileName(value, ".emu"));
        AddTextWithPicker(fields, "Default Game Category", _state.Config.DefaultGameCategory, "categories", value => _state.Config.DefaultGameCategory = NormalizeFileName(value, ".kat"));
        // Saved to config/local.kfg for this machine only; {emulators} in .emu files stands for it.
        AddText(fields, "Emulators Folder", _state.Config.EmulatorsFolder, value => _state.Config.EmulatorsFolder = value.Trim(), ConfiguredPathTarget.Folder, @"e.g. C:\emulators or ~/emulators");
        AddText(fields, "Current Category File", _state.Config.CategoryFile, value => _state.Config.CategoryFile = value);
        AddText(fields, "Current ROM Name", _state.Config.RomName, value => _state.Config.RomName = value);
        AddText(fields, "App Name", _state.Config.AppName, value => _state.Config.AppName = value);
        AddTextWithPicker(fields, "Preview App", _state.Config.PreviewApp, "previewapps", value => _state.Config.PreviewApp = value);

        AddSection(fields, "Media Extensions");
        AddText(fields, "Image Extensions", string.Join(";", _state.Config.ImageExtensions), value => ReplaceList(_state.Config.ImageExtensions, value));
        AddText(fields, "Movie Extensions", string.Join(";", _state.Config.MovieExtensions), value => ReplaceList(_state.Config.MovieExtensions, value));
        AddText(fields, "Model Extensions", string.Join(";", _state.Config.ModelExtensions), value => ReplaceList(_state.Config.ModelExtensions, value));
        AddText(fields, "Model Extension Order", _state.Config.ModelExtensionOrder, value => _state.Config.ModelExtensionOrder = value);

        AddSection(fields, "Default Artwork Paths");
        AddText(fields, "Snaps", _state.Config.DefaultSnapsPath, value => _state.Config.DefaultSnapsPath = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Movies", _state.Config.DefaultMoviesPath, value => _state.Config.DefaultMoviesPath = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Titles", _state.Config.DefaultTitlesPath, value => _state.Config.DefaultTitlesPath = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Marquees", _state.Config.DefaultMarqueesPath, value => _state.Config.DefaultMarqueesPath = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Cabinets", _state.Config.DefaultCabinetsPath, value => _state.Config.DefaultCabinetsPath = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Flyers", _state.Config.DefaultFlyersPath, value => _state.Config.DefaultFlyersPath = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Control Panels", _state.Config.DefaultCpanelsPath, value => _state.Config.DefaultCpanelsPath = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Bezels", _state.Config.DefaultBezelsPath, value => _state.Config.DefaultBezelsPath = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Box Art", _state.Config.DefaultBoxartsPath, value => _state.Config.DefaultBoxartsPath = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Covers", _state.Config.DefaultCoversPath, value => _state.Config.DefaultCoversPath = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Controls", _state.Config.DefaultControlsPath, value => _state.Config.DefaultControlsPath = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Models", _state.Config.DefaultModelsPath, value => _state.Config.DefaultModelsPath = value, ConfiguredPathTarget.Folder);

        AddSection(fields, "Emulator Media Paths");
        AddText(fields, "Emulator Logos", _state.Config.EmulatorLogosPath, value => _state.Config.EmulatorLogosPath = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Emulator Demo Movies", _state.Config.EmulatorDemoMoviesPath, value => _state.Config.EmulatorDemoMoviesPath = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Emulator Image Other 1", _state.Config.EmulatorImageOther1Path, value => _state.Config.EmulatorImageOther1Path = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Emulator Image Other 2", _state.Config.EmulatorImageOther2Path, value => _state.Config.EmulatorImageOther2Path = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Emulator Image Other 3", _state.Config.EmulatorImageOther3Path, value => _state.Config.EmulatorImageOther3Path = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Emulator Image Other 4", _state.Config.EmulatorImageOther4Path, value => _state.Config.EmulatorImageOther4Path = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Emulator Movie Other 1", _state.Config.EmulatorMovieOther1Path, value => _state.Config.EmulatorMovieOther1Path = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Emulator Movie Other 2", _state.Config.EmulatorMovieOther2Path, value => _state.Config.EmulatorMovieOther2Path = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Emulator Movie Other 3", _state.Config.EmulatorMovieOther3Path, value => _state.Config.EmulatorMovieOther3Path = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Emulator Movie Other 4", _state.Config.EmulatorMovieOther4Path, value => _state.Config.EmulatorMovieOther4Path = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Emulator Movie Overlay", _state.Config.EmulatorMovieOverlayPath, value => _state.Config.EmulatorMovieOverlayPath = value, ConfiguredPathTarget.Folder);

        AddSection(fields, "Category Media Paths");
        AddText(fields, "Category Logos", _state.Config.CategoryLogosPath, value => _state.Config.CategoryLogosPath = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Category Demo Movies", _state.Config.CategoryDemoMoviesPath, value => _state.Config.CategoryDemoMoviesPath = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Category Image Other 1", _state.Config.CategoryImageOther1Path, value => _state.Config.CategoryImageOther1Path = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Category Image Other 2", _state.Config.CategoryImageOther2Path, value => _state.Config.CategoryImageOther2Path = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Category Image Other 3", _state.Config.CategoryImageOther3Path, value => _state.Config.CategoryImageOther3Path = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Category Image Other 4", _state.Config.CategoryImageOther4Path, value => _state.Config.CategoryImageOther4Path = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Category Movie Other 1", _state.Config.CategoryMovieOther1Path, value => _state.Config.CategoryMovieOther1Path = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Category Movie Other 2", _state.Config.CategoryMovieOther2Path, value => _state.Config.CategoryMovieOther2Path = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Category Movie Other 3", _state.Config.CategoryMovieOther3Path, value => _state.Config.CategoryMovieOther3Path = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Category Movie Other 4", _state.Config.CategoryMovieOther4Path, value => _state.Config.CategoryMovieOther4Path = value, ConfiguredPathTarget.Folder);
        AddText(fields, "Category Movie Overlay", _state.Config.CategoryMovieOverlayPath, value => _state.Config.CategoryMovieOverlayPath = value, ConfiguredPathTarget.Folder);

        AddSection(fields, "Video and Sound");
        // Run by Use OS Screen Saver; a bare file name is also looked for in the Windows system folder.
        AddText(fields, "Screen Saver File (Windows .scr)", _state.Config.ScreenSaverFileName, value => _state.Config.ScreenSaverFileName = value, hint: @"e.g. Mystify.scr or C:\screensavers\stars.scr");
        AddTextWithPicker(fields, "Intro Video", _state.Config.IntroVideoFilename, "movies", value => _state.Config.IntroVideoFilename = value, "e.g. movies/intro.mpg");
        AddTextWithPicker(fields, "Exit Video", _state.Config.ExitVideoFilename, "movies", value => _state.Config.ExitVideoFilename = value, "e.g. movies/exit.mpg");
        AddTextWithPicker(fields, "Launch Video", _state.Config.LaunchVideoFilename, "movies", value => _state.Config.LaunchVideoFilename = value, "e.g. movies/launch.mpg");
        // Searched for a skin's fonts after the fonts folder and before the fonts installed on the system.
        AddText(fields, "System Font Path", _state.Config.SystemFontPath, value => _state.Config.SystemFontPath = value, ConfiguredPathTarget.Folder, @"Extra font folder, e.g. D:\fonts");
        AddCheck(fields, "Use Screen Saver", _state.Config.UseScreenSaver, value => _state.Config.UseScreenSaver = value);
        AddCheck(fields, "Use OS Screen Saver", _state.Config.UseOsScreenSaver, value => _state.Config.UseOsScreenSaver = value);
        AddCheck(fields, "Use Intro Video", _state.Config.UseIntroVideo, value => _state.Config.UseIntroVideo = value);
        AddCheck(fields, "Use Exit Video", _state.Config.UseExitVideo, value => _state.Config.UseExitVideo = value);
        AddCheck(fields, "Use Launch Video", _state.Config.UseLaunchVideo, value => _state.Config.UseLaunchVideo = value);
        AddCheck(fields, "Use Snap For Movie", _state.Config.UseSnapForMovie, value => _state.Config.UseSnapForMovie = value);
        AddCheck(fields, "Use Movie For Snap", _state.Config.UseMovieForSnap, value => _state.Config.UseMovieForSnap = value);
        AddCheck(fields, "Suppress Gameplay Sound", _state.Config.SuppressGameplaySound, value => _state.Config.SuppressGameplaySound = value);
        AddCheck(fields, "Mute All Sound", _state.Config.MuteAllSound, value => _state.Config.MuteAllSound = value);
        AddCheck(fields, "Pause Video When Lose Focus", _state.Config.PauseVideoWhenLoseFocus, value => _state.Config.PauseVideoWhenLoseFocus = value);

        AddSection(fields, "Display and Timing");
        AddInt(fields, "Main Screen Z Res", _state.Config.MainScreenZRes, value => _state.Config.MainScreenZRes = value);
        AddInt(fields, "Startup X Res", _state.Config.StartupXRes, value => _state.Config.StartupXRes = value);
        AddInt(fields, "Startup Y Res", _state.Config.StartupYRes, value => _state.Config.StartupYRes = value);
        AddInt(fields, "Second Screen X Res", _state.Config.SecondScreenXRes, value => _state.Config.SecondScreenXRes = value);
        AddInt(fields, "Second Screen Y Res", _state.Config.SecondScreenYRes, value => _state.Config.SecondScreenYRes = value);
        AddInt(fields, "Input Repeat Delay (ms)", _state.Config.InputRepeatDelay, value => _state.Config.InputRepeatDelay = value);
        AddInt(fields, "Movie Delay (ms)", _state.Config.MovieDelay, value => _state.Config.MovieDelay = value);
        AddInt(fields, "Screen Saver Delay (seconds)", _state.Config.ScreenSaverDelay, value => _state.Config.ScreenSaverDelay = value);
        AddInt(fields, "Keep Graphic Distance", _state.Config.KeepGraphicDistance, value => _state.Config.KeepGraphicDistance = value);

        AddSection(fields, "Renderer and Debug");
        AddCheck(fields, "Use Antialiasing", _state.Config.UseAntialiasing, value => _state.Config.UseAntialiasing = value);
        AddCheck(fields, "Use Multiple CPU Cores", _state.Config.UseMultipleCores, value => _state.Config.UseMultipleCores = value);
        AddCheck(fields, "Model Wireframe Only", _state.Config.ModelWireframeOnly, value => _state.Config.ModelWireframeOnly = value);
        AddInt(fields, "Model Segment Diagnostic Edges (0-6)", _state.Config.ModelFirstSegmentDiagnostic, value => _state.Config.ModelFirstSegmentDiagnostic = value);
        AddCheck(fields, "Invert Y Coordinates", _state.Config.InvertYCoordinates, value => _state.Config.InvertYCoordinates = value);
        AddCheck(fields, "Use Texture Rectangles", _state.Config.UseTextureRectangles, value => _state.Config.UseTextureRectangles = value);
        AddCheck(fields, "Use NPOT Textures", _state.Config.UseNpotTextures, value => _state.Config.UseNpotTextures = value);
        AddCheck(fields, "External Mask Supported", _state.Config.ExternalMaskSupported, value => _state.Config.ExternalMaskSupported = value);
        AddCheck(fields, "Log Exceptions", _state.Config.LogExceptions, value => _state.Config.LogExceptions = value);
        AddInt(fields, "Debug Images", _state.Config.DebugImages, value => _state.Config.DebugImages = value);
        AddInt(fields, "Debug FFmpeg", _state.Config.DebugFFMpeg, value => _state.Config.DebugFFMpeg = value);
        AddInt(fields, "Debug Screen", _state.Config.DebugScreen, value => _state.Config.DebugScreen = value);
        AddInt(fields, "Debug Sound", _state.Config.DebugSound, value => _state.Config.DebugSound = value);
        AddInt(fields, "Debug Skin", _state.Config.DebugSkin, value => _state.Config.DebugSkin = value);
        AddInt(fields, "Debug XML", _state.Config.DebugXml, value => _state.Config.DebugXml = value);
        AddInt(fields, "Debug Fonts", _state.Config.DebugFonts, value => _state.Config.DebugFonts = value);
        AddInt(fields, "Debug Display", _state.Config.DebugDisplay, value => _state.Config.DebugDisplay = value);
        AddInt(fields, "Debug Memory", _state.Config.DebugMemory, value => _state.Config.DebugMemory = value);
        AddInt(fields, "Debug Files", _state.Config.DebugFiles, value => _state.Config.DebugFiles = value);
        AddInt(fields, "Debug Scene", _state.Config.DebugScene, value => _state.Config.DebugScene = value);
        AddInt(fields, "Debug Input", _state.Config.DebugInput, value => _state.Config.DebugInput = value);
        AddInt(fields, "Debug Animations", _state.Config.DebugAnimations, value => _state.Config.DebugAnimations = value);
        AddInt(fields, "Debug Shaders", _state.Config.DebugShaders, value => _state.Config.DebugShaders = value);
        AddInt(fields, "Debug Models", _state.Config.DebugModels, value => _state.Config.DebugModels = value);
        AddInt(fields, "Debug Particle System", _state.Config.DebugParticleSystem, value => _state.Config.DebugParticleSystem = value);
        AddInt(fields, "Debug Launch", _state.Config.DebugLaunch, value => _state.Config.DebugLaunch = value);
        AddInt(fields, "Debug Capture Frames", _state.Config.DebugCaptureFrames, value => _state.Config.DebugCaptureFrames = value);
        AddText(fields, "Debug Capture Path", _state.Config.DebugCapturePath, value => _state.Config.DebugCapturePath = value);
        AddInt(fields, "Current Rendering Primitive", _state.Config.CurrentRenderingPrimitive, value => _state.Config.CurrentRenderingPrimitive = value);
        AddCheck(fields, "Draw FPS", _state.Config.DrawFps != 0, value => _state.Config.DrawFps = value ? 1 : 0);
        AddCheck(fields, "Draw Grid", _state.Config.DrawGrid != 0, value => _state.Config.DrawGrid = value ? 1 : 0);

        shell.Children.Add(new ScrollViewer { Content = fields });
    }

    // With a path target, a note under the field says when the path cannot be used on this computer.
    // hint: shown in the box while it is empty.
    private void AddText(StackPanel parent, string label, string value, Action<string> apply, ConfiguredPathTarget? pathTarget = null, string? hint = null)
    {
        TextBox input = new()
        {
            Text = value,
            PlaceholderText = hint
        };
        input.TextChanged += (_, _) => MarkDirty();
        Control field = Field(label, input);
        if (pathTarget is { } target && field is StackPanel stack)
        {
            stack.Children.Add(PathHint.Attach(input, _state.AppRoot, target));
        }

        parent.Children.Add(field);
        _applyActions.Add(() => apply(input.Text?.Trim() ?? string.Empty));
    }

    private void AddTextWithPicker(StackPanel parent, string label, string value, string scope, Action<string> apply, string? hint = null)
    {
        TextBox input = new()
        {
            Text = value,
            PlaceholderText = hint
        };
        input.TextChanged += (_, _) => MarkDirty();
        parent.Children.Add(FieldWithButton(label, input, "Select...", () =>
        {
            List<string> files = _state.GetFiles(scope);
            if (files.Count == 0)
            {
                _status.Foreground = Brushes.Firebrick;
                _status.Text = $"No {scope} are available.";
                return;
            }

            OptionPickerWindow picker = new("Select " + label, files, input.Text ?? string.Empty, selected =>
            {
                input.Text = selected.Trim();
            });
            picker.Show(this);
        }));
        _applyActions.Add(() => apply(input.Text?.Trim() ?? string.Empty));
    }

    private void AddTextArea(StackPanel parent, string label, string value, Action<string> apply)
    {
        TextBox input = new()
        {
            Text = value,
            AcceptsReturn = true,
            MinHeight = 84,
            TextWrapping = TextWrapping.NoWrap
        };
        input.TextChanged += (_, _) => MarkDirty();
        parent.Children.Add(Field(label, input));
        _applyActions.Add(() => apply(input.Text ?? string.Empty));
    }

    private void AddInt(StackPanel parent, string label, int value, Action<int> apply)
    {
        TextBox input = new()
        {
            Text = value.ToString(System.Globalization.CultureInfo.InvariantCulture)
        };
        input.TextChanged += (_, _) => MarkDirty();
        parent.Children.Add(Field(label, input));
        _applyActions.Add(() =>
        {
            if (int.TryParse(input.Text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int parsed))
            {
                apply(parsed);
            }
        });
    }

    private void AddCheck(StackPanel parent, string label, bool value, Action<bool> apply)
    {
        CheckBox checkBox = new()
        {
            Content = label,
            IsChecked = value
        };
        checkBox.PropertyChanged += (_, args) =>
        {
            if (args.Property == CheckBox.IsCheckedProperty)
            {
                MarkDirty();
            }
        };
        parent.Children.Add(checkBox);
        _applyActions.Add(() => apply(checkBox.IsChecked == true));
    }

    private void Save()
    {
        foreach (Action apply in _applyActions)
        {
            apply();
        }

        _state.SaveConfig();
        _dirty = false;
        _status.Text = _state.Status;
        _saved?.Invoke();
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

    private void MarkDirty()
        => _dirty = true;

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
            "advanced configuration",
            SaveAndClose,
            CloseAfterPrompt);
        prompt.Closed += (_, _) => _closePromptOpen = false;
        prompt.Show(this);
    }

    private static void ReplaceList(List<string> target, string value)
    {
        target.Clear();
        target.AddRange(StringUtil.SplitList(value));
    }

    private static string NormalizeFileName(string value, string extension)
    {
        string fileName = Path.GetFileName((value ?? string.Empty).Trim());
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return string.Empty;
        }

        return fileName.EndsWith(extension, StringComparison.OrdinalIgnoreCase)
            ? fileName
            : fileName + extension;
    }

    private static void AddSection(StackPanel parent, string title)
    {
        parent.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 17,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64)),
            Margin = new Thickness(0, 12, 0, 0)
        });
    }

    private static Control Field(string label, TextBox input)
    {
        StackPanel stack = new()
        {
            Spacing = 3
        };
        stack.Children.Add(new TextBlock { Text = label, Foreground = Brushes.DimGray });
        stack.Children.Add(input);
        return stack;
    }

    private static Control FieldWithButton(string label, TextBox input, string buttonText, Action action)
    {
        StackPanel stack = new()
        {
            Spacing = 3
        };
        stack.Children.Add(new TextBlock { Text = label, Foreground = Brushes.DimGray });
        DockPanel row = new();
        Button button = Button(buttonText, action);
        DockPanel.SetDock(button, Dock.Right);
        row.Children.Add(button);
        input.Margin = new Thickness(0, 0, 8, 0);
        row.Children.Add(input);
        stack.Children.Add(row);
        return stack;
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
