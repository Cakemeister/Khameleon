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
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Khameleon.LibCore.Configuration;
using Khameleon.LibCore.Games;

namespace Konfig;

internal sealed partial class MainWindow : Window
{
    private readonly KonfigState _state = new();
    private readonly TextBox _configFile = new() { IsReadOnly = true };
    private readonly TextBox _skinFile = new();
    private readonly TextBox _dailySkinsSummary = new() { IsReadOnly = true, TextWrapping = TextWrapping.Wrap };
    private readonly List<string> _dailySkins = [];
    private readonly TextBox _defaultEmulator = new();
    private readonly TextBox _defaultGameCategory = new();
    private readonly TextBox _xRes = new();
    private readonly TextBox _yRes = new();
    private readonly TextBox _inputDelay = new();
    private readonly TextBox _movieDelay = new();
    private readonly TextBox _screenSaverDelay = new();
    private readonly TextBox _debugSkin = new();
    private readonly ComboBox _windowMode = new();
    private readonly ComboBox _vsyncMode = new();
    private readonly CheckBox _hideTaskBar = new() { Content = "Hide Taskbar" };
    private readonly CheckBox _hideMouse = new() { Content = "Hide Mouse" };
    private readonly CheckBox _useIntroVideo = new() { Content = "Use Intro Video" };
    private readonly CheckBox _useExitVideo = new() { Content = "Use Exit Video" };
    private readonly CheckBox _useLaunchVideo = new() { Content = "Use Launch Video" };
    private readonly CheckBox _useArcadeModes = new() { Content = "Use Arcade Modes" };
    private readonly CheckBox _unifiedGameList = new() { Content = "Unified Game List" };
    private readonly CheckBox _listWraparound = new() { Content = "List Wraparound" };
    private readonly CheckBox _useAntialiasing = new() { Content = "Use Antialiasing" };
    private readonly CheckBox _useMultipleCores = new() { Content = "Use Multiple CPU Cores" };
    private readonly CheckBox _suppressGameplaySound = new() { Content = "Suppress Gameplay Sound" };
    private readonly CheckBox _muteAllSound = new() { Content = "Mute All Sound" };
    private readonly CheckBox _modelWireframeOnly = new() { Content = "Model Wireframe Only" };
    private readonly TextBox _launchExtraMs = new();
    private readonly TextBox _miscImagesPath = new();
    private readonly TextBox _miscMoviesPath = new();
    private readonly TextBox _emulatorLogosPath = new();
    private readonly TextBox _categoryLogosPath = new();
    private readonly TextBox _defaultSnapsPath = new();
    private readonly TextBox _defaultMoviesPath = new();
    private readonly TextBox _defaultTitlesPath = new();
    private readonly TextBox _defaultMarqueesPath = new();
    private readonly TextBox _logLevel = new();
    private readonly TextBox _debugImages = new();
    private readonly TextBox _debugFFMpeg = new();
    private readonly TextBox _debugScreen = new();
    private readonly TextBox _debugSound = new();
    private readonly TextBox _debugFonts = new();
    private readonly TextBox _debugXml = new();
    private readonly TextBox _debugDisplay = new();
    private readonly TextBox _debugFiles = new();
    private readonly TextBox _debugMemory = new();
    private readonly TextBox _debugScene = new();
    private readonly TextBox _debugInput = new();
    private readonly TextBox _debugAnimations = new();
    private readonly TextBox _debugShaders = new();
    private readonly TextBox _debugModels = new();
    private readonly TextBox _debugParticleSystem = new();
    private readonly TextBox _debugLaunch = new();
    private readonly CheckBox _drawGrid = new() { Content = "Draw Grid" };
    private readonly CheckBox _drawFps = new() { Content = "Draw FPS" };
    private readonly TextBlock _status = new();
    private ListBox? _skinList;
    private ListBox? _emulatorList;
    private ListBox? _categoryList;
    private bool _dirty;
    private bool _allowClose;
    private bool _closePromptOpen;
    private bool _loadingConfigFields;

    public MainWindow()
    {
        AvaloniaXamlLoader.Load(this);
        BuildUi();
        TrackConfigFieldChanges();
        LoadConfigFields();
    }

    private void BuildUi()
    {
        Background = Brushes.WhiteSmoke;
        Padding = new Thickness(12);

        DockPanel shell = new();
        Content = shell;

        Border topBar = new()
        {
            Background = new SolidColorBrush(Color.FromRgb(16, 42, 67)),
            Padding = new Thickness(14, 10),
            Child = new TextBlock
            {
                Text = "Khameleon Konfig",
                Foreground = Brushes.White,
                FontSize = 24,
                FontWeight = FontWeight.SemiBold
            }
        };
        DockPanel.SetDock(topBar, Dock.Top);
        shell.Children.Add(topBar);

        _status.Margin = new Thickness(6, 8, 6, 0);
        _status.Foreground = new SolidColorBrush(Color.FromRgb(74, 85, 104));
        _status.Text = _state.Status;
        DockPanel.SetDock(_status, Dock.Bottom);
        shell.Children.Add(_status);

        Grid grid = new()
        {
            ColumnDefinitions = new ColumnDefinitions("1.65*,*,*,*"),
            Margin = new Thickness(0, 12, 0, 0)
        };
        shell.Children.Add(grid);

        Border configPanel = CreatePanel("Configuration", BuildConfigurationPanel());
        grid.Children.Add(configPanel);

        _skinList = CreateList(_state.Skins, OpenSelectedSkin, RemoveSkin);
        Border skinPanel = CreatePanel("Skins", BuildLibraryPanel(_skinList, NewSkin));
        Grid.SetColumn(skinPanel, 1);
        grid.Children.Add(skinPanel);

        _categoryList = CreateList(_state.Categories, OpenSelectedCategory, RemoveCategory);
        Border categoryPanel = CreatePanel("Game Categories", BuildLibraryPanel(_categoryList, NewCategory));
        Grid.SetColumn(categoryPanel, 2);
        grid.Children.Add(categoryPanel);

        _emulatorList = CreateList(_state.Emulators, OpenSelectedEmulator, RemoveEmulator);
        Border emulatorPanel = CreatePanel("Emulators", BuildLibraryPanel(_emulatorList, NewEmulator));
        Grid.SetColumn(emulatorPanel, 3);
        grid.Children.Add(emulatorPanel);
    }

    private Control BuildConfigurationPanel()
    {
        StackPanel body = new()
        {
            Spacing = 10
        };
        body.Children.Add(FieldWithButtons("Config File", _configFile,
        [
            ("Select...", SelectConfigFile),
            ("Save Copy As...", SaveConfigCopyAs)
        ]));

        _windowMode.ItemsSource = Enum.GetValues<WindowMode>();
        _vsyncMode.ItemsSource = Enum.GetValues<VsyncMode>();
        body.Children.Add(Field("Window Mode", _windowMode));
        body.Children.Add(FieldWithButtons("Skin File", _skinFile,
        [
            ("New...", NewSkin),
            ("Edit...", () => OpenSelectedSkin(NormalizeSkinName(_skinFile.Text))),
            ("Select...", SelectSkinFile)
        ]));
        body.Children.Add(FieldWithButtons("Daily Skin Rotation", _dailySkinsSummary,
        [
            ("Edit...", EditDailySkins),
            ("Clear", () => SetDailySkins([]))
        ]));
        body.Children.Add(FieldWithButtons("Default Emulator", _defaultEmulator,
        [
            ("Select...", () => PickInto("Choose Default Emulator", "emulators", _defaultEmulator))
        ]));
        body.Children.Add(FieldWithButtons("Default Game Category", _defaultGameCategory,
        [
            ("Select...", () => PickInto("Choose Default Game Category", "categories", _defaultGameCategory))
        ]));
        body.Children.Add(TwoColumn(Field("X Res", _xRes), Field("Y Res", _yRes)));
        body.Children.Add(Field("Input Delay (ms)", _inputDelay));
        body.Children.Add(Field("Movie Delay (ms)", _movieDelay));
        body.Children.Add(Field("Screen Saver Delay (seconds)", _screenSaverDelay));
        body.Children.Add(Field("VSync Mode", _vsyncMode));
        body.Children.Add(BuildToggleGrid(
        [
            _hideTaskBar,
            _hideMouse,
            _useIntroVideo,
            _useExitVideo,
            _useLaunchVideo,
            _useArcadeModes,
            _unifiedGameList,
            _listWraparound,
            _useAntialiasing,
            _useMultipleCores,
            _suppressGameplaySound,
            _muteAllSound
        ]));
        body.Children.Add(Field("Launch Extra Delay (ms)", _launchExtraMs));
        body.Children.Add(Expander("Image Paths", BuildImagePathPanel()));
        body.Children.Add(Expander("Debugging", BuildDebugPanel()));

        WrapPanel buttons = new()
        {
            ItemSpacing = 8,
            LineSpacing = 8
        };
        buttons.Children.Add(Button("Import...", async (_, _) => await ImportConfigAsync()));
        buttons.Children.Add(Button("Edit Source", (_, _) => EditConfigSource()));
        buttons.Children.Add(Button("Validate", (_, _) => ValidateConfig()));
        buttons.Children.Add(Button("Reload", (_, _) => ReloadConfig()));
        buttons.Children.Add(Button("Save", (_, _) => SaveConfig()));
        buttons.Children.Add(Button("Defaults...", (_, _) => ShowAndRefreshOnClose(new ConfigLibraryWindow(_state, () =>
        {
            _state.RefreshLibraries();
            LoadConfigFields();
            UpdateStatus();
        }))));
        buttons.Children.Add(Button("File Libraries...", (_, _) => new FileLibraryWindow(_state).Show(this)));
        buttons.Children.Add(Button("Advanced...", (_, _) => new AdvancedConfigWindow(_state, () =>
        {
            LoadConfigFields();
            UpdateStatus();
        }).Show(this)));
        body.Children.Add(buttons);
        return new ScrollViewer
        {
            Content = body,
            VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
    }

    private Control BuildImagePathPanel()
    {
        StackPanel fields = new()
        {
            Spacing = 8
        };
        fields.Children.Add(TwoColumn(DirectoryField("Misc Images", _miscImagesPath), DirectoryField("Misc Movies", _miscMoviesPath)));
        fields.Children.Add(TwoColumn(DirectoryField("Emulator Logos", _emulatorLogosPath), DirectoryField("Category Logos", _categoryLogosPath)));
        fields.Children.Add(TwoColumn(DirectoryField("Default Snaps", _defaultSnapsPath), DirectoryField("Default Movies", _defaultMoviesPath)));
        fields.Children.Add(TwoColumn(DirectoryField("Default Titles", _defaultTitlesPath), DirectoryField("Default Marquees", _defaultMarqueesPath)));
        return fields;
    }

    private Control BuildDebugPanel()
    {
        StackPanel fields = new()
        {
            Spacing = 8
        };
        fields.Children.Add(TwoColumn(Field("Log", _logLevel), Field("DebugImages", _debugImages)));
        fields.Children.Add(TwoColumn(Field("DebugFFMpeg", _debugFFMpeg), Field("DebugScreen", _debugScreen)));
        fields.Children.Add(TwoColumn(Field("DebugSound", _debugSound), Field("DebugFonts", _debugFonts)));
        fields.Children.Add(TwoColumn(Field("DebugXML", _debugXml), Field("DebugDisplay", _debugDisplay)));
        fields.Children.Add(TwoColumn(Field("DebugFiles", _debugFiles), Field("DebugMemory", _debugMemory)));
        fields.Children.Add(TwoColumn(Field("DebugScene", _debugScene), Field("DebugInput", _debugInput)));
        fields.Children.Add(TwoColumn(Field("DebugAnimations", _debugAnimations), Field("DebugShaders", _debugShaders)));
        fields.Children.Add(TwoColumn(Field("DebugModels", _debugModels), Field("DebugParticleSystem", _debugParticleSystem)));
        fields.Children.Add(TwoColumn(Field("DebugLaunch", _debugLaunch), _drawGrid));
        fields.Children.Add(TwoColumn(_drawFps, _modelWireframeOnly));
        fields.Children.Add(Field("DebugSkin", _debugSkin));
        return fields;
    }

    private static Control BuildLibraryPanel(ListBox list, Action newAction)
    {
        DockPanel panel = new();
        StackPanel buttons = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 0, 0, 8)
        };
        buttons.Children.Add(Button("New...", (_, _) => newAction()));
        DockPanel.SetDock(buttons, Dock.Top);
        panel.Children.Add(buttons);
        panel.Children.Add(list);
        return panel;
    }

    private static Border CreatePanel(string title, Control content)
    {
        DockPanel panel = new();
        TextBlock heading = new()
        {
            Text = title,
            FontSize = 18,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64)),
            Margin = new Thickness(0, 0, 0, 8)
        };
        DockPanel.SetDock(heading, Dock.Top);
        panel.Children.Add(heading);
        panel.Children.Add(content);

        return new Border
        {
            Margin = new Thickness(6),
            BorderBrush = new SolidColorBrush(Color.FromRgb(190, 203, 216)),
            BorderThickness = new Thickness(1),
            Background = new SolidColorBrush(Color.FromRgb(251, 253, 255)),
            Padding = new Thickness(12),
            Child = panel
        };
    }

    private static ListBox CreateList(System.Collections.IEnumerable items, Action<string> openAction, Action<string> removeAction)
    {
        ListBox list = new()
        {
            ItemsSource = items,
            ItemTemplate = new FuncDataTemplate<string>((value, _) =>
            {
                DockPanel row = new()
                {
                    LastChildFill = true
                };
                Button remove = Button("Remove", (_, _) => removeAction(value));
                remove.Padding = new Thickness(8, 3);
                remove.MinWidth = 64;
                remove.Margin = new Thickness(6, 2, 10, 2);
                DockPanel.SetDock(remove, Dock.Right);
                row.Children.Add(remove);

                Button open = Button(value, (_, _) => openAction(value));
                open.HorizontalContentAlignment = HorizontalAlignment.Left;
                open.Padding = new Thickness(4, 3);
                open.Margin = new Thickness(0, 2);
                open.Foreground = new SolidColorBrush(Color.FromRgb(22, 82, 150));
                open.Background = Brushes.Transparent;
                open.BorderThickness = new Thickness(0);
                open.MinWidth = 0;
                row.Children.Add(open);
                return row;
            }),
            Background = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(190, 203, 216)),
            BorderThickness = new Thickness(1)
        };
        ScrollViewer.SetVerticalScrollBarVisibility(list, ScrollBarVisibility.Visible);
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Auto);
        list.KeyDown += (_, args) =>
        {
            if (args.Key == Key.Enter && list.SelectedItem is string selected)
            {
                openAction(selected);
                args.Handled = true;
            }
        };
        return list;
    }

    private static Control Field(string label, Control input)
    {
        StackPanel stack = new()
        {
            Spacing = 3
        };
        stack.Children.Add(new TextBlock
        {
            Text = label,
            Foreground = new SolidColorBrush(Color.FromRgb(74, 85, 104)),
            FontSize = 13
        });
        stack.Children.Add(input);
        return stack;
    }

    private static Control FieldWithButtons(string label, TextBox input, IReadOnlyList<(string Text, Action Action)> buttons)
    {
        StackPanel stack = new()
        {
            Spacing = 3
        };
        stack.Children.Add(new TextBlock
        {
            Text = label,
            Foreground = new SolidColorBrush(Color.FromRgb(74, 85, 104)),
            FontSize = 13
        });

        StackPanel row = new()
        {
            Spacing = 4
        };
        WrapPanel buttonRow = new()
        {
            ItemSpacing = 6,
            LineSpacing = 4
        };
        foreach ((string text, Action action) in buttons)
        {
            buttonRow.Children.Add(Button(text, (_, _) => action()));
        }

        row.Children.Add(input);
        row.Children.Add(buttonRow);
        stack.Children.Add(row);
        return stack;
    }

    private Control DirectoryField(string label, TextBox input)
    {
        return FieldWithButtons(label, input,
        [
            ("Browse...", () => _ = BrowseDirectoryIntoAsync(label, input))
        ]);
    }

    private static Control BuildToggleGrid(IReadOnlyList<CheckBox> checks)
    {
        Grid grid = new()
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            RowSpacing = 5,
            ColumnSpacing = 10
        };

        for (int i = 0; i < checks.Count; i++)
        {
            int row = i / 2;
            if (grid.RowDefinitions.Count <= row)
            {
                grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            }

            Grid.SetRow(checks[i], row);
            Grid.SetColumn(checks[i], i % 2);
            grid.Children.Add(checks[i]);
        }

        return grid;
    }

    private static Control Expander(string header, Control content)
        => new Expander
        {
            Header = header,
            Content = new Border
            {
                Padding = new Thickness(0, 8, 0, 0),
                Child = content
            }
        };

    private static Control TwoColumn(Control left, Control right)
    {
        Grid grid = new()
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            ColumnSpacing = 10
        };
        grid.Children.Add(left);
        Grid.SetColumn(right, 1);
        grid.Children.Add(right);
        return grid;
    }

    private static Button Button(string text, EventHandler<RoutedEventArgs> handler)
    {
        Button button = new()
        {
            Content = text,
            Padding = new Thickness(12, 6),
            MinWidth = 78
        };
        button.Click += handler;
        return button;
    }

    private void LoadConfigFields(bool markClean = true)
    {
        _loadingConfigFields = true;
        try
        {
            _configFile.Text = _state.ConfigPath;
            _skinFile.Text = _state.Config.SkinFile;
            _dailySkins.Clear();
            _dailySkins.AddRange(_state.Config.DailySkins);
            UpdateDailySkinsSummary();
            _defaultEmulator.Text = _state.Config.DefaultEmulator;
            _defaultGameCategory.Text = _state.Config.DefaultGameCategory;
            _windowMode.SelectedItem = _state.Config.WindowMode;
            _vsyncMode.SelectedItem = _state.Config.VsyncMode;
            _xRes.Text = _state.Config.MainScreenXRes.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _yRes.Text = _state.Config.MainScreenYRes.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _inputDelay.Text = _state.Config.InputRepeatDelay.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _movieDelay.Text = _state.Config.MovieDelay.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _screenSaverDelay.Text = _state.Config.ScreenSaverDelay.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _debugSkin.Text = _state.Config.DebugSkin.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _hideTaskBar.IsChecked = _state.Config.HideTaskBar;
            _hideMouse.IsChecked = _state.Config.HideMouse;
            _useIntroVideo.IsChecked = _state.Config.UseIntroVideo;
            _useExitVideo.IsChecked = _state.Config.UseExitVideo;
            _useLaunchVideo.IsChecked = _state.Config.UseLaunchVideo;
            _useArcadeModes.IsChecked = _state.Config.UseArcadeModes;
            _unifiedGameList.IsChecked = _state.Config.UnifiedGameList;
            _listWraparound.IsChecked = _state.Config.ListWraparound;
            _useAntialiasing.IsChecked = _state.Config.UseAntialiasing;
            _useMultipleCores.IsChecked = _state.Config.UseMultipleCores;
            _suppressGameplaySound.IsChecked = _state.Config.SuppressGameplaySound;
            _muteAllSound.IsChecked = _state.Config.MuteAllSound;
            _modelWireframeOnly.IsChecked = _state.Config.ModelWireframeOnly;
            _launchExtraMs.Text = _state.Config.LaunchStateExtraMilliseconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _miscImagesPath.Text = _state.Config.MiscImagesPath;
            _miscMoviesPath.Text = _state.Config.MiscMoviesPath;
            _emulatorLogosPath.Text = _state.Config.EmulatorLogosPath;
            _categoryLogosPath.Text = _state.Config.CategoryLogosPath;
            _defaultSnapsPath.Text = _state.Config.DefaultSnapsPath;
            _defaultMoviesPath.Text = _state.Config.DefaultMoviesPath;
            _defaultTitlesPath.Text = _state.Config.DefaultTitlesPath;
            _defaultMarqueesPath.Text = _state.Config.DefaultMarqueesPath;
            _logLevel.Text = _state.Config.LogLevel.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _debugImages.Text = _state.Config.DebugImages.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _debugFFMpeg.Text = _state.Config.DebugFFMpeg.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _debugScreen.Text = _state.Config.DebugScreen.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _debugSound.Text = _state.Config.DebugSound.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _debugFonts.Text = _state.Config.DebugFonts.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _debugXml.Text = _state.Config.DebugXml.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _debugDisplay.Text = _state.Config.DebugDisplay.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _debugFiles.Text = _state.Config.DebugFiles.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _debugMemory.Text = _state.Config.DebugMemory.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _debugScene.Text = _state.Config.DebugScene.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _debugInput.Text = _state.Config.DebugInput.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _debugAnimations.Text = _state.Config.DebugAnimations.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _debugShaders.Text = _state.Config.DebugShaders.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _debugModels.Text = _state.Config.DebugModels.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _debugParticleSystem.Text = _state.Config.DebugParticleSystem.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _debugLaunch.Text = _state.Config.DebugLaunch.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _drawGrid.IsChecked = _state.Config.DrawGrid != 0;
            _drawFps.IsChecked = _state.Config.DrawFps != 0;
        }
        finally
        {
            _loadingConfigFields = false;
        }

        if (markClean)
        {
            _dirty = false;
        }
    }

    private void ApplyConfigFields()
    {
        _state.Config.SkinFile = _skinFile.Text?.Trim() ?? string.Empty;
        _state.Config.DailySkins.Clear();
        _state.Config.DailySkins.AddRange(_dailySkins);
        _state.Config.DefaultEmulator = NormalizeFileName(_defaultEmulator.Text, ".emu");
        _state.Config.DefaultGameCategory = NormalizeFileName(_defaultGameCategory.Text, ".kat");
        if (_windowMode.SelectedItem is WindowMode mode)
        {
            _state.Config.WindowMode = mode;
            _state.Config.Fullscreen = mode != WindowMode.Windowed;
        }
        if (_vsyncMode.SelectedItem is VsyncMode vsyncMode)
        {
            _state.Config.VsyncMode = vsyncMode;
        }

        _state.Config.MainScreenXRes = ReadInt(_xRes, _state.Config.MainScreenXRes);
        _state.Config.MainScreenYRes = ReadInt(_yRes, _state.Config.MainScreenYRes);
        _state.Config.InputRepeatDelay = ReadInt(_inputDelay, _state.Config.InputRepeatDelay);
        _state.Config.MovieDelay = ReadInt(_movieDelay, _state.Config.MovieDelay);
        _state.Config.ScreenSaverDelay = ReadInt(_screenSaverDelay, _state.Config.ScreenSaverDelay);
        _state.Config.DebugSkin = ReadInt(_debugSkin, _state.Config.DebugSkin);
        _state.Config.HideTaskBar = _hideTaskBar.IsChecked == true;
        _state.Config.HideMouse = _hideMouse.IsChecked == true;
        _state.Config.UseIntroVideo = _useIntroVideo.IsChecked == true;
        _state.Config.UseExitVideo = _useExitVideo.IsChecked == true;
        _state.Config.UseLaunchVideo = _useLaunchVideo.IsChecked == true;
        _state.Config.UseArcadeModes = _useArcadeModes.IsChecked == true;
        _state.Config.UnifiedGameList = _unifiedGameList.IsChecked == true;
        _state.Config.ListWraparound = _listWraparound.IsChecked == true;
        _state.Config.UseAntialiasing = _useAntialiasing.IsChecked == true;
        _state.Config.UseMultipleCores = _useMultipleCores.IsChecked == true;
        _state.Config.SuppressGameplaySound = _suppressGameplaySound.IsChecked == true;
        _state.Config.MuteAllSound = _muteAllSound.IsChecked == true;
        _state.Config.ModelWireframeOnly = _modelWireframeOnly.IsChecked == true;
        _state.Config.LaunchStateExtraMilliseconds = ReadInt(_launchExtraMs, _state.Config.LaunchStateExtraMilliseconds);
        _state.Config.MiscImagesPath = _miscImagesPath.Text?.Trim() ?? string.Empty;
        _state.Config.MiscMoviesPath = _miscMoviesPath.Text?.Trim() ?? string.Empty;
        _state.Config.EmulatorLogosPath = _emulatorLogosPath.Text?.Trim() ?? string.Empty;
        _state.Config.CategoryLogosPath = _categoryLogosPath.Text?.Trim() ?? string.Empty;
        _state.Config.DefaultSnapsPath = _defaultSnapsPath.Text?.Trim() ?? string.Empty;
        _state.Config.DefaultMoviesPath = _defaultMoviesPath.Text?.Trim() ?? string.Empty;
        _state.Config.DefaultTitlesPath = _defaultTitlesPath.Text?.Trim() ?? string.Empty;
        _state.Config.DefaultMarqueesPath = _defaultMarqueesPath.Text?.Trim() ?? string.Empty;
        _state.Config.LogLevel = ReadInt(_logLevel, _state.Config.LogLevel);
        _state.Config.DebugImages = ReadInt(_debugImages, _state.Config.DebugImages);
        _state.Config.DebugFFMpeg = ReadInt(_debugFFMpeg, _state.Config.DebugFFMpeg);
        _state.Config.DebugScreen = ReadInt(_debugScreen, _state.Config.DebugScreen);
        _state.Config.DebugSound = ReadInt(_debugSound, _state.Config.DebugSound);
        _state.Config.DebugFonts = ReadInt(_debugFonts, _state.Config.DebugFonts);
        _state.Config.DebugXml = ReadInt(_debugXml, _state.Config.DebugXml);
        _state.Config.DebugDisplay = ReadInt(_debugDisplay, _state.Config.DebugDisplay);
        _state.Config.DebugFiles = ReadInt(_debugFiles, _state.Config.DebugFiles);
        _state.Config.DebugMemory = ReadInt(_debugMemory, _state.Config.DebugMemory);
        _state.Config.DebugScene = ReadInt(_debugScene, _state.Config.DebugScene);
        _state.Config.DebugInput = ReadInt(_debugInput, _state.Config.DebugInput);
        _state.Config.DebugAnimations = ReadInt(_debugAnimations, _state.Config.DebugAnimations);
        _state.Config.DebugShaders = ReadInt(_debugShaders, _state.Config.DebugShaders);
        _state.Config.DebugModels = ReadInt(_debugModels, _state.Config.DebugModels);
        _state.Config.DebugParticleSystem = ReadInt(_debugParticleSystem, _state.Config.DebugParticleSystem);
        _state.Config.DebugLaunch = ReadInt(_debugLaunch, _state.Config.DebugLaunch);
        _state.Config.DrawGrid = _drawGrid.IsChecked == true ? 1 : 0;
        _state.Config.DrawFps = _drawFps.IsChecked == true ? 1 : 0;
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

    private void TrackConfigFieldChanges()
    {
        foreach (TextBox textBox in new[]
                 {
                     _skinFile, _defaultEmulator, _defaultGameCategory, _xRes, _yRes, _inputDelay, _movieDelay,
                     _screenSaverDelay, _debugSkin, _launchExtraMs, _miscImagesPath, _miscMoviesPath,
                     _emulatorLogosPath, _categoryLogosPath, _defaultSnapsPath, _defaultMoviesPath,
                     _defaultTitlesPath, _defaultMarqueesPath, _logLevel, _debugImages, _debugFFMpeg, _debugScreen,
                     _debugSound, _debugFonts, _debugXml, _debugDisplay, _debugFiles, _debugMemory, _debugScene,
                     _debugInput, _debugAnimations, _debugShaders, _debugModels, _debugParticleSystem, _debugLaunch
                 })
        {
            textBox.TextChanged += (_, _) => MarkDirty();
        }

        _windowMode.SelectionChanged += (_, _) => MarkDirty();
        _vsyncMode.SelectionChanged += (_, _) => MarkDirty();
        foreach (CheckBox checkBox in new[]
                 {
                     _hideTaskBar, _hideMouse, _useIntroVideo, _useExitVideo, _useLaunchVideo, _useArcadeModes,
                     _unifiedGameList, _listWraparound, _useAntialiasing, _useMultipleCores, _suppressGameplaySound,
                     _muteAllSound, _modelWireframeOnly, _drawGrid, _drawFps
                 })
        {
            checkBox.PropertyChanged += (_, args) =>
            {
                if (args.Property == CheckBox.IsCheckedProperty)
                {
                    MarkDirty();
                }
            };
        }
    }

    private void MarkDirty()
    {
        if (!_loadingConfigFields)
        {
            _dirty = true;
        }
    }

    private void ReloadConfig()
    {
        _state.LoadConfig();
        LoadConfigFields();
        UpdateStatus();
    }

    private void SaveConfig()
    {
        ApplyConfigFields();
        _state.SaveConfig();
        _dirty = false;
        UpdateStatus();
    }

    private void SaveConfigAndClose()
    {
        SaveConfig();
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
            Path.GetFileName(_state.ConfigPath),
            SaveConfigAndClose,
            CloseAfterPrompt);
        prompt.Closed += (_, _) => _closePromptOpen = false;
        prompt.Show(this);
    }

    private async Task ImportConfigAsync()
    {
        IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Import Khameleon Configuration",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Khameleon Config")
                {
                    Patterns = ["*.kfg", "*.xml", "*.txt"]
                }
            ]
        });

        IStorageFile? file = files.FirstOrDefault();
        if (file?.Path.LocalPath is not string path || string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        if (!_state.TryImportConfig(path, out string error))
        {
            _status.Text = error;
            return;
        }

        LoadConfigFields(markClean: false);
        MarkDirty();
        _state.RefreshLibraries();
        UpdateStatus();
    }

    private async Task BrowseDirectoryIntoAsync(string title, TextBox target)
    {
        IReadOnlyList<IStorageFolder> folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Select " + title,
            AllowMultiple = false
        });

        IStorageFolder? folder = folders.FirstOrDefault();
        string? localPath = folder?.Path.LocalPath;
        if (string.IsNullOrWhiteSpace(localPath))
        {
            return;
        }

        string root = Path.GetFullPath(_state.AppRoot);
        string selected = Path.GetFullPath(localPath);
        string relative = Path.GetRelativePath(root, selected);
        target.Text = relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative)
            ? selected
            : relative;
    }

    private void EditConfigSource()
    {
        ApplyConfigFields();
        SkinElementSourceWindow window = new(
            "Configuration Source",
            "Configuration Source",
            _state.RenderConfigSource(),
            ApplyConfigSource);
        window.Show(this);
    }

    private string? ApplyConfigSource(string source)
    {
        if (!_state.TryApplyConfigSource(source, out string error))
        {
            return error;
        }

        LoadConfigFields(markClean: false);
        MarkDirty();
        UpdateStatus();
        return null;
    }

    private void ValidateConfig()
    {
        ApplyConfigFields();
        List<string> messages = _state.ValidateConfig();
        UpdateStatus();
        new ConfigValidationWindow(messages).Show(this);
    }

    private static int ReadInt(TextBox textBox, int fallback)
        => int.TryParse(textBox.Text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int value)
            ? value
            : fallback;

    private void OpenSelectedSkin(string fileName)
    {
        ShowAndRefreshOnClose(new SkinEditorWindow(_state, fileName));
    }

    private void SelectSkinFile()
    {
        List<string> files = _state.GetFiles("skins");
        if (files.Count == 0)
        {
            return;
        }

        OptionPickerWindow picker = new("Choose Skin File", files, _skinFile.Text ?? string.Empty, selected =>
        {
            _skinFile.Text = Path.GetFileName(selected.Trim());
        });
        picker.Show(this);
    }

    private void EditDailySkins()
    {
        new DailySkinRotationWindow(_state.GetFiles("skins"), _dailySkins, SetDailySkins).Show(this);
    }

    private void SetDailySkins(IReadOnlyList<string> skins)
    {
        if (_dailySkins.SequenceEqual(skins, StringComparer.Ordinal))
        {
            return;
        }

        _dailySkins.Clear();
        _dailySkins.AddRange(skins);
        UpdateDailySkinsSummary();
        MarkDirty();
    }

    // One line for the main panel: the rotation's size and today's pick, or that there is none.
    private void UpdateDailySkinsSummary()
    {
        if (_dailySkins.Count == 0)
        {
            _dailySkinsSummary.Text = "Off: always starts on the Skin File";
            return;
        }

        Params rotation = new()
        {
            DailySkins = _dailySkins.ToList()
        };
        string today = rotation.GetDailySkin(DateOnly.FromDateTime(DateTime.Now)) ?? string.Empty;
        string count = _dailySkins.Count == 1 ? "1 skin" : $"{_dailySkins.Count} skins";
        _dailySkinsSummary.Text = $"{count}, today: {today}";
    }

    private void SelectConfigFile()
    {
        List<string> files = _state.ConfigFiles.ToList();
        if (files.Count == 0)
        {
            _status.Text = "No configuration profiles are available.";
            return;
        }

        OptionPickerWindow picker = new("Choose Configuration File", files, Path.GetFileName(_state.ConfigPath), selected =>
        {
            if (!_state.LoadConfigFile(selected, out string error))
            {
                _status.Text = error;
                return;
            }

            LoadConfigFields();
            UpdateStatus();
        });
        picker.Show(this);
    }

    private void SaveConfigCopyAs()
    {
        string defaultName = BuildDefaultConfigCopyFileName(_state.ConfigPath);
        PromptTextWindow prompt = new("Save Configuration Copy As", "Configuration file name", defaultName, fileName =>
        {
            ApplyConfigFields();
            if (!_state.SaveConfigAs(fileName, out string error))
            {
                _status.Text = error;
                return;
            }

            LoadConfigFields();
            UpdateStatus();
        });
        prompt.Show(this);
    }

    private void PickInto(string title, string scope, TextBox target)
    {
        List<string> files = _state.GetFiles(scope);
        if (files.Count == 0)
        {
            return;
        }

        OptionPickerWindow picker = new(title, files, target.Text ?? string.Empty, selected =>
        {
            target.Text = Path.GetFileName(selected.Trim());
        });
        picker.Show(this);
    }

    private void OpenSelectedEmulator(string fileName)
    {
        Emulator emulator = _state.LoadEmulator(fileName);
        EmulatorEditorWindow window = new(_state, emulator);
        ShowAndRefreshOnClose(window);
    }

    private void OpenSelectedCategory(string fileName)
    {
        GameCategory category = _state.LoadCategory(fileName);
        CategoryEditorWindow window = new(_state, category);
        ShowAndRefreshOnClose(window);
    }

    private void NewSkin()
    {
        string candidate = "new.skn";
        ShowAndRefreshOnClose(new SkinEditorWindow(_state, candidate));
    }

    private static string NormalizeSkinName(string? value)
    {
        string fileName = Path.GetFileName((value ?? string.Empty).Trim());
        if (string.IsNullOrWhiteSpace(fileName))
        {
            fileName = "new.skn";
        }

        return fileName.EndsWith(".skn", StringComparison.OrdinalIgnoreCase)
            ? fileName
            : fileName + ".skn";
    }

    private static string NormalizeFileName(string? value, string extension)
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

    private static string BuildDefaultConfigCopyFileName(string path)
    {
        string baseName = Path.GetFileNameWithoutExtension(path);
        if (string.IsNullOrWhiteSpace(baseName))
        {
            baseName = "khameleon";
        }

        return baseName + "-copy.kfg";
    }

    private void NewEmulator()
    {
        Emulator emulator = new()
        {
            EmulatorFilename = "new.emu",
            EmulatorDisplayName = "New Emulator"
        };
        ShowAndRefreshOnClose(new EmulatorEditorWindow(_state, emulator));
    }

    private void NewCategory()
    {
        GameCategory category = new()
        {
            CategoryFilename = "new.kat",
            CategoryName = "New Category"
        };
        ShowAndRefreshOnClose(new CategoryEditorWindow(_state, category));
    }

    private void RemoveSkin(string fileName)
    {
        new ConfirmWindow("Remove Skin", $"Remove {fileName}?", () =>
        {
            if (!_state.DeleteSkin(fileName, out string error))
            {
                _status.Text = error;
                return;
            }

            UpdateStatus();
        }).Show(this);
    }

    private void RemoveEmulator(string fileName)
    {
        new ConfirmWindow("Remove Emulator", $"Remove {fileName}?", () =>
        {
            if (!_state.DeleteEmulator(fileName, out string error))
            {
                _status.Text = error;
                return;
            }

            UpdateStatus();
        }).Show(this);
    }

    private void RemoveCategory(string fileName)
    {
        new ConfirmWindow("Remove Category", $"Remove {fileName} and its filter file?", () =>
        {
            if (!_state.DeleteCategory(fileName, out string error))
            {
                _status.Text = error;
                return;
            }

            UpdateStatus();
        }).Show(this);
    }

    private void RefreshLibraries()
    {
        _state.RefreshLibraries();
        UpdateStatus();
    }

    private void UpdateStatus()
        => _status.Text = _state.Status;

    private void ShowAndRefreshOnClose(Window window)
    {
        window.Closed += (_, _) =>
        {
            _state.RefreshLibraries();
            UpdateStatus();
        };
        window.Show(this);
    }
}
