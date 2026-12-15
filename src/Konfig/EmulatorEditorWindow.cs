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
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Khameleon.LibCore.Games;
using Khameleon.LibCore.IO;

namespace Konfig;

internal sealed class EmulatorEditorWindow : Window
{
    private readonly KonfigState _state;
    private Emulator _emulator;
    private readonly TextBox _fileName = new();
    private readonly TextBox _displayName = new();
    private readonly TextBox _logoFile = new() { PlaceholderText = "e.g. images/logos/mamelogo.png" };
    private readonly TextBox _category = new();
    private readonly TextBox _romExtension = new() { PlaceholderText = "e.g. .zip" };
    private readonly TextBox _romPathInput = new() { PlaceholderText = "e.g. {emulators}/mame/roms" };
    private readonly TextBox _snapPath = new();
    private readonly TextBox _moviePath = new();
    private readonly TextBox _movieOverlayPath = new();
    private readonly TextBox _titlePath = new();
    private readonly TextBox _marqueePath = new();
    private readonly TextBox _cabinetPath = new();
    private readonly TextBox _flyerPath = new();
    private readonly TextBox _controlPanelPath = new();
    private readonly TextBox _bezelPath = new();
    private readonly TextBox _boxArtPath = new();
    private readonly TextBox _coverPath = new();
    private readonly TextBox _controlPath = new();
    private readonly TextBox _wheelPath = new();
    private readonly TextBox _particlePath = new();
    private readonly TextBox _other1Path = new();
    private readonly TextBox _other2Path = new();
    private readonly TextBox _other3Path = new();
    private readonly TextBox _other4Path = new();
    private readonly TextBlock _status = new();
    private readonly StackPanel _romPathsPanel = new() { Spacing = 6 };
    private readonly StackPanel _commandsPanel = new() { Spacing = 8 };
    private int _selectedRomPathIndex = -1;
    private bool _dirty;
    private bool _allowClose;
    private bool _closePromptOpen;
    private bool _loadingFields;

    public EmulatorEditorWindow(KonfigState state, Emulator emulator)
    {
        _state = state;
        _emulator = emulator;
        Title = "Emulator Editor";
        Width = 760;
        Height = 620;
        MinWidth = 620;
        MinHeight = 480;
        Background = Brushes.WhiteSmoke;
        BuildUi();
        TrackFieldChanges();
        LoadFields();
    }

    private void BuildUi()
    {
        DockPanel shell = new()
        {
            Margin = new Thickness(14)
        };
        Content = shell;

        TextBlock title = new()
        {
            Text = "Emulator",
            FontSize = 22,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64)),
            Margin = new Thickness(0, 0, 0, 12)
        };
        DockPanel.SetDock(title, Dock.Top);
        shell.Children.Add(title);

        StackPanel buttons = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 12, 0, 0)
        };
        buttons.Children.Add(Button("Save", SaveAndClose));
        buttons.Children.Add(Button("Edit Source", EditSource));
        buttons.Children.Add(Button("Import Source...", () => _ = ImportSourceAsync()));
        buttons.Children.Add(Button("Cancel", RequestClose));
        DockPanel.SetDock(buttons, Dock.Bottom);
        shell.Children.Add(buttons);

        _status.Foreground = new SolidColorBrush(Color.FromRgb(74, 85, 104));
        _status.TextWrapping = TextWrapping.Wrap;
        _status.Margin = new Thickness(0, 0, 0, 8);
        DockPanel.SetDock(_status, Dock.Top);
        shell.Children.Add(_status);

        StackPanel fields = new()
        {
            Spacing = 10
        };
        fields.Children.Add(Field("File", _fileName));
        fields.Children.Add(Field("Display Name", _displayName));
        fields.Children.Add(Field("Logo File", _logoFile));
        fields.Children.Add(FieldWithButton("Category File", _category, "Select...", () => PickInto("Select Category File", "categories", _category, Path.GetFileName)));
        fields.Children.Add(Field("ROM Extension", _romExtension));
        fields.Children.Add(BuildRomPathsEditor());
        fields.Children.Add(DirectoryField("Snap Path", _snapPath));
        fields.Children.Add(DirectoryField("Movie Path", _moviePath));
        fields.Children.Add(DirectoryField("Movie Overlay Path", _movieOverlayPath));
        fields.Children.Add(DirectoryField("Title Path", _titlePath));
        fields.Children.Add(DirectoryField("Marquee Path", _marqueePath));
        fields.Children.Add(DirectoryField("Cabinet Path", _cabinetPath));
        fields.Children.Add(DirectoryField("Flyer Path", _flyerPath));
        fields.Children.Add(DirectoryField("Control Panel Path", _controlPanelPath));
        fields.Children.Add(DirectoryField("Bezel Path", _bezelPath));
        fields.Children.Add(DirectoryField("Box Art Path", _boxArtPath));
        fields.Children.Add(DirectoryField("Cover Path", _coverPath));
        fields.Children.Add(DirectoryField("Control Path", _controlPath));
        fields.Children.Add(DirectoryField("Wheel Path", _wheelPath));
        fields.Children.Add(DirectoryField("Particle Path", _particlePath));
        fields.Children.Add(DirectoryField("Other 1 Path", _other1Path));
        fields.Children.Add(DirectoryField("Other 2 Path", _other2Path));
        fields.Children.Add(DirectoryField("Other 3 Path", _other3Path));
        fields.Children.Add(DirectoryField("Other 4 Path", _other4Path));
        fields.Children.Add(new TextBlock
        {
            Text = "Launch Commands",
            FontSize = 18,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64)),
            Margin = new Thickness(0, 12, 0, 0)
        });
        fields.Children.Add(Button("Add Command", AddCommand));
        fields.Children.Add(_commandsPanel);
        shell.Children.Add(new ScrollViewer { Content = fields });
    }

    private void LoadFields(bool preserveDirty = false)
    {
        _loadingFields = true;
        try
        {
            EnsureEmulatorDefaults(_emulator);
            _fileName.Text = _emulator.EmulatorFilename;
            _displayName.Text = _emulator.EmulatorDisplayName;
            _logoFile.Text = _emulator.EmulatorLogoFile;
            _category.Text = _emulator.CategoryFilename;
            _romExtension.Text = _emulator.RomExtension;
            _selectedRomPathIndex = -1;
            _romPathInput.Text = string.Empty;
            _snapPath.Text = _emulator.SnapPath;
            _moviePath.Text = _emulator.MoviePath;
            _movieOverlayPath.Text = _emulator.MovieOverlayPath;
            _titlePath.Text = _emulator.TitlePath;
            _marqueePath.Text = _emulator.MarqueePath;
            _cabinetPath.Text = _emulator.CabinetPath;
            _flyerPath.Text = _emulator.FlyerPath;
            _controlPanelPath.Text = _emulator.ControlPanelPath;
            _bezelPath.Text = _emulator.BezelPath;
            _boxArtPath.Text = _emulator.BoxArtPath;
            _coverPath.Text = _emulator.CoverPath;
            _controlPath.Text = _emulator.ControlPath;
            _wheelPath.Text = _emulator.WheelPath;
            _particlePath.Text = _emulator.ParticlePath;
            _other1Path.Text = _emulator.Other1Path;
            _other2Path.Text = _emulator.Other2Path;
            _other3Path.Text = _emulator.Other3Path;
            _other4Path.Text = _emulator.Other4Path;
            RebuildRomPathList();
            RebuildCommandList();
        }
        finally
        {
            _loadingFields = false;
        }

        if (!preserveDirty)
        {
            _dirty = false;
        }
    }

    private void ApplyFields()
    {
        _emulator.EmulatorFilename = _fileName.Text?.Trim() ?? string.Empty;
        _emulator.EmulatorDisplayName = _displayName.Text?.Trim() ?? string.Empty;
        _emulator.EmulatorLogoFile = _logoFile.Text?.Trim() ?? string.Empty;
        _emulator.CategoryFilename = _category.Text?.Trim() ?? string.Empty;
        _emulator.RomExtension = _romExtension.Text?.Trim() ?? string.Empty;
        NormalizeRomPaths();
        _emulator.SnapPath = _snapPath.Text?.Trim() ?? string.Empty;
        _emulator.MoviePath = _moviePath.Text?.Trim() ?? string.Empty;
        _emulator.MovieOverlayPath = _movieOverlayPath.Text?.Trim() ?? string.Empty;
        _emulator.TitlePath = _titlePath.Text?.Trim() ?? string.Empty;
        _emulator.MarqueePath = _marqueePath.Text?.Trim() ?? string.Empty;
        _emulator.CabinetPath = _cabinetPath.Text?.Trim() ?? string.Empty;
        _emulator.FlyerPath = _flyerPath.Text?.Trim() ?? string.Empty;
        _emulator.ControlPanelPath = _controlPanelPath.Text?.Trim() ?? string.Empty;
        _emulator.BezelPath = _bezelPath.Text?.Trim() ?? string.Empty;
        _emulator.BoxArtPath = _boxArtPath.Text?.Trim() ?? string.Empty;
        _emulator.CoverPath = _coverPath.Text?.Trim() ?? string.Empty;
        _emulator.ControlPath = _controlPath.Text?.Trim() ?? string.Empty;
        _emulator.WheelPath = _wheelPath.Text?.Trim() ?? string.Empty;
        _emulator.ParticlePath = _particlePath.Text?.Trim() ?? string.Empty;
        _emulator.Other1Path = _other1Path.Text?.Trim() ?? string.Empty;
        _emulator.Other2Path = _other2Path.Text?.Trim() ?? string.Empty;
        _emulator.Other3Path = _other3Path.Text?.Trim() ?? string.Empty;
        _emulator.Other4Path = _other4Path.Text?.Trim() ?? string.Empty;
        EnsureEmulatorDefaults(_emulator);
        _fileName.Text = _emulator.EmulatorFilename;
        _displayName.Text = _emulator.EmulatorDisplayName;
        _category.Text = _emulator.CategoryFilename;
        _romExtension.Text = _emulator.RomExtension;
    }

    private Control BuildRomPathsEditor()
    {
        StackPanel stack = new()
        {
            Spacing = 6
        };
        stack.Children.Add(new TextBlock
        {
            Text = "ROM Paths",
            Foreground = Brushes.DimGray
        });

        StackPanel row = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8
        };
        _romPathInput.Width = 430;
        row.Children.Add(_romPathInput);
        row.Children.Add(Button("Browse...", () => _ = BrowseDirectoryIntoAsync("ROM Path", _romPathInput)));
        row.Children.Add(Button("Add/Update", AddOrUpdateRomPath));
        row.Children.Add(Button("Clear", () =>
        {
            _selectedRomPathIndex = -1;
            _romPathInput.Text = string.Empty;
        }));
        stack.Children.Add(row);
        stack.Children.Add(_romPathsPanel);
        return stack;
    }

    private void SelectRomPath(int index)
    {
        if (index < 0 || index >= _emulator.RomPaths.Count)
        {
            return;
        }

        _selectedRomPathIndex = index;
        _romPathInput.Text = _emulator.RomPaths[index];
        RebuildRomPathList();
    }

    private void AddOrUpdateRomPath()
    {
        string value = (_romPathInput.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        if (_selectedRomPathIndex >= 0 && _selectedRomPathIndex < _emulator.RomPaths.Count)
        {
            _emulator.RomPaths[_selectedRomPathIndex] = value;
        }
        else
        {
            _emulator.RomPaths.Add(value);
            _selectedRomPathIndex = _emulator.RomPaths.Count - 1;
        }

        NormalizeRomPaths();
        RebuildRomPathList();
        MarkDirty();
    }

    private void RemoveRomPath(int index)
    {
        if (index < 0 || index >= _emulator.RomPaths.Count)
        {
            return;
        }

        _emulator.RomPaths.RemoveAt(index);
        if (_selectedRomPathIndex == index)
        {
            _selectedRomPathIndex = -1;
            _romPathInput.Text = string.Empty;
        }
        else if (_selectedRomPathIndex > index)
        {
            _selectedRomPathIndex -= 1;
        }

        RebuildRomPathList();
        MarkDirty();
    }

    private void RebuildRomPathList()
    {
        _romPathsPanel.Children.Clear();
        if (_emulator.RomPaths.Count == 0)
        {
            _romPathsPanel.Children.Add(new TextBlock { Text = "No ROM paths configured.", Foreground = Brushes.DimGray });
            return;
        }

        for (int i = 0; i < _emulator.RomPaths.Count; i++)
        {
            int index = i;
            StackPanel row = new()
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8
            };
            Button select = Button((_selectedRomPathIndex == index ? "* " : string.Empty) + _emulator.RomPaths[index], () => SelectRomPath(index));
            select.HorizontalContentAlignment = HorizontalAlignment.Left;
            select.Width = 430;
            row.Children.Add(select);
            row.Children.Add(Button("Remove", () => RemoveRomPath(index)));
            _romPathsPanel.Children.Add(row);

            TextBlock hint = PathHint.Create();
            PathHint.Show(hint, _emulator.RomPaths[index], _state.AppRoot, ConfiguredPathTarget.Folder);
            _romPathsPanel.Children.Add(hint);
        }
    }

    private void NormalizeRomPaths()
    {
        List<string> normalized = _emulator.RomPaths
            .Where(static path => !string.IsNullOrWhiteSpace(path))
            .Select(static path => path.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        _emulator.RomPaths.Clear();
        _emulator.RomPaths.AddRange(normalized);
        if (_selectedRomPathIndex >= _emulator.RomPaths.Count)
        {
            _selectedRomPathIndex = -1;
        }
    }

    private void AddCommand()
    {
        LaunchCommand command = CreateDefaultLaunchCommand();
        _emulator.LaunchCommands.Add(command);
        RebuildCommandList();
        MarkDirty();
    }

    private void SaveAndClose()
    {
        try
        {
            ApplyFields();
            _state.SaveEmulator(_emulator);
            _status.Foreground = new SolidColorBrush(Color.FromRgb(45, 107, 65));
            _status.Text = $"Saved {_emulator.EmulatorFilename}";
            _dirty = false;
            CloseAfterPrompt();
        }
        catch (Exception ex)
        {
            _status.Foreground = Brushes.Firebrick;
            _status.Text = ex.Message;
        }
    }

    private void EditSource()
    {
        ApplyFields();
        string source = _state.RenderEmulatorSource(_emulator);
        SkinElementSourceWindow window = new(
            $"Emulator Source - {_emulator.EmulatorFilename}",
            "Emulator Source",
            source,
            ApplySource);
        window.Show(this);
    }

    private async Task ImportSourceAsync()
    {
        IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Import Emulator Source",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Emulator Files") { Patterns = ["*.emu"] },
                new FilePickerFileType("XML/Text Files") { Patterns = ["*.xml", "*.txt"] },
                FilePickerFileTypes.All
            ]
        });

        IStorageFile? file = files.Count == 0 ? null : files[0];
        if (file is null)
        {
            return;
        }

        await using Stream stream = await file.OpenReadAsync();
        using StreamReader reader = new(stream);
        string source = await reader.ReadToEndAsync();
        string? error = ApplySource(source);
        if (error is not null)
        {
            _status.Foreground = Brushes.Firebrick;
            _status.Text = error;
            return;
        }

        _status.Foreground = new SolidColorBrush(Color.FromRgb(45, 107, 65));
        _status.Text = $"Imported {file.Name}. Save to keep these changes.";
    }

    private string? ApplySource(string source)
    {
        string fallbackFileName = _fileName.Text ?? _emulator.EmulatorFilename;
        if (!_state.TryApplyEmulatorSource(source, fallbackFileName, out Emulator parsed, out string error))
        {
            return error;
        }

        _emulator = parsed;
        LoadFields(preserveDirty: true);
        MarkDirty();
        _status.Foreground = new SolidColorBrush(Color.FromRgb(45, 107, 65));
        _status.Text = "Emulator source applied. Save to keep these changes.";
        return null;
    }

    private void RebuildCommandList()
    {
        _commandsPanel.Children.Clear();
        if (_emulator.LaunchCommands.Count == 0)
        {
            _commandsPanel.Children.Add(new TextBlock { Text = "No launch commands configured.", Foreground = Brushes.DimGray });
            return;
        }

        for (int i = 0; i < _emulator.LaunchCommands.Count; i++)
        {
            int commandIndex = i;
            LaunchCommand command = _emulator.LaunchCommands[i];
            Border card = new()
            {
                BorderBrush = new SolidColorBrush(Color.FromRgb(190, 203, 216)),
                BorderThickness = new Thickness(1),
                Background = Brushes.White,
                Padding = new Thickness(10),
                Child = BuildCommandCard(commandIndex, command)
            };
            _commandsPanel.Children.Add(card);
        }
    }

    private Control BuildCommandCard(int commandIndex, LaunchCommand command)
    {
        StackPanel stack = new()
        {
            Spacing = 8
        };
        StackPanel header = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8
        };
        header.Children.Add(new TextBlock
        {
            Text = $"Command {commandIndex + 1}",
            FontWeight = FontWeight.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        });
        header.Children.Add(Button("Remove", () =>
        {
            _emulator.LaunchCommands.RemoveAt(commandIndex);
            if (_emulator.LaunchCommands.Count == 0)
            {
                _emulator.LaunchCommands.Add(CreateDefaultLaunchCommand());
            }

            RebuildCommandList();
            MarkDirty();
        }));
        header.Children.Add(Button("Add Part", () =>
        {
            command.AddParmPart(new LaunchPart { PartType = LaunchPartType.RomName });
            RebuildCommandList();
            MarkDirty();
        }));
        stack.Children.Add(header);

        TextBox title = new()
        {
            Text = command.Title
        };
        title.TextChanged += (_, _) =>
        {
            command.Title = title.Text?.Trim() ?? string.Empty;
            MarkDirty();
        };
        CheckBox wait = new()
        {
            Content = "Wait",
            IsChecked = command.Wait,
            IsEnabled = command.ExitDelay is null
        };
        TextBox exitDelay = new()
        {
            Text = command.ExitDelay?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            PlaceholderText = "Blank: Khameleon keeps running"
        };
        exitDelay.TextChanged += (_, _) =>
        {
            string text = exitDelay.Text?.Trim() ?? string.Empty;
            command.ExitDelay = int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int delay)
                ? delay
                : null;
            wait.IsEnabled = command.ExitDelay is null;
            MarkDirty();
        };
        wait.PropertyChanged += (_, args) =>
        {
            if (args.Property == CheckBox.IsCheckedProperty)
            {
                command.Wait = wait.IsChecked == true;
                MarkDirty();
            }
        };
        TextBox exeName = new()
        {
            Text = command.AppPart.PartData
        };
        exeName.TextChanged += (_, _) =>
        {
            command.AppPart.PartType = LaunchPartType.ExeName;
            command.AppPart.PartData = exeName.Text?.Trim() ?? string.Empty;
            MarkDirty();
        };
        TextBox exePath = new()
        {
            Text = command.DirPart.PartData
        };
        exePath.TextChanged += (_, _) =>
        {
            command.DirPart.PartType = LaunchPartType.ExePath;
            command.DirPart.PartData = exePath.Text?.Trim() ?? string.Empty;
            MarkDirty();
        };

        stack.Children.Add(Field("Title", title));
        stack.Children.Add(wait);
        stack.Children.Add(Field("Exit Delay (ms): exit Khameleon this long after launching", exitDelay));
        stack.Children.Add(Field("Exe Name", exeName));
        stack.Children.Add(FieldWithButton("Exe Path", exePath, "Browse...", () =>
        {
            List<string> files = _state.GetFiles("executables");
            if (files.Count == 0)
            {
                return;
            }

            OptionPickerWindow picker = new("Select Executable", files, exeName.Text ?? string.Empty, selected =>
            {
                string selectedPath = selected.Trim().Replace('/', Path.DirectorySeparatorChar);
                string fullPath = Path.IsPathRooted(selectedPath)
                    ? selectedPath
                    : Path.GetFullPath(Path.Combine(_state.AppRoot, selectedPath));
                // Stored without ".exe" and with a portable folder, so the .emu file works on every platform.
                string fileName = Path.GetFileName(fullPath);
                exeName.Text = fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? fileName[..^4] : fileName;
                exePath.Text = Path.GetDirectoryName(fullPath) is { Length: > 0 } directory
                    ? ConfiguredPath.ToPortable(directory, _state.AppRoot)
                    : ".";
                command.AppPart.PartType = LaunchPartType.ExeName;
                command.DirPart.PartType = LaunchPartType.ExePath;
                command.AppPart.PartData = exeName.Text?.Trim() ?? string.Empty;
                command.DirPart.PartData = exePath.Text?.Trim() ?? string.Empty;
                MarkDirty();
            });
            picker.Show(this);
        }));

        TextBlock exeHint = PathHint.Create();
        void UpdateExeHint()
        {
            ShowExecutableHint(exeHint, exeName.Text, exePath.Text);
        }

        exeName.TextChanged += (_, _) => UpdateExeHint();
        exePath.TextChanged += (_, _) => UpdateExeHint();
        UpdateExeHint();
        stack.Children.Add(exeHint);

        for (int i = 0; i < command.ParmParts.Count; i++)
        {
            int partIndex = i;
            LaunchPart part = command.ParmParts[i];
            StackPanel row = new()
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8
            };
            ComboBox type = new()
            {
                ItemsSource = Enum.GetValues<LaunchPartType>().Where(static value => value != LaunchPartType.Unknown).ToArray(),
                SelectedItem = part.PartType == LaunchPartType.Unknown ? LaunchPartType.Literal : part.PartType,
                Width = 130
            };
            TextBox data = new()
            {
                Text = part.PartData,
                Width = 320
            };
            ApplyPartDataHint(data, part.PartType == LaunchPartType.Unknown ? LaunchPartType.Literal : part.PartType);
            type.SelectionChanged += (_, _) =>
            {
                if (type.SelectedItem is LaunchPartType selected)
                {
                    part.PartType = selected;
                    ApplyPartDataHint(data, selected);
                    MarkDirty();
                }
            };
            data.TextChanged += (_, _) =>
            {
                part.PartData = data.Text?.Trim() ?? string.Empty;
                MarkDirty();
            };
            row.Children.Add(type);
            row.Children.Add(data);
            row.Children.Add(Button("Remove", () =>
            {
                command.ParmParts.RemoveAt(partIndex);
                if (command.ParmParts.Count == 0)
                {
                    command.AddParmPart(new LaunchPart { PartType = LaunchPartType.RomName });
                }

                RebuildCommandList();
                MarkDirty();
            }));
            stack.Children.Add(row);
        }

        return stack;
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

    private void TrackFieldChanges()
    {
        foreach (TextBox textBox in new[]
                 {
                     _fileName, _displayName, _logoFile, _category, _romExtension, _snapPath, _moviePath,
                     _movieOverlayPath, _titlePath, _marqueePath, _cabinetPath, _flyerPath, _controlPanelPath,
                     _bezelPath, _boxArtPath, _coverPath, _controlPath, _wheelPath, _particlePath, _other1Path,
                     _other2Path, _other3Path, _other4Path
                 })
        {
            textBox.TextChanged += (_, _) => MarkDirty();
        }
    }

    private void MarkDirty()
    {
        if (!_loadingFields)
        {
            _dirty = true;
        }
    }

    private void RequestClose()
        => Close();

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
            _emulator.EmulatorFilename,
            SaveAndClose,
            CloseAfterPrompt);
        prompt.Closed += (_, _) => _closePromptOpen = false;
        prompt.Show(this);
    }

    private static LaunchCommand CreateDefaultLaunchCommand()
    {
        LaunchCommand command = new()
        {
            Title = "Launch Emulator",
            Wait = true,
            AppPart = new LaunchPart
            {
                PartType = LaunchPartType.ExeName,
                PartData = LaunchCommand.DefaultMameExecutable
            },
            DirPart = new LaunchPart
            {
                PartType = LaunchPartType.ExePath,
                PartData = "."
            }
        };
        command.AddParmPart(new LaunchPart { PartType = LaunchPartType.RomName });
        return command;
    }

    private static void EnsureEmulatorDefaults(Emulator emulator)
    {
        emulator.EmulatorFilename = NormalizeFileName(emulator.EmulatorFilename, ".emu", "new.emu");
        string baseName = Path.GetFileNameWithoutExtension(emulator.EmulatorFilename);
        if (string.IsNullOrWhiteSpace(baseName))
        {
            baseName = "New Emulator";
        }

        emulator.EmulatorDisplayName = string.IsNullOrWhiteSpace(emulator.EmulatorDisplayName)
            ? baseName
            : emulator.EmulatorDisplayName.Trim();
        emulator.CategoryFilename = NormalizeFileName(emulator.CategoryFilename, ".kat", "allgames.kat");
        emulator.RomExtension = (emulator.RomExtension ?? string.Empty).Trim();
        if (emulator.LaunchCommands.Count == 0)
        {
            emulator.LaunchCommands.Add(CreateDefaultLaunchCommand());
        }

        foreach (LaunchCommand command in emulator.LaunchCommands)
        {
            command.Title = string.IsNullOrWhiteSpace(command.Title) ? "Launch Emulator" : command.Title.Trim();
            command.AppPart ??= new LaunchPart { PartType = LaunchPartType.ExeName, PartData = LaunchCommand.DefaultMameExecutable };
            command.DirPart ??= new LaunchPart { PartType = LaunchPartType.ExePath, PartData = "." };
            command.AppPart.PartType = LaunchPartType.ExeName;
            command.DirPart.PartType = LaunchPartType.ExePath;
            command.AppPart.PartData = string.IsNullOrWhiteSpace(command.AppPart.PartData) ? LaunchCommand.DefaultMameExecutable : command.AppPart.PartData.Trim();
            command.DirPart.PartData = string.IsNullOrWhiteSpace(command.DirPart.PartData) ? "." : command.DirPart.PartData.Trim();
            if (command.ParmParts.Count == 0)
            {
                command.AddParmPart(new LaunchPart { PartType = LaunchPartType.RomName });
            }
        }
    }

    private static string NormalizeFileName(string? value, string extension, string fallback)
    {
        string fileName = Path.GetFileName((value ?? string.Empty).Trim());
        if (string.IsNullOrWhiteSpace(fileName))
        {
            fileName = fallback;
        }

        return fileName.EndsWith(extension, StringComparison.OrdinalIgnoreCase) ? fileName : fileName + extension;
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
        StackPanel row = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8
        };
        input.Width = 430;
        row.Children.Add(input);
        row.Children.Add(Button(buttonText, action));
        stack.Children.Add(row);
        return stack;
    }

    private Control DirectoryField(string label, TextBox input)
    {
        StackPanel stack = (StackPanel)FieldWithButton(label, input, "Browse...", () => _ = BrowseDirectoryIntoAsync(label, input));
        stack.Children.Add(PathHint.Attach(input, _state.AppRoot, ConfiguredPathTarget.Folder));
        return stack;
    }

    // Shows which program the command will run, or why it cannot be found, the way Khameleon resolves it at launch.
    private void ShowExecutableHint(TextBlock hint, string? name, string? folder)
    {
        string folderText = (folder ?? string.Empty).Trim();
        ConfiguredPathProblem folderProblem = ConfiguredPath.CheckPath(folderText, _state.AppRoot, ConfiguredPathTarget.Folder, out string folderMessage);
        if (folderProblem is ConfiguredPathProblem.UnresolvedEmulatorsFolder or ConfiguredPathProblem.ForeignDrivePath)
        {
            PathHint.SetText(hint, folderMessage, PathHint.ErrorBrush);
            return;
        }

        string program = ConfiguredPath.ExpandPath(name, _state.AppRoot);
        if (program.Length == 0)
        {
            PathHint.SetText(hint, string.Empty, PathHint.InfoBrush);
            return;
        }

        string folderPath = folderText.Length == 0 ? _state.AppRoot : ConfiguredPath.MakeAbsolute(folderText, _state.AppRoot);
        if (ExecutableLocator.TryResolve(program, folderPath, out string executable, out string error))
        {
            PathHint.SetText(hint, "Runs " + executable, PathHint.InfoBrush);
        }
        else
        {
            PathHint.SetText(hint, error, PathHint.ErrorBrush);
        }
    }

    private void PickInto(string title, string scope, TextBox target, Func<string, string?> transform)
    {
        List<string> files = _state.GetFiles(scope);
        if (files.Count == 0)
        {
            return;
        }

        OptionPickerWindow picker = new(title, files, target.Text ?? string.Empty, selected =>
        {
            target.Text = transform(selected.Trim()) ?? selected.Trim();
        });
        picker.Show(this);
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

        // Inside the data folder or the emulators folder, store a path that works on other computers too.
        target.Text = ConfiguredPath.ToPortable(localPath, _state.AppRoot);
    }

    // Only Literal parts carry data; every other part type fills itself in at launch.
    private static void ApplyPartDataHint(TextBox data, LaunchPartType partType)
    {
        bool usesData = partType == LaunchPartType.Literal;
        data.IsEnabled = usesData;
        data.PlaceholderText = usesData
            ? "e.g. -skip_gameinfo or ($ROMPATH)/($ROMNAME)($ROMEXT)"
            : "Not used for this part type";
    }

    private static Button Button(string text, Action action)
    {
        Button button = new()
        {
            Content = text,
            Padding = new Thickness(12, 6),
            MinWidth = 80
        };
        button.Click += (_, _) => action();
        return button;
    }
}
