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
using System.Xml.Linq;
using Khameleon.LibCore.Input;
using Khameleon.LibCore.Primitives;
using Khameleon.LibCore.UI;
using Khameleon.LibCore.Images;
using Khameleon.LibCore.IO;

namespace Konfig;

internal sealed class SkinEditorWindow : Window
{
    private readonly KonfigState _state;
    private readonly SkinEditorPreviewAssetService _previewAssets;
    private readonly TextBox _fileName = new();
    private readonly TextBox _source = new()
    {
        AcceptsReturn = true,
        AcceptsTab = true,
        FontFamily = FontFamily.Parse("Consolas, Menlo, monospace"),
        FontSize = 13,
        TextWrapping = TextWrapping.NoWrap
    };
    private readonly TextBlock _summary = new();
    private readonly TextBlock _status = new();
    private readonly TextBox _skinVersion = new();
    private readonly TextBox _soundMapFile = new();
    private readonly TextBox _skinEmulators = new() { AcceptsReturn = true, MinHeight = 54 };
    private readonly TextBox _skinGameCategories = new() { AcceptsReturn = true, MinHeight = 54 };
    private readonly TextBox _currentScreenIndex = new();
    private readonly ComboBox _screenPicker = new();
    private readonly TextBox _screenName = new();
    private readonly TextBox _screenListItemType = new();
    private readonly TextBox _screenEmulatorFile = new();
    private readonly TextBox _screenGameCategoryFile = new();
    private readonly TextBox _screenBackgroundColor = new();
    private readonly CheckBox _showEditorBackground = new() { Content = "Show Background", IsChecked = true };
    private readonly TextBlock _backgroundInfo = new();
    private readonly ComboBox _newObjectType = new();
    private readonly ListBox _objectList = new();
    private readonly StackPanel _propertyPanel = new() { Spacing = 8 };
    private string _nudgeAmountText = "64";
    private TextBox? _layoutX;
    private TextBox? _layoutY;
    private TextBox? _layoutWidth;
    private TextBox? _layoutHeight;
    private bool _refreshingLayoutFields;
    private readonly Border _previewStage = new()
    {
        Width = 400,
        Height = 300,
        Background = Brushes.Black,
        BorderBrush = Brushes.DimGray,
        BorderThickness = new Thickness(1)
    };
    private Skin _skin = new();
    private XDocument _document = new();
    private int _selectedScreenIndex;
    private UIObject? _selectedObject;
    private LargeSkinEditorWindow? _largeEditorWindow;
    private UIObject? _dragObject;
    private Point _dragStart;
    private Khameleon.LibCore.Primitives.KHRect _dragStartRect;
    private EditorDragMode _dragMode;
    private bool _dragChanged;
    private bool _refreshingSkinFields;
    private bool _refreshingScreenFields;
    private bool _dirty;
    private bool _allowClose;
    private bool _closePromptOpen;
    private bool _loadingSkin;
    private bool _settingSourceText;
    private bool _sourceEditedManually;
    private bool _modelEditedSinceSourceChange;
    private bool _selectingObject;
    private bool _refreshingObjectList;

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

    public SkinEditorWindow(KonfigState state, string fileName)
    {
        _state = state;
        _previewAssets = new SkinEditorPreviewAssetService(state);
        Title = "Skin Editor";
        Width = 1320;
        Height = 760;
        MinWidth = 1060;
        MinHeight = 560;
        Background = Brushes.WhiteSmoke;
        BuildUi();
        _fileName.TextChanged += (_, _) => MarkDirty();
        _source.TextChanged += (_, _) =>
        {
            if (!_settingSourceText)
            {
                _sourceEditedManually = true;
                MarkDirty();
            }
        };
        LoadSkin(fileName);
        Closed += (_, _) =>
        {
            _largeEditorWindow?.Close();
            _previewAssets.Dispose();
        };
    }

    private void BuildUi()
    {
        DockPanel shell = new()
        {
            Margin = new Thickness(14)
        };
        Content = shell;
        UpdatePreviewStageSize();

        WrapPanel header = new()
        {
            ItemSpacing = 8,
            LineSpacing = 8,
            Margin = new Thickness(0, 0, 0, 10)
        };
        header.Children.Add(new TextBlock
        {
            Text = "Skin Editor",
            FontSize = 22,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64)),
            VerticalAlignment = VerticalAlignment.Center
        });
        _fileName.Width = 240;
        header.Children.Add(_fileName);
        header.Children.Add(Button("Reload", () => LoadSkin(_fileName.Text ?? string.Empty)));
        header.Children.Add(Button("Save", SaveSkinSource));
        header.Children.Add(Button("Apply Source", ApplySourceToEditor));
        header.Children.Add(Button("Edit Source", EditWholeSource));
        header.Children.Add(Button("Shader Files...", EditShaderFilesSource));
        header.Children.Add(Button("Shader Definitions...", () => EditExternalXmlFile(
            "Shader Definition",
            _state.ShaderDirectory,
            "shaderdefinitions",
            "Shaders")));
        header.Children.Add(Button("Animation Files...", EditAnimationFilesSource));
        header.Children.Add(Button("Animation Definitions...", () => EditExternalXmlFile(
            "Animation Definition",
            _state.AnimationDirectory,
            "animationdefinitions",
            "AnimationFile",
            ReloadAnimationLibrary)));
        header.Children.Add(Button("Sound Maps...", () => EditExternalXmlFile(
            "Sound Map",
            Path.Combine(_state.AppRoot, "soundmaps"),
            "soundmaps",
            "SoundMap")));
        header.Children.Add(Button("Update Source", UpdateSourceFromProperties));
        header.Children.Add(Button("Save Copy As...", SaveCopyAs));
        header.Children.Add(Button("Show Preview", ShowPreview));
        header.Children.Add(Button("Stop Preview", StopPreview));
        header.Children.Add(Button("Set Default", () =>
        {
            _state.Config.SkinFile = NormalizeSkinName(_fileName.Text ?? string.Empty);
            _state.SaveConfig();
            _status.Text = "Default skin updated.";
        }));
        DockPanel.SetDock(header, Dock.Top);
        shell.Children.Add(header);

        _summary.Margin = new Thickness(0, 0, 0, 8);
        _summary.Foreground = Brushes.DimGray;
        DockPanel.SetDock(_summary, Dock.Top);
        shell.Children.Add(_summary);

        _status.Margin = new Thickness(0, 8, 0, 0);
        _status.Foreground = new SolidColorBrush(Color.FromRgb(74, 85, 104));
        DockPanel.SetDock(_status, Dock.Bottom);
        shell.Children.Add(_status);

        TabControl tabs = new();
        tabs.Items.Add(new TabItem { Header = "Visual Editor", Content = BuildVisualEditor() });
        tabs.Items.Add(new TabItem { Header = "Source", Content = BuildSourceEditor() });
        shell.Children.Add(tabs);
    }

    private Control BuildVisualEditor()
    {
        Grid grid = new()
        {
            ColumnDefinitions = new ColumnDefinitions("300,*,440"),
            ColumnSpacing = 12
        };

        StackPanel left = new()
        {
            Spacing = 8
        };
        StackPanel skinFields = new()
        {
            Spacing = 8
        };
        skinFields.Children.Add(Field("Version", _skinVersion));
        skinFields.Children.Add(Field("Sound Map File", _soundMapFile));
        skinFields.Children.Add(Field("Current Screen Index", _currentScreenIndex));
        left.Children.Add(EditorCard("Skin", skinFields));

        StackPanel catalogFields = new()
        {
            Spacing = 8
        };
        catalogFields.Children.Add(FieldWithButton("Emulators", _skinEmulators, "Manage...", EditSkinEmulators));
        catalogFields.Children.Add(FieldWithButton("Game Categories", _skinGameCategories, "Manage...", EditSkinGameCategories));
        left.Children.Add(EditorCard("Skin Emulator / Category Selection", catalogFields));
        _skinVersion.TextChanged += (_, _) => ApplySkinFields();
        _soundMapFile.TextChanged += (_, _) => ApplySkinFields();
        _skinEmulators.TextChanged += (_, _) => ApplySkinFields();
        _skinGameCategories.TextChanged += (_, _) => ApplySkinFields();
        _currentScreenIndex.TextChanged += (_, _) => ApplySkinFields();

        StackPanel screenFields = new()
        {
            Spacing = 8
        };
        _screenPicker.SelectionChanged += (_, _) =>
        {
            if (_screenPicker.SelectedIndex >= 0)
            {
                _selectedScreenIndex = _screenPicker.SelectedIndex;
                SelectObject(null);
                RefreshObjectList();
                RefreshPreview();
            }
        };
        screenFields.Children.Add(_screenPicker);
        WrapPanel screenButtons = new()
        {
            ItemSpacing = 6,
            LineSpacing = 4
        };
        screenButtons.Children.Add(Button("Add", AddScreen));
        screenButtons.Children.Add(Button("Duplicate", DuplicateScreen));
        screenButtons.Children.Add(Button("Remove", RemoveScreen));
        screenFields.Children.Add(screenButtons);
        WrapPanel screenOrderButtons = new()
        {
            ItemSpacing = 6,
            LineSpacing = 4
        };
        screenOrderButtons.Children.Add(Button("Up", () => MoveSelectedScreen(-1)));
        screenOrderButtons.Children.Add(Button("Down", () => MoveSelectedScreen(1)));
        screenOrderButtons.Children.Add(Button("Add Source...", AddScreenFromSource));
        screenOrderButtons.Children.Add(Button("Source...", EditSelectedScreenSource));
        screenFields.Children.Add(screenOrderButtons);
        screenFields.Children.Add(Field("Screen Name", _screenName));
        screenFields.Children.Add(Field("List Item Type", _screenListItemType));
        screenFields.Children.Add(FieldWithButtons("Screen Emulator", _screenEmulatorFile,
        [
            ("Select...", () => PickInto("Screen Emulator", "emulators", _screenEmulatorFile, Path.GetFileName)),
            ("Clear", () => _screenEmulatorFile.Text = string.Empty)
        ]));
        screenFields.Children.Add(FieldWithButtons("Screen Category", _screenGameCategoryFile,
        [
            ("Select...", () => PickInto("Screen Category", "categories", _screenGameCategoryFile, Path.GetFileName)),
            ("Clear", () => _screenGameCategoryFile.Text = string.Empty)
        ]));
        screenFields.Children.Add(Field("Background ARGB", _screenBackgroundColor));
        _showEditorBackground.PropertyChanged += (_, args) =>
        {
            if (args.Property == CheckBox.IsCheckedProperty)
            {
                RefreshPreview();
            }
        };
        screenFields.Children.Add(_showEditorBackground);
        _backgroundInfo.Foreground = Brushes.DimGray;
        _backgroundInfo.TextWrapping = TextWrapping.Wrap;
        screenFields.Children.Add(_backgroundInfo);
        _screenName.TextChanged += (_, _) => ApplyScreenFields();
        _screenListItemType.TextChanged += (_, _) => ApplyScreenFields();
        _screenEmulatorFile.TextChanged += (_, _) => ApplyScreenFields();
        _screenGameCategoryFile.TextChanged += (_, _) => ApplyScreenFields();
        _screenBackgroundColor.TextChanged += (_, _) => ApplyScreenFields();

        left.Children.Add(EditorCard("Screens", screenFields));

        StackPanel objectFields = new()
        {
            Spacing = 8
        };
        _newObjectType.ItemsSource = ObjectTypes;
        _newObjectType.SelectedIndex = 0;
        objectFields.Children.Add(_newObjectType);
        WrapPanel objectButtons = new()
        {
            ItemSpacing = 6,
            LineSpacing = 4
        };
        objectButtons.Children.Add(Button("Add", AddObject));
        objectButtons.Children.Add(Button("Add Source...", AddObjectFromSource));
        objectButtons.Children.Add(Button("Duplicate", DuplicateObject));
        objectButtons.Children.Add(Button("Remove", RemoveObject));
        objectFields.Children.Add(objectButtons);
        _objectList.SelectionChanged += (_, _) =>
        {
            if (!_refreshingObjectList)
            {
                SelectObject(_objectList.SelectedItem as UIObject);
            }
        };
        _objectList.MinHeight = 180;
        objectFields.Children.Add(_objectList);
        left.Children.Add(EditorCard("Objects", objectFields));
        ScrollViewer leftScroller = new()
        {
            Content = left,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Visible,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
        };
        grid.Children.Add(leftScroller);

        StackPanel center = new()
        {
            Spacing = 8
        };
        StackPanel previewHeader = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8
        };
        previewHeader.Children.Add(new TextBlock { Text = "Preview", FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        previewHeader.Children.Add(Button("Pop Out", OpenLargeEditor));
        center.Children.Add(previewHeader);
        center.Children.Add(_previewStage);
        center.Children.Add(new TextBlock
        {
            Text = "Drag objects to move them. Drag an edge or corner to resize.",
            Foreground = Brushes.DimGray,
            TextWrapping = TextWrapping.Wrap
        });
        Grid.SetColumn(center, 1);
        grid.Children.Add(center);

        ScrollViewer properties = new()
        {
            Content = _propertyPanel,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
        };
        Control propertyCard = EditorCard("Object Properties", properties);
        Grid.SetColumn(propertyCard, 2);
        grid.Children.Add(propertyCard);
        return grid;
    }

    private Control BuildSourceEditor()
    {
        return new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(190, 203, 216)),
            BorderThickness = new Thickness(1),
            Background = Brushes.White,
            Child = _source
        };
    }

    private void LoadSkin(string fileName)
    {
        _loadingSkin = true;
        string normalized = NormalizeSkinName(fileName);
        _fileName.Text = normalized;
        if (_state.TryLoadSkinDocument(normalized, out Skin skin, out XDocument document, out string content, out string error))
        {
            _skin = skin;
            _document = document;
            SetSourceText(content);
            _summary.Text = BuildSummary(skin);
            _status.Text = $"Loaded {normalized}";
            _selectedScreenIndex = 0;
            _selectedObject = null;
            RefreshScreenList();
        }
        else
        {
            if (!File.Exists(Path.Combine(_state.SkinDirectory, normalized)))
            {
                _skin = CreateDefaultSkin(normalized);
                _document = CreateDefaultSkinDocument(_skin);
                SetSourceText(FormatDocument(_document));
                _summary.Text = BuildSummary(_skin);
                _status.Text = $"Created editable skin template for {normalized}.";
            }
            else
            {
                _skin = new Skin();
                _document = new XDocument();
                SetSourceText(string.Empty);
                _summary.Text = "No parsed skin.";
                _status.Text = error;
            }

            _selectedObject = null;
            RefreshScreenList();
        }

        _loadingSkin = false;
        MarkClean();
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

    private void SetSourceText(string? content)
    {
        _settingSourceText = true;
        try
        {
            _source.Text = content ?? string.Empty;
        }
        finally
        {
            _settingSourceText = false;
        }

        _sourceEditedManually = false;
        _modelEditedSinceSourceChange = false;
    }

    private void MarkDirty()
    {
        if (!_loadingSkin)
        {
            _dirty = true;
        }
    }

    private void MarkClean()
    {
        _dirty = false;
        _sourceEditedManually = false;
        _modelEditedSinceSourceChange = false;
    }

    private void MarkModelDirty()
    {
        _modelEditedSinceSourceChange = true;
        _sourceEditedManually = false;
        MarkDirty();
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
            NormalizeSkinName(_fileName.Text ?? string.Empty),
            () =>
            {
                bool saved = _sourceEditedManually && !_modelEditedSinceSourceChange
                    ? TrySaveSkinSource()
                    : TrySaveSkinProperties();
                if (saved)
                {
                    CloseAfterPrompt();
                }
            },
            CloseAfterPrompt);
        prompt.Closed += (_, _) => _closePromptOpen = false;
        prompt.Show(this);
    }

    private void SaveCopyAs()
    {
        string defaultName = BuildDefaultCopyFileName(_fileName.Text ?? string.Empty);
        PromptTextWindow prompt = new("Save Copy As", "Skin file name", defaultName, fileName =>
        {
            string normalized = NormalizeSkinName(fileName);
            if (_state.TrySaveSkinDocument(normalized, _skin, _document, out Skin savedSkin, out XDocument savedDocument, out string savedContent, out string error))
            {
                _skin = savedSkin;
                _document = savedDocument;
                SetSourceText(savedContent);
                _fileName.Text = normalized;
                _summary.Text = BuildSummary(savedSkin);
                _status.Text = $"Saved {normalized}";
                RefreshScreenList();
                MarkClean();
            }
            else
            {
                _status.Text = error;
            }
        });
        prompt.Show(this);
    }

    private void SaveSkinSource()
        => TrySaveSkinSource();

    private bool TrySaveSkinSource()
    {
        if (!_sourceEditedManually || _modelEditedSinceSourceChange)
        {
            return TrySaveSkinProperties();
        }

        string normalized = NormalizeSkinName(_fileName.Text ?? string.Empty);
        if (_state.TrySaveSkin(normalized, _source.Text ?? string.Empty, out Skin skin, out string savedContent, out string error))
        {
            _skin = skin;
            SetSourceText(savedContent);
            _summary.Text = BuildSummary(skin);
            _fileName.Text = normalized;
            LoadSkin(normalized);
            _status.Text = $"Saved {normalized}";
            MarkClean();
            return true;
        }

        _status.Text = error;
        return false;
    }

    private bool TrySaveSkinProperties()
    {
        string normalized = NormalizeSkinName(_fileName.Text ?? string.Empty);
        if (_state.TrySaveSkinDocument(normalized, _skin, _document, out Skin savedSkin, out XDocument savedDocument, out string savedContent, out string error))
        {
            _skin = savedSkin;
            _document = savedDocument;
            SetSourceText(savedContent);
            _summary.Text = BuildSummary(savedSkin);
            _fileName.Text = normalized;
            _status.Text = $"Saved {normalized}";
            RefreshScreenList();
            MarkClean();
            return true;
        }

        _status.Text = error;
        return false;
    }

    private void ApplySourceToEditor()
    {
        string? error = ApplyWholeSource(_source.Text ?? string.Empty);
        if (!string.IsNullOrWhiteSpace(error))
        {
            _status.Text = error;
        }
    }

    private void EditWholeSource()
    {
        SkinElementSourceWindow window = new(
            $"Skin Source - {NormalizeSkinName(_fileName.Text ?? string.Empty)}",
            "Skin Source",
            _source.Text ?? string.Empty,
            ApplyWholeSource);
        window.Show(this);
    }

    private void EditShaderFilesSource()
    {
        if (_state.TryRenderSkinDocument(_skin, _document, out XDocument renderedDocument, out string renderedContent, out _))
        {
            _document = renderedDocument;
            SetSourceText(renderedContent);
        }

        XElement shaderFilesElement = EnsureShaderFilesElement(_document);
        SkinElementSourceWindow window = new(
            $"Shader Files - {NormalizeSkinName(_fileName.Text ?? string.Empty)}",
            "Shader Files",
            shaderFilesElement.ToString(SaveOptions.DisableFormatting),
            ApplyShaderFilesSource);
        window.Show(this);
    }

    private void EditAnimationFilesSource()
    {
        XDocument document = RenderCurrentDocumentOrClone();
        _document = document;
        SetSourceText(FormatDocument(document));

        XElement animationFilesElement = EnsureAnimationFilesElement(_document);
        SkinElementSourceWindow window = new(
            $"Animation Files - {NormalizeSkinName(_fileName.Text ?? string.Empty)}",
            "Animation Files",
            animationFilesElement.ToString(SaveOptions.DisableFormatting),
            ApplyAnimationFilesSource);
        window.Show(this);
    }

    private string? ApplyAnimationFilesSource(string rawXml)
    {
        XElement replacement;
        try
        {
            replacement = string.IsNullOrWhiteSpace(rawXml)
                ? new XElement("AnimationFiles")
                : XElement.Parse(rawXml, LoadOptions.PreserveWhitespace);
        }
        catch (Exception ex)
        {
            return $"AnimationFiles XML could not be parsed: {ex.Message}";
        }

        if (!IsXmlElement(replacement, "AnimationFiles"))
        {
            return "Animation file XML must have an AnimationFiles root element.";
        }

        XDocument updatedDocument = new(_document);
        XElement existing = EnsureAnimationFilesElement(updatedDocument);
        existing.ReplaceWith(replacement);
        string updatedContent = FormatDocument(updatedDocument);
        if (!_state.TryParseSkinContent(updatedContent, out Skin parsedSkin, out XDocument parsedDocument, out string normalizedContent, out string error))
        {
            return error;
        }

        _skin = parsedSkin;
        _document = parsedDocument;
        SetSourceText(normalizedContent);
        _summary.Text = BuildSummary(parsedSkin);
        RefreshScreenList();
        _status.Text = "Animation files updated.";
        MarkDirty();
        return null;
    }

    private string? ApplyShaderFilesSource(string rawXml)
    {
        XElement replacement;
        try
        {
            replacement = string.IsNullOrWhiteSpace(rawXml)
                ? new XElement("ShaderFiles")
                : XElement.Parse(rawXml, LoadOptions.PreserveWhitespace);
        }
        catch (Exception ex)
        {
            return $"ShaderFiles XML could not be parsed: {ex.Message}";
        }

        if (!IsXmlElement(replacement, "ShaderFiles"))
        {
            return "Shader file XML must have a ShaderFiles root element.";
        }

        XDocument updatedDocument = new(_document);
        XElement existing = EnsureShaderFilesElement(updatedDocument);
        existing.ReplaceWith(replacement);
        string updatedContent = FormatDocument(updatedDocument);
        if (!_state.TryParseSkinContent(updatedContent, out Skin parsedSkin, out XDocument parsedDocument, out string normalizedContent, out string error))
        {
            return error;
        }

        _skin = parsedSkin;
        _document = parsedDocument;
        SetSourceText(normalizedContent);
        _summary.Text = BuildSummary(parsedSkin);
        RefreshScreenList();
        _status.Text = "Shader files updated.";
        MarkDirty();
        return null;
    }

    private void EditExternalXmlFile(
        string label,
        string directory,
        string scope,
        string expectedRootName,
        Action? saved = null)
    {
        IReadOnlyList<string> files = _state.GetFiles(scope);
        if (files.Count == 0)
        {
            _status.Text = $"No {label.ToLowerInvariant()} files were found in {directory}.";
            return;
        }

        OptionPickerWindow picker = new($"Edit {label}", files, string.Empty, fileName =>
        {
            if (!TryResolveScopedEditorPath(directory, fileName, out string path))
            {
                _status.Text = $"{label} path is outside {directory}.";
                return;
            }

            string source;
            try
            {
                source = File.ReadAllText(path);
            }
            catch (Exception ex)
            {
                _status.Text = $"Could not read {Path.GetFileName(path)}: {ex.Message}";
                return;
            }

            SkinElementSourceWindow window = new(
                $"{label} Source - {Path.GetFileName(path)}",
                $"{label} Source - {Path.GetFileName(path)}",
                source,
                rawXml => SaveExternalXmlFile(label, path, expectedRootName, rawXml, saved));
            window.Show(this);
        });
        picker.Show(this);
    }

    private string? SaveExternalXmlFile(
        string label,
        string path,
        string expectedRootName,
        string rawXml,
        Action? saved)
    {
        XDocument document;
        try
        {
            document = XDocument.Parse(rawXml, LoadOptions.PreserveWhitespace);
        }
        catch (Exception ex)
        {
            return $"{label} XML could not be parsed: {ex.Message}";
        }

        if (document.Root is null || !IsXmlElement(document.Root, expectedRootName))
        {
            return $"{label} XML must have a {expectedRootName} root element.";
        }

        try
        {
            File.WriteAllText(path, rawXml);
            saved?.Invoke();
            _status.Text = $"Saved {Path.GetFileName(path)}.";
            return null;
        }
        catch (Exception ex)
        {
            return $"Could not save {Path.GetFileName(path)}: {ex.Message}";
        }
    }

    private static bool TryResolveScopedEditorPath(string directory, string relativePath, out string path)
    {
        string root = Path.GetFullPath(directory);
        path = Path.GetFullPath(Path.Combine(root, relativePath));
        string prefix = root.EndsWith(Path.DirectorySeparatorChar)
            ? root
            : root + Path.DirectorySeparatorChar;
        return path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    private string? ApplyWholeSource(string rawSource)
    {
        int selectedScreenIndex = _selectedScreenIndex;
        string selectedObjectName = _selectedObject?.Name ?? string.Empty;
        string selectedObjectType = _selectedObject?.GetType().Name ?? string.Empty;
        if (!_state.TryParseSkinContent(rawSource, out Skin parsedSkin, out XDocument parsedDocument, out string normalizedContent, out string error))
        {
            return error;
        }

        _skin = parsedSkin;
        _document = parsedDocument;
        SetSourceText(normalizedContent);
        _summary.Text = BuildSummary(parsedSkin);
        _selectedScreenIndex = Math.Clamp(selectedScreenIndex, 0, Math.Max(0, _skin.Screens.Count - 1));
        _selectedObject = null;
        RefreshScreenList();

        UIObject? reselected = SelectedScreenObjects().FirstOrDefault(obj =>
            string.Equals(obj.Name, selectedObjectName, StringComparison.OrdinalIgnoreCase)
            && string.Equals(obj.GetType().Name, selectedObjectType, StringComparison.OrdinalIgnoreCase));
        SelectObject(reselected);
        _objectList.SelectedItem = reselected;
        _status.Text = "Source applied to editor.";
        MarkDirty();
        return null;
    }

    private void UpdateSourceFromProperties()
    {
        if (_state.TryRenderSkinDocument(_skin, _document, out XDocument renderedDocument, out string renderedContent, out string error))
        {
            _document = renderedDocument;
            SetSourceText(renderedContent);
            _summary.Text = BuildSummary(_skin);
            _status.Text = "Source updated from property values.";
        }
        else
        {
            _status.Text = error;
        }
    }

    private void ShowPreview()
    {
        if (_state.TryRenderSkinDocument(_skin, _document, out XDocument renderedDocument, out string renderedContent, out string error))
        {
            _document = renderedDocument;
            SetSourceText(renderedContent);
        }
        else
        {
            renderedContent = _source.Text ?? string.Empty;
            if (string.IsNullOrWhiteSpace(renderedContent))
            {
                _status.Text = error;
                return;
            }
        }

        SkinPreviewProcessService preview = new(_state);
        _status.Text = preview.LaunchOrRefresh(_fileName.Text ?? string.Empty, renderedContent, out string message)
            ? message
            : message;
    }

    private void StopPreview()
    {
        SkinPreviewProcessService preview = new(_state);
        _status.Text = preview.Stop();
    }

    private void OpenLargeEditor()
    {
        if (_largeEditorWindow is not null)
        {
            _largeEditorWindow.Activate();
            return;
        }

        _largeEditorWindow = new LargeSkinEditorWindow(
            () => SelectedScreen(),
            () => _skin,
            () => _selectedObject,
            () => _state.EditorCanvasWidth,
            () => _state.EditorCanvasHeight,
            obj =>
            {
                _objectList.SelectedItem = obj;
                SelectObject(obj);
            },
            () =>
            {
                RefreshProperties();
                RefreshPreview();
                MarkModelDirty();
            },
            _previewAssets);
        _largeEditorWindow.Closed += (_, _) => _largeEditorWindow = null;
        _largeEditorWindow.Show(this);
        _status.Text = "Large editor opened.";
    }

    private void RefreshScreenList()
    {
        RefreshSkinFields();
        _screenPicker.Items.Clear();
        for (int i = 0; i < _skin.Screens.Count; i++)
        {
            string name = string.IsNullOrWhiteSpace(_skin.Screens[i].Name) ? $"Screen {i + 1}" : _skin.Screens[i].Name;
            _screenPicker.Items.Add(name);
        }

        if (_skin.Screens.Count > 0)
        {
            _selectedScreenIndex = Math.Clamp(_selectedScreenIndex, 0, _skin.Screens.Count - 1);
            _screenPicker.SelectedIndex = _selectedScreenIndex;
        }

        RefreshScreenFields();
        RefreshObjectList();
        RefreshPreview();
    }

    private void RefreshSkinFields()
    {
        _refreshingSkinFields = true;
        try
        {
            _skinVersion.Text = _skin.Version.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _soundMapFile.Text = _skin.SoundMapFile;
            _skinEmulators.Text = string.Join(Environment.NewLine, _skin.Emulators);
            _skinGameCategories.Text = string.Join(Environment.NewLine, _skin.GameCategories);
            _currentScreenIndex.Text = _skin.CurrentScreenIndexExplicitlySet
                ? _skin.CurrentScreenIndex.ToString(System.Globalization.CultureInfo.InvariantCulture)
                : string.Empty;
        }
        finally
        {
            _refreshingSkinFields = false;
        }
    }

    private void ApplySkinFields()
    {
        if (_refreshingSkinFields)
        {
            return;
        }

        if (int.TryParse(_skinVersion.Text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int version))
        {
            _skin.Version = Math.Max(0, version);
        }

        _skin.SoundMapFile = _soundMapFile.Text?.Trim() ?? string.Empty;
        ReplaceCatalogList(_skin.Emulators, _skinEmulators.Text, ".emu");
        ReplaceCatalogList(_skin.GameCategories, _skinGameCategories.Text, ".kat");
        if (int.TryParse(_currentScreenIndex.Text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int screenIndex))
        {
            _skin.CurrentScreenIndex = Math.Max(0, screenIndex);
            _skin.CurrentScreenIndexExplicitlySet = true;
        }
        else if (string.IsNullOrWhiteSpace(_currentScreenIndex.Text))
        {
            _skin.CurrentScreenIndexExplicitlySet = false;
        }

        _summary.Text = BuildSummary(_skin);
        MarkDirty();
    }

    private void RefreshScreenFields()
    {
        _refreshingScreenFields = true;
        try
        {
            SkinScreen? screen = SelectedScreen();
            _screenName.Text = screen?.Name ?? string.Empty;
            _screenListItemType.Text = screen?.ListItemType ?? string.Empty;
            _screenEmulatorFile.Text = screen?.EmulatorFile ?? string.Empty;
            _screenGameCategoryFile.Text = screen?.GameCategoryFile ?? string.Empty;
            _screenBackgroundColor.Text = screen is null ? string.Empty : FormatColor(screen.BackgroundColor);
            RefreshBackgroundInfo();
        }
        finally
        {
            _refreshingScreenFields = false;
        }
    }

    private void ApplyScreenFields()
    {
        if (_refreshingScreenFields)
        {
            return;
        }

        SkinScreen? screen = SelectedScreen();
        if (screen is null)
        {
            return;
        }

        screen.Name = _screenName.Text?.Trim() ?? string.Empty;
        screen.ListItemType = string.IsNullOrWhiteSpace(_screenListItemType.Text) ? "GameList" : _screenListItemType.Text.Trim();
        screen.EmulatorFile = NormalizeFileName(_screenEmulatorFile.Text, ".emu");
        screen.GameCategoryFile = NormalizeFileName(_screenGameCategoryFile.Text, ".kat");
        if (TryParseColor(_screenBackgroundColor.Text, out KHColor color))
        {
            screen.BackgroundColor = color;
        }

        RefreshScreenListLabelsOnly();
        RefreshBackgroundInfo();
        RefreshPreview();
        MarkDirty();
    }

    private void RefreshBackgroundInfo()
    {
        SkinScreen? screen = SelectedScreen();
        if (screen is null)
        {
            _backgroundInfo.Text = "No screen selected.";
            return;
        }

        string backgroundObject = screen.BackgroundObject is null
            ? "(none)"
            : GetObjectLabel(screen.BackgroundObject);
        _backgroundInfo.Text =
            $"Background: {FormatColor(screen.BackgroundColor)}{Environment.NewLine}" +
            $"Emulator: {DisplayOptional(screen.EmulatorFile)}{Environment.NewLine}" +
            $"Category: {DisplayOptional(screen.GameCategoryFile)}{Environment.NewLine}" +
            $"Object: {backgroundObject}";
    }

    private void RefreshScreenListLabelsOnly()
    {
        int selectedIndex = _selectedScreenIndex;
        _screenPicker.Items.Clear();
        for (int i = 0; i < _skin.Screens.Count; i++)
        {
            string name = string.IsNullOrWhiteSpace(_skin.Screens[i].Name) ? $"Screen {i + 1}" : _skin.Screens[i].Name;
            _screenPicker.Items.Add(name);
        }

        if (_skin.Screens.Count > 0)
        {
            _selectedScreenIndex = Math.Clamp(selectedIndex, 0, _skin.Screens.Count - 1);
            _screenPicker.SelectedIndex = _selectedScreenIndex;
        }
    }

    private void RefreshObjectList()
    {
        _refreshingObjectList = true;
        try
        {
            _objectList.SelectedItem = null;
            _objectList.Items.Clear();
            foreach (UIObject obj in SelectedScreenObjects())
            {
                _objectList.Items.Add(obj);
            }

            if (_selectedObject is not null && _objectList.Items.Contains(_selectedObject))
            {
                _objectList.SelectedItem = _selectedObject;
            }
        }
        finally
        {
            _refreshingObjectList = false;
        }
    }

    private IEnumerable<UIObject> SelectedScreenObjects()
    {
        if (_selectedScreenIndex < 0 || _selectedScreenIndex >= _skin.Screens.Count)
        {
            yield break;
        }

        SkinScreen screen = _skin.Screens[_selectedScreenIndex];
        if (screen.BackgroundObject is not null)
        {
            yield return screen.BackgroundObject;
        }

        foreach (UIObject obj in screen.Objects)
        {
            yield return obj;
        }
    }

    private SkinScreen? SelectedScreen()
        => _selectedScreenIndex >= 0 && _selectedScreenIndex < _skin.Screens.Count
            ? _skin.Screens[_selectedScreenIndex]
            : null;

    private void AddScreen()
    {
        SkinScreen screen = new()
        {
            Name = $"Screen {_skin.Screens.Count + 1}",
            ListItemType = "GameList",
            BackgroundColor = KHColor.Black
        };
        _skin.Screens.Add(screen);
        _selectedScreenIndex = _skin.Screens.Count - 1;
        _selectedObject = null;
        RefreshScreenList();
        _status.Text = "Screen added.";
        MarkDirty();
    }

    private void AddScreenFromSource()
    {
        XElement template = new(
            "Screen",
            new XElement("Name", $"Screen {_skin.Screens.Count + 1}"),
            new XElement("ListItemType", "GameList"),
            new XElement("BackgroundColor", FormatColor(KHColor.Black)),
            new XElement("UIObjects"));

        SkinElementSourceWindow window = new(
            $"Add Screen - {NormalizeSkinName(_fileName.Text ?? string.Empty)}",
            "New Screen Source",
            template.ToString(SaveOptions.DisableFormatting),
            ApplyNewScreenSource);
        window.Show(this);
    }

    private string? ApplyNewScreenSource(string rawXml)
    {
        if (string.IsNullOrWhiteSpace(rawXml))
        {
            return "Screen XML is empty.";
        }

        XElement replacement;
        try
        {
            replacement = XElement.Parse(rawXml, LoadOptions.PreserveWhitespace);
        }
        catch (Exception ex)
        {
            return $"Screen XML could not be parsed: {ex.Message}";
        }

        if (!IsXmlElement(replacement, "Screen"))
        {
            return "Screen XML must have a Screen root element.";
        }

        XDocument updatedDocument = RenderCurrentDocumentOrClone();
        XElement screenList = EnsureScreenListElement(updatedDocument);
        screenList.Add(replacement);
        string updatedContent = FormatDocument(updatedDocument);
        if (!_state.TryParseSkinContent(updatedContent, out Skin parsedSkin, out XDocument parsedDocument, out string normalizedContent, out string error))
        {
            return error;
        }

        _skin = parsedSkin;
        _document = parsedDocument;
        SetSourceText(normalizedContent);
        _summary.Text = BuildSummary(parsedSkin);
        _selectedScreenIndex = Math.Max(0, _skin.Screens.Count - 1);
        _selectedObject = null;
        RefreshScreenList();
        _status.Text = "Screen XML added.";
        MarkDirty();
        return null;
    }

    private void RemoveScreen()
    {
        if (_skin.Screens.Count == 0 || _selectedScreenIndex < 0 || _selectedScreenIndex >= _skin.Screens.Count)
        {
            return;
        }

        if (_skin.Screens.Count == 1)
        {
            _status.Text = "A skin must contain at least one screen.";
            return;
        }

        int removeIndex = _selectedScreenIndex;
        new ConfirmWindow("Remove Screen", $"Remove {GetScreenName(_skin.Screens[removeIndex], removeIndex)}?", () =>
        {
            _skin.Screens.RemoveAt(removeIndex);
            _selectedScreenIndex = Math.Clamp(removeIndex, 0, _skin.Screens.Count - 1);
            _selectedObject = null;
            RefreshScreenList();
            _status.Text = "Screen removed.";
            MarkDirty();
        }).Show(this);
    }

    private void DuplicateScreen()
    {
        SkinScreen? screen = SelectedScreen();
        if (screen is null)
        {
            return;
        }

        SkinScreen duplicate = CloneScreen(screen);
        duplicate.Name = BuildDuplicateName(GetScreenName(screen, _selectedScreenIndex));
        _skin.Screens.Insert(_selectedScreenIndex + 1, duplicate);
        _selectedScreenIndex++;
        _selectedObject = null;
        RefreshScreenList();
        _status.Text = "Screen duplicated.";
        MarkDirty();
    }

    private void MoveSelectedScreen(int delta)
    {
        if (_skin.Screens.Count <= 1 || _selectedScreenIndex < 0 || _selectedScreenIndex >= _skin.Screens.Count)
        {
            return;
        }

        int targetIndex = Math.Clamp(_selectedScreenIndex + delta, 0, _skin.Screens.Count - 1);
        if (targetIndex == _selectedScreenIndex)
        {
            return;
        }

        SkinScreen screen = _skin.Screens[_selectedScreenIndex];
        _skin.Screens.RemoveAt(_selectedScreenIndex);
        _skin.Screens.Insert(targetIndex, screen);
        _selectedScreenIndex = targetIndex;
        _selectedObject = null;
        RefreshScreenList();
        _status.Text = "Screen order updated.";
        MarkDirty();
    }

    private void EditSelectedScreenSource()
    {
        if (SelectedScreen() is null)
        {
            return;
        }

        if (_state.TryRenderSkinDocument(_skin, _document, out XDocument renderedDocument, out string renderedContent, out _))
        {
            _document = renderedDocument;
            SetSourceText(renderedContent);
        }

        XElement? sourceElement = FindSelectedScreenSourceElement(_document);
        if (sourceElement is null)
        {
            _status.Text = "Could not locate the selected screen in the skin source.";
            return;
        }

        SkinElementSourceWindow window = new(
            $"Screen Source - {GetScreenName(SelectedScreen()!, _selectedScreenIndex)}",
            "Screen Source",
            sourceElement.ToString(SaveOptions.DisableFormatting),
            ApplySelectedScreenSource);
        window.Show(this);
    }

    private string? ApplySelectedScreenSource(string rawXml)
    {
        if (string.IsNullOrWhiteSpace(rawXml))
        {
            return "Screen XML is empty.";
        }

        int selectedScreenIndex = _selectedScreenIndex;
        XElement replacement;
        try
        {
            replacement = XElement.Parse(rawXml, LoadOptions.PreserveWhitespace);
        }
        catch (Exception ex)
        {
            return $"Screen XML could not be parsed: {ex.Message}";
        }

        if (!IsXmlElement(replacement, "Screen"))
        {
            return "Screen XML must have a Screen root element.";
        }

        XDocument updatedDocument = new(_document);
        XElement? existing = FindSelectedScreenSourceElement(updatedDocument);
        if (existing is null)
        {
            return "Could not locate the selected screen in the skin source.";
        }

        existing.ReplaceWith(replacement);
        string updatedContent = FormatDocument(updatedDocument);
        if (!_state.TryParseSkinContent(updatedContent, out Skin parsedSkin, out XDocument parsedDocument, out string normalizedContent, out string error))
        {
            return error;
        }

        _skin = parsedSkin;
        _document = parsedDocument;
        SetSourceText(normalizedContent);
        _summary.Text = BuildSummary(parsedSkin);
        _selectedScreenIndex = Math.Clamp(selectedScreenIndex, 0, Math.Max(0, _skin.Screens.Count - 1));
        _selectedObject = null;
        RefreshScreenList();
        _status.Text = "Screen XML updated.";
        MarkDirty();
        return null;
    }

    private void AddObject()
    {
        SkinScreen? screen = SelectedScreen();
        if (screen is null)
        {
            return;
        }

        string typeName = _newObjectType.SelectedItem as string ?? nameof(UIImage);
        UIObject obj = CreateDefaultObject(typeName, screen.Objects.Count + 1);
        screen.Objects.Add(obj);
        SelectObject(obj);
        RefreshObjectList();
        RefreshPreview();
        _objectList.SelectedItem = obj;
        _status.Text = $"{typeName} added.";
        MarkDirty();
    }

    private void AddObjectFromSource()
    {
        if (SelectedScreen() is null)
        {
            return;
        }

        string typeName = _newObjectType.SelectedItem as string ?? nameof(UIImage);
        UIObject defaultObject = CreateDefaultObject(typeName, SelectedScreen()!.Objects.Count + 1);
        XElement template = new(
            "Element",
            new XElement("Type", ToSkinTypeName(defaultObject)),
            new XElement("Name", defaultObject.Name),
            new XElement("Center", "512,512,0"),
            new XElement("Size", "1600,900,0"),
            new XElement("Visible", true),
            new XElement("Selected", true));

        SkinElementSourceWindow window = new(
            $"Add Element - {GetScreenName(SelectedScreen()!, _selectedScreenIndex)}",
            "New Element Source",
            template.ToString(SaveOptions.DisableFormatting),
            ApplyNewObjectSource);
        window.Show(this);
    }

    private string? ApplyNewObjectSource(string rawXml)
    {
        if (SelectedScreen() is null)
        {
            return "No screen is selected.";
        }

        if (string.IsNullOrWhiteSpace(rawXml))
        {
            return "Element XML is empty.";
        }

        XElement replacement;
        try
        {
            replacement = XElement.Parse(rawXml, LoadOptions.PreserveWhitespace);
        }
        catch (Exception ex)
        {
            return $"Element XML could not be parsed: {ex.Message}";
        }

        if (!IsXmlElement(replacement, "Element") && !IsXmlElement(replacement, "Background"))
        {
            return "Element XML must have an Element or Background root element.";
        }

        int selectedScreenIndex = _selectedScreenIndex;
        XDocument updatedDocument = RenderCurrentDocumentOrClone();
        XElement? screenElement = FindSelectedScreenSourceElement(updatedDocument);
        if (screenElement is null)
        {
            return "Could not locate the selected screen in the skin source.";
        }

        bool addAsBackground = IsXmlElement(replacement, "Background");
        if (addAsBackground)
        {
            FindXmlChild(screenElement, "Background")?.Remove();
            XElement? uiObjects = FindXmlChild(screenElement, "UIObjects");
            if (uiObjects is not null)
            {
                uiObjects.AddBeforeSelf(replacement);
            }
            else
            {
                screenElement.Add(replacement);
            }
        }
        else
        {
            XElement uiObjects = EnsureUIObjectsElement(screenElement);
            uiObjects.Add(replacement);
        }

        string updatedContent = FormatDocument(updatedDocument);
        if (!_state.TryParseSkinContent(updatedContent, out Skin parsedSkin, out XDocument parsedDocument, out string normalizedContent, out string error))
        {
            return error;
        }

        _skin = parsedSkin;
        _document = parsedDocument;
        SetSourceText(normalizedContent);
        _summary.Text = BuildSummary(parsedSkin);
        _selectedScreenIndex = Math.Clamp(selectedScreenIndex, 0, Math.Max(0, _skin.Screens.Count - 1));
        RefreshScreenList();

        SkinScreen? selectedScreen = SelectedScreen();
        UIObject? added = addAsBackground
            ? selectedScreen?.BackgroundObject
            : selectedScreen?.Objects.LastOrDefault();
        SelectObject(added);
        _objectList.SelectedItem = added;
        RefreshObjectList();
        RefreshPreview();
        _status.Text = "Element XML added.";
        MarkDirty();
        return null;
    }

    private void DuplicateObject()
    {
        SkinScreen? screen = SelectedScreen();
        if (screen is null || _selectedObject is null)
        {
            return;
        }

        UIObject duplicate = CloneObject(_selectedObject);
        duplicate.Name = BuildDuplicateName(_selectedObject.Name);
        duplicate.Rect.X += 64.0f;
        duplicate.Rect.Y += 64.0f;
        SyncSceneFromRect(duplicate);
        screen.Objects.Add(duplicate);
        SelectObject(duplicate);
        RefreshObjectList();
        RefreshPreview();
        _objectList.SelectedItem = duplicate;
        _status.Text = "Object duplicated.";
        MarkDirty();
    }

    private void RemoveObject()
    {
        SkinScreen? screen = SelectedScreen();
        if (screen is null || _selectedObject is null)
        {
            return;
        }

        UIObject target = _selectedObject;
        new ConfirmWindow("Remove Object", $"Remove {GetObjectLabel(target)}?", () =>
        {
            if (ReferenceEquals(screen.BackgroundObject, target))
            {
                screen.BackgroundObject = null;
            }
            else
            {
                screen.Objects.Remove(target);
            }

            _selectedObject = null;
            RefreshObjectList();
            RefreshProperties();
            RefreshPreview();
            _status.Text = "Object removed.";
            MarkDirty();
        }).Show(this);
    }

    private void SelectObject(UIObject? obj)
    {
        if (_selectingObject || ReferenceEquals(_selectedObject, obj))
        {
            return;
        }

        _selectingObject = true;
        try
        {
            _selectedObject = obj;
            RefreshProperties();
        }
        catch (Exception ex)
        {
            _propertyPanel.Children.Clear();
            _propertyPanel.Children.Add(new TextBlock
            {
                Text = $"Could not display this object's properties: {ex.Message}",
                Foreground = Brushes.Firebrick,
                TextWrapping = TextWrapping.Wrap
            });
            _status.Text = $"Could not select {(obj is null ? "object" : GetObjectLabel(obj))}: {ex.Message}";
        }
        finally
        {
            _selectingObject = false;
        }
    }

    private void RefreshProperties()
    {
        _propertyPanel.Children.Clear();
        _layoutX = null;
        _layoutY = null;
        _layoutWidth = null;
        _layoutHeight = null;

        if (_selectedObject is null)
        {
            _propertyPanel.Children.Add(new TextBlock { Text = "Select an object.", Foreground = Brushes.DimGray });
            return;
        }

        UIObject obj = _selectedObject;
        WrapPanel commands = new()
        {
            ItemSpacing = 8,
            LineSpacing = 6
        };
        commands.Children.Add(Button("Advanced...", () =>
        {
            AdvancedElementOptionsWindow window = new(obj, () =>
            {
                obj.Dirty = true;
                RefreshPreview();
                MarkModelDirty();
            });
            window.Closed += (_, _) => RefreshProperties();
            window.Show(this);
        }));
        commands.Children.Add(Button("Condition...", () =>
        {
            ConditionEditorWindow window = new(obj, () =>
            {
                obj.Dirty = true;
                RefreshProperties();
                RefreshPreview();
                MarkModelDirty();
            });
            window.Show(this);
        }));
        commands.Children.Add(Button("Animations...", () =>
        {
            ObjectAnimationsWindow window = new(obj, AnimationClipNames(), _state.AnimationDirectory, ReloadAnimationLibrary, () =>
            {
                obj.Dirty = true;
                RefreshProperties();
                RefreshPreview();
                MarkModelDirty();
            });
            window.Show(this);
        }));
        commands.Children.Add(Button("Source...", EditSelectedElementSource));
        _propertyPanel.Children.Add(commands);

        WrapPanel orderCommands = new()
        {
            ItemSpacing = 6,
            LineSpacing = 6
        };
        orderCommands.Children.Add(Button("Back", () => MoveSelectedObjectToIndex(0)));
        orderCommands.Children.Add(Button("Down", () => MoveSelectedObjectBy(-1)));
        orderCommands.Children.Add(Button("Up", () => MoveSelectedObjectBy(1)));
        orderCommands.Children.Add(Button("Front", () => MoveSelectedObjectToIndex(int.MaxValue)));
        _propertyPanel.Children.Add(orderCommands);

        WrapPanel roleCommands = new()
        {
            ItemSpacing = 6,
            LineSpacing = 6
        };
        roleCommands.Children.Add(Button("Set Background", SetSelectedObjectAsBackground));
        roleCommands.Children.Add(Button("Make Object", MoveSelectedBackgroundToObjects));
        _propertyPanel.Children.Add(roleCommands);

        _propertyPanel.Children.Add(BuildNudgeControls());

        ComboBox typePicker = new()
        {
            ItemsSource = ObjectTypes,
            SelectedItem = obj.GetType().Name
        };
        typePicker.SelectionChanged += (_, _) =>
        {
            if (typePicker.SelectedItem is string typeName && !string.Equals(typeName, obj.GetType().Name, StringComparison.Ordinal))
            {
                ChangeSelectedObjectType(typeName);
            }
        };
        _propertyPanel.Children.Add(Field("Type", typePicker));

        AddText("Name", obj.Name, value => obj.Name = value);
        AddCheck("Visible", obj.Visible, value => obj.Visible = value);
        AddCheck("Selected", obj.Selected, value => obj.Selected = value);
        AddCheck("Delay When Scrolling", obj.DelayWhenScrolling, value => obj.DelayWhenScrolling = value);
        AddTextWithPicker("Fixed File", obj.FixedFileName, GuessObjectFileScope(obj), value => obj.FixedFileName = value);
        AddText("Condition", obj.Condition, value => obj.Condition = value);
        AddTextWithPicker("Shader", obj.ShaderName, "shaders", value => obj.ShaderName = value);
        AddOptionalColor("Color", obj.ColorSet ? obj.Color : null, value =>
        {
            obj.ColorSet = value.HasValue;
            if (value.HasValue)
            {
                obj.Color = value.Value;
            }
        });
        AddOptionalColor("Transparent Color", obj.TransparentColorSet ? obj.TransparentColor : null, value =>
        {
            obj.TransparentColorSet = value.HasValue;
            if (value.HasValue)
            {
                obj.TransparentColor = value.Value;
            }
        });
        _layoutX = AddFloat("X", obj.Rect.X, value => { obj.Rect.X = value; SyncSceneFromRect(obj); RefreshPreview(); });
        _layoutY = AddFloat("Y", obj.Rect.Y, value => { obj.Rect.Y = value; SyncSceneFromRect(obj); RefreshPreview(); });
        _layoutWidth = AddFloat("Width", obj.Rect.Width, value => { obj.Rect.Width = Math.Max(0, value); SyncSceneFromRect(obj); RefreshPreview(); });
        _layoutHeight = AddFloat("Height", obj.Rect.Height, value => { obj.Rect.Height = Math.Max(0, value); SyncSceneFromRect(obj); RefreshPreview(); });

        switch (obj)
        {
            case UIText text:
                AddText("Subtype", text.Subtype, value => text.Subtype = value);
                AddText("Text", text.Text, value => text.Text = value);
                AddText("Template", text.Template, value => text.Template = value);
                AddTextWithPicker("Font", text.FontName, "fonts", value => text.FontName = value);
                AddFloat("Font Size", text.FontSize, value => text.FontSize = value);
                AddEnum("Font Style", text.FontStyle, value => text.FontStyle = value);
                AddCheck("Italic", text.Italic, value => text.Italic = value);
                AddCheck("Underline", text.Underline, value => text.Underline = value);
                AddEnum("Alignment", text.Alignment, value => text.Alignment = value);
                AddColor("Text Color", text.ForeColor, value => text.ForeColor = value);
                AddOptionalColor("Background Color", text.BackColor, value => text.BackColor = value);
                AddCheck("Has Shadow", text.HasShadow, value => text.HasShadow = value);
                AddInt("Shadow Direction", text.ShadowDirection, value => text.ShadowDirection = value);
                AddInt("Shadow Depth", text.ShadowDepth, value => text.ShadowDepth = value);
                AddInt("Extrude Depth", text.ExtrudeDepth, value => text.ExtrudeDepth = Math.Max(0, value));
                AddInt("Extrude Direction", text.ExtrudeDirection, value => text.ExtrudeDirection = value);
                AddEnum("Binding", text.BindingKind, value => text.BindingKind = value);
                AddCheck("Use Image If Available", text.UseImageIfAvailable, value => text.UseImageIfAvailable = value);
                break;
            case UIGameList gameList:
                AddText("Title", gameList.Title, value => gameList.Title = value);
                AddEnum("List Kind", gameList.ListKind, value => gameList.ListKind = value);
                AddEnum("Alignment", gameList.Alignment, value => gameList.Alignment = value);
                AddCheck("Vertical Orientation", gameList.VerticalOrientation, value => gameList.VerticalOrientation = value);
                AddCheck("Animated", gameList.Animated, value => gameList.Animated = value);
                AddCheck("Use Image If Available", gameList.UseImageIfAvailable, value => gameList.UseImageIfAvailable = value);
                AddCheck("Wrap Around", gameList.WrapAround, value => gameList.WrapAround = value);
                AddCheck("Show Text When Image Missing", gameList.ShowTextWhenImageMissing, value => gameList.ShowTextWhenImageMissing = value);
                AddInt("Top Count", gameList.TopCount, value => gameList.TopCount = value);
                AddInt("Bottom Count", gameList.BottomCount, value => gameList.BottomCount = value);
                AddInt("Visible Items", gameList.VisibleItemCount, value => gameList.VisibleItemCount = Math.Max(1, value));
                AddTextWithPicker("Font", gameList.FontName, "fonts", value => gameList.FontName = value);
                AddFloat("Font Size", gameList.FontSize, value => gameList.FontSize = value);
                AddTextWithPicker("Top Font", gameList.TopFontName, "fonts", value => gameList.TopFontName = value);
                AddFloat("Top Font Size", gameList.TopFontSize, value => gameList.TopFontSize = value);
                AddTextWithPicker("Center Font", gameList.CenterFontName, "fonts", value => gameList.CenterFontName = value);
                AddFloat("Center Font Size", gameList.CenterFontSize, value => gameList.CenterFontSize = value);
                AddTextWithPicker("Bottom Font", gameList.BottomFontName, "fonts", value => gameList.BottomFontName = value);
                AddFloat("Bottom Font Size", gameList.BottomFontSize, value => gameList.BottomFontSize = value);
                AddGameListVisualFields(gameList);
                break;
            case UIImage image:
                AddText("Subtype", image.Subtype, value => image.Subtype = value);
                AddTextureAssetFields("Image Asset", image.Asset, image.Asset.ContentKind == TextureContentKind.Unknown ? TextureContentKind.Image : image.Asset.ContentKind);
                AddTextWithPicker("File", image.FixedFileName, "images", value =>
                {
                    image.FixedFileName = value;
                    image.Asset.FixedFileName = value;
                });
                break;
            case UIMovie movie:
                AddText("Subtype", movie.Subtype, value => movie.Subtype = value);
                AddTextureAssetFields("Movie Asset", movie.Asset, TextureContentKind.Movie);
                AddTextWithPicker("File", movie.FixedFileName, "movies", value =>
                {
                    movie.FixedFileName = value;
                    movie.Asset.FixedFileName = value;
                });
                AddFloat("Movie Opacity", movie.Opacity, value => movie.Opacity = Math.Clamp(value, 0.0f, 1.0f));
                AddCheck("Loop", movie.Loop, value => movie.Loop = value);
                AddCheck("Background Movie", movie.IsBackgroundMovie, value => movie.IsBackgroundMovie = value);
                break;
            case UIMultiline multiline:
                AddText("Text", multiline.Text, value => multiline.Text = value);
                AddText("Citation", multiline.Citation, value => multiline.Citation = value);
                AddTextWithPicker("Font", multiline.FontName, "fonts", value => multiline.FontName = value);
                AddFloat("Font Size", multiline.FontSize, value => multiline.FontSize = value);
                AddColor("Text Color", multiline.ForeColor, value => multiline.ForeColor = value);
                AddFloat("Vertical Spacing", multiline.VerticalSpacing, value => multiline.VerticalSpacing = value);
                AddInt("Time Interval MS", multiline.TimeIntervalMilliseconds, value => multiline.TimeIntervalMilliseconds = Math.Max(0, value));
                AddCheck("Has Shadow", multiline.HasShadow, value => multiline.HasShadow = value);
                AddInt("Shadow Direction", multiline.ShadowDirection, value => multiline.ShadowDirection = value);
                AddInt("Shadow Depth", multiline.ShadowDepth, value => multiline.ShadowDepth = value);
                break;
            case UIButton button:
                AddText("Text", button.Text, value => button.Text = value);
                AddTextWithPicker("Font", button.FontName, "fonts", value => button.FontName = value);
                AddFloat("Font Size", button.FontSize, value => button.FontSize = value);
                AddColor("Text Color", button.ForeColor, value => button.ForeColor = value);
                AddColor("Background Color", button.BackgroundColor, value => button.BackgroundColor = value);
                AddColor("Pressed Background", button.PressedBackgroundColor, value => button.PressedBackgroundColor = value);
                AddCheck("Pressed", button.Pressed, value => button.Pressed = value);
                break;
            case UIGrid grid:
                AddShapeFields(grid);
                AddInt("Horizontal Count", grid.HorizontalCount, value => grid.HorizontalCount = Math.Max(0, value));
                AddInt("Vertical Count", grid.VerticalCount, value => grid.VerticalCount = Math.Max(0, value));
                AddFloat("Boundary X", grid.BoundaryX, value => grid.BoundaryX = value);
                AddFloat("Boundary Y", grid.BoundaryY, value => grid.BoundaryY = value);
                AddFloat("Boundary Z", grid.BoundaryZ, value => grid.BoundaryZ = value);
                AddInt("Cursor X", grid.CursorX, value => grid.CursorX = value);
                AddInt("Cursor Y", grid.CursorY, value => grid.CursorY = value);
                AddGridFrameControls(grid);
                break;
            case UIShape shape:
                AddShapeFields(shape);
                break;
            case UIParticleSystem particle:
                AddTextWithOptions("Particle Type", particle.ParticleType, ["McAllister"], value => particle.ParticleType = value);
                AddTextWithOptions("Particle Subtype", particle.ParticleSubtype, UIParticleSystem.BuiltInShapeTypes, value => particle.ParticleSubtype = value);
                AddText("Shape Types", particle.ShapeTypes.ToMultilineText(), value => particle.ShapeTypes.SetFromText(value));
                AddEnum("Texture Type", particle.TextureContentKind, value => particle.TextureContentKind = value);
                AddText("Texture Subtype", particle.TextureSubtype, value => particle.TextureSubtype = value);
                AddTextWithOptions("Texture Style", particle.ParticleTextureStyle, UIParticleSystem.TextureStyles, value => particle.ParticleTextureStyle = value);
                AddTextureAssetFields("Texture Asset", particle.TextureAsset, particle.TextureContentKind);
                AddFloat("Lifetime", particle.Lifetime, value => particle.Lifetime = value);
                AddInt("Particle Count", particle.ParticleCount, value => particle.ParticleCount = Math.Max(0, value));
                AddFloat("Emission Rate", particle.EmissionRate, value => particle.EmissionRate = value);
                AddFloat("Emission Interval", particle.EmissionInterval, value => particle.EmissionInterval = value);
                AddFloat("Emission Delay", particle.EmissionDelay, value => particle.EmissionDelay = value);
                AddCheck("Emit Single Particle", particle.EmitSingleParticle, value => particle.EmitSingleParticle = value);
                AddCheck("Allow Flat Random Rotation", particle.AllowFlatRandomRotation, value => particle.AllowFlatRandomRotation = value);
                AddColor("Color Variance", particle.ColorVariance, value => particle.ColorVariance = value);
                AddFloat("Size Variance", particle.SizeVariance, value => particle.SizeVariance = value);
                AddFloat("Translation Speed X", particle.TranslationSpeed.X, value => particle.TranslationSpeed.X = value);
                AddFloat("Translation Speed Y", particle.TranslationSpeed.Y, value => particle.TranslationSpeed.Y = value);
                AddFloat("Translation Speed Z", particle.TranslationSpeedZ, value => particle.TranslationSpeedZ = value);
                AddFloat("Gravity X", particle.Gravity.X, value => particle.Gravity.X = value);
                AddFloat("Gravity Y", particle.Gravity.Y, value => particle.Gravity.Y = value);
                AddFloat("Gravity Z", particle.GravityZ, value => particle.GravityZ = value);
                break;
            case UIPanel panel:
                AddColor("Background Color", panel.BackgroundColor, value => panel.BackgroundColor = value);
                AddColor("Border Color", panel.BorderColor, value => panel.BorderColor = value);
                AddChildCollectionControls("Panel Children", panel.Children);
                break;
            case UIWindow window:
                AddText("Title", window.Title, value => window.Title = value);
                AddColor("Title Bar Color", window.TitleBarColor, value => window.TitleBarColor = value);
                AddColor("Title Color", window.TitleColor, value => window.TitleColor = value);
                AddColor("Background Color", window.BackgroundColor, value => window.BackgroundColor = value);
                AddCheck("Moving", window.Moving, value => window.Moving = value);
                AddChildCollectionControls("Window Children", window.Children);
                break;
        }
    }

    private void AddChildCollectionControls(string label, List<UIObject> children)
    {
        StackPanel row = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8
        };
        row.Children.Add(new TextBlock
        {
            Text = $"{label}: {children.Count}",
            Foreground = Brushes.DimGray,
            VerticalAlignment = VerticalAlignment.Center
        });
        row.Children.Add(Button("Edit Children...", () =>
        {
            ObjectCollectionEditorWindow window = new(label, children, AnimationClipNames, _state.AnimationDirectory, ReloadAnimationLibrary, () =>
            {
                MarkSelectedObjectChanged();
                RefreshProperties();
                RefreshPreview();
            });
            window.Show(this);
        }));
        _propertyPanel.Children.Add(row);
    }

    private void AddGridFrameControls(UIGrid grid)
    {
        StackPanel row = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8
        };
        row.Children.Add(new TextBlock
        {
            Text = grid.Frame is null ? "Frame: none" : $"Frame: {GetObjectLabel(grid.Frame)}",
            Foreground = Brushes.DimGray,
            VerticalAlignment = VerticalAlignment.Center
        });
        row.Children.Add(Button(grid.Frame is null ? "Add Frame" : "Edit Frame...", () =>
        {
            grid.Frame ??= new UIShape
            {
                Name = string.IsNullOrWhiteSpace(grid.Name) ? "GridFrame" : grid.Name + "_Frame",
                Subtype = "Rectangle",
                FillColor = KHColor.Transparent,
                StrokeWidth = 1.0f,
                Visible = true,
                Selected = true,
                Rect = grid.Rect,
                SceneParams = grid.SceneParams.Clone()
            };
            AdvancedElementOptionsWindow window = new(grid.Frame, () =>
            {
                grid.Frame.Dirty = true;
                MarkSelectedObjectChanged();
                RefreshProperties();
                RefreshPreview();
            });
            MarkSelectedObjectChanged();
            RefreshProperties();
            RefreshPreview();
            window.Show(this);
        }));
        if (grid.Frame is not null)
        {
            row.Children.Add(Button("Clear Frame", () =>
            {
                grid.Frame = null;
                MarkSelectedObjectChanged();
                RefreshProperties();
                RefreshPreview();
            }));
        }

        _propertyPanel.Children.Add(row);
    }

    private void AddShapeFields(UIShape shape)
    {
        AddTextWithOptions("Subtype", shape.Subtype, UIShape.BuiltInSubtypes, value => shape.Subtype = value);
        AddCheck("Wireframe", shape.IsWireframe, value => shape.IsWireframe = value);
        AddColor("Fill Color", shape.FillColor, value => shape.FillColor = value);
        AddTextureAssetFields("Texture Asset", shape.TextureAsset, shape.TextureAsset.ContentKind);
        AddText("Model Source", shape.ModelAsset.SourceToken, value => shape.ModelAsset.SourceToken = value);
        AddTextWithPicker("Model File", shape.ModelAsset.FixedFileName, "models", value => shape.ModelAsset.FixedFileName = value);
        AddEnum("Model Format", shape.ModelAsset.Format, value => shape.ModelAsset.Format = value);
        AddFloat("Opacity", shape.Opacity, value => shape.Opacity = Math.Clamp(value, 0.0f, 1.0f));
        AddFloat("Start Angle", shape.StartAngle, value => shape.StartAngle = value);
        AddFloat("Sweep Angle", shape.SweepAngle, value => shape.SweepAngle = value);
        AddFloat("Stroke Width", shape.StrokeWidth, value => shape.StrokeWidth = Math.Max(0.0f, value));
        AddInt("Cylinder Cap Segments", shape.CylinderCapSegments, value => shape.CylinderCapSegments = Math.Max(0, value));
        AddFloat("Cylinder Cap Segment Angle", shape.CylinderCapSegmentAngle, value => shape.CylinderCapSegmentAngle = Math.Max(0.1f, value));
        AddFloat("Cylinder Rotation Step", shape.CylinderRotationStep, value => shape.CylinderRotationStep = value);
        AddColor("Cylinder Cap Segment Color", shape.CylinderCapSegmentColor, value => shape.CylinderCapSegmentColor = value);
        AddColor("Cylinder Cap Alternate Segment Color", shape.CylinderCapAlternateSegmentColor, value => shape.CylinderCapAlternateSegmentColor = value);
    }

    private void AddGameListVisualFields(UIGameList gameList)
    {
        _propertyPanel.Children.Add(new TextBlock
        {
            Text = "Game List Visuals",
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64)),
            Margin = new Thickness(0, 4, 0, 0)
        });
        AddColor("Text Color", gameList.ForeColor, value => gameList.ForeColor = value);
        AddColor("Highlight Color", gameList.HighlightColor, value => gameList.HighlightColor = value);
        AddColor("Top Color", gameList.TopColor, value => gameList.TopColor = value);
        AddColor("Bottom Color", gameList.BottomColor, value => gameList.BottomColor = value);
        AddColor("Panel Color", gameList.PanelColor, value => gameList.PanelColor = value);
        AddColor("Accent Color", gameList.AccentColor, value => gameList.AccentColor = value);
        AddFloat("Center Size Multiplier", gameList.CenterSizeMultiplier, value => gameList.CenterSizeMultiplier = value);
        AddCheck("Top Bold", gameList.TopBold, value => gameList.TopBold = value);
        AddCheck("Top Italic", gameList.TopItalic, value => gameList.TopItalic = value);
        AddCheck("Top Draw Background", gameList.TopDrawBackground, value => gameList.TopDrawBackground = value);
        AddColor("Top Background", gameList.TopBackgroundColor, value => gameList.TopBackgroundColor = value);
        AddCheck("Top Has Shadow", gameList.TopHasShadow, value => gameList.TopHasShadow = value);
        AddInt("Top Shadow Direction", gameList.TopShadowDirection, value => gameList.TopShadowDirection = value);
        AddInt("Top Shadow Depth", gameList.TopShadowDepth, value => gameList.TopShadowDepth = value);
        AddCheck("Center Bold", gameList.CenterBold, value => gameList.CenterBold = value);
        AddCheck("Center Italic", gameList.CenterItalic, value => gameList.CenterItalic = value);
        AddCheck("Center Draw Background", gameList.CenterDrawBackground, value => gameList.CenterDrawBackground = value);
        AddColor("Center Background", gameList.CenterBackgroundColor, value => gameList.CenterBackgroundColor = value);
        AddCheck("Center Has Shadow", gameList.CenterHasShadow, value => gameList.CenterHasShadow = value);
        AddInt("Center Shadow Direction", gameList.CenterShadowDirection, value => gameList.CenterShadowDirection = value);
        AddInt("Center Shadow Depth", gameList.CenterShadowDepth, value => gameList.CenterShadowDepth = value);
        AddCheck("Bottom Bold", gameList.BottomBold, value => gameList.BottomBold = value);
        AddCheck("Bottom Italic", gameList.BottomItalic, value => gameList.BottomItalic = value);
        AddCheck("Bottom Draw Background", gameList.BottomDrawBackground, value => gameList.BottomDrawBackground = value);
        AddColor("Bottom Background", gameList.BottomBackgroundColor, value => gameList.BottomBackgroundColor = value);
        AddCheck("Bottom Has Shadow", gameList.BottomHasShadow, value => gameList.BottomHasShadow = value);
        AddInt("Bottom Shadow Direction", gameList.BottomShadowDirection, value => gameList.BottomShadowDirection = value);
        AddInt("Bottom Shadow Depth", gameList.BottomShadowDepth, value => gameList.BottomShadowDepth = value);
    }

    private void AddTextureAssetFields(string heading, TextureAsset asset, TextureContentKind fallbackContentKind)
    {
        _propertyPanel.Children.Add(new TextBlock
        {
            Text = heading,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64)),
            Margin = new Thickness(0, 4, 0, 0)
        });
        if (asset.ContentKind == TextureContentKind.Unknown && fallbackContentKind != TextureContentKind.Unknown)
        {
            asset.ContentKind = fallbackContentKind;
        }

        AddEnum("Texture Type", asset.ContentKind, value => asset.ContentKind = value);
        AddEnum("Texture Source Kind", asset.SourceKind, value => asset.SourceKind = value);
        AddText("Texture Source", asset.SourceToken, value => asset.SourceToken = value);
        AddTextWithPicker("Texture File", asset.FixedFileName, TextureScope(asset.ContentKind), value => asset.FixedFileName = value);
    }

    private void ChangeSelectedObjectType(string typeName)
    {
        SkinScreen? screen = SelectedScreen();
        if (screen is null || _selectedObject is null)
        {
            return;
        }

        UIObject replacement = CreateDefaultObject(typeName, screen.Objects.Count + 1);
        replacement.CopySharedPropertiesFrom(_selectedObject);
        replacement.Name = _selectedObject.Name;
        if (ReferenceEquals(screen.BackgroundObject, _selectedObject))
        {
            screen.BackgroundObject = replacement;
        }
        else
        {
            int index = screen.Objects.IndexOf(_selectedObject);
            if (index < 0)
            {
                return;
            }

            screen.Objects[index] = replacement;
        }

        _selectedObject = replacement;
        RefreshObjectList();
        RefreshProperties();
        RefreshPreview();
        _objectList.SelectedItem = replacement;
        _status.Text = $"Object type changed to {typeName}.";
        MarkDirty();
    }

    private void EditSelectedElementSource()
    {
        if (_selectedObject is null)
        {
            return;
        }

        if (_state.TryRenderSkinDocument(_skin, _document, out XDocument renderedDocument, out string renderedContent, out _))
        {
            _document = renderedDocument;
            SetSourceText(renderedContent);
        }

        XElement? sourceElement = FindSelectedSourceElement(_document);
        if (sourceElement is null)
        {
            _status.Text = "Could not locate the selected element in the skin source.";
            return;
        }

        SkinElementSourceWindow window = new(
            $"Element Source - {GetObjectLabel(_selectedObject)}",
            "Element Source",
            sourceElement.ToString(SaveOptions.DisableFormatting),
            ApplySelectedElementSource);
        window.Show(this);
    }

    private string? ApplySelectedElementSource(string rawXml)
    {
        if (_selectedObject is null)
        {
            return "No element is selected.";
        }

        if (string.IsNullOrWhiteSpace(rawXml))
        {
            return "Element XML is empty.";
        }

        int selectedScreenIndex = _selectedScreenIndex;
        SkinScreen? currentScreen = SelectedScreen();
        bool selectedBackground = currentScreen is not null && ReferenceEquals(currentScreen.BackgroundObject, _selectedObject);
        int selectedObjectIndex = currentScreen is null || selectedBackground ? -1 : currentScreen.Objects.IndexOf(_selectedObject);

        XElement replacement;
        try
        {
            replacement = XElement.Parse(rawXml, LoadOptions.PreserveWhitespace);
        }
        catch (Exception ex)
        {
            return $"Element XML could not be parsed: {ex.Message}";
        }

        XDocument updatedDocument = new(_document);
        XElement? existing = FindSelectedSourceElement(updatedDocument);
        if (existing is null)
        {
            return "Could not locate the selected element in the skin source.";
        }

        existing.ReplaceWith(replacement);
        string updatedContent = FormatDocument(updatedDocument);
        if (!_state.TryParseSkinContent(updatedContent, out Skin parsedSkin, out XDocument parsedDocument, out string normalizedContent, out string error))
        {
            return error;
        }

        _skin = parsedSkin;
        _document = parsedDocument;
        SetSourceText(normalizedContent);
        _summary.Text = BuildSummary(parsedSkin);
        _selectedScreenIndex = Math.Clamp(selectedScreenIndex, 0, Math.Max(0, _skin.Screens.Count - 1));
        RefreshScreenList();

        SkinScreen? selectedScreen = SelectedScreen();
        UIObject? reselected = null;
        if (selectedScreen is not null)
        {
            reselected = selectedBackground
                ? selectedScreen.BackgroundObject
                : selectedObjectIndex >= 0 && selectedObjectIndex < selectedScreen.Objects.Count
                    ? selectedScreen.Objects[selectedObjectIndex]
                    : null;
        }

        SelectObject(reselected);
        _objectList.SelectedItem = reselected;
        RefreshObjectList();
        RefreshPreview();
        _status.Text = "Element XML updated.";
        MarkDirty();
        return null;
    }

    private void AddText(string label, string value, Action<string> apply)
    {
        TextBox input = new()
        {
            Text = value
        };
        input.TextChanged += (_, _) =>
        {
            apply(input.Text?.Trim() ?? string.Empty);
            MarkSelectedObjectChanged();
        };
        _propertyPanel.Children.Add(Field(label, input));
    }

    private void AddTextWithPicker(string label, string value, string scope, Action<string> apply)
    {
        TextBox input = new()
        {
            Text = value
        };
        input.TextChanged += (_, _) =>
        {
            apply(input.Text?.Trim() ?? string.Empty);
            MarkSelectedObjectChanged();
        };
        _propertyPanel.Children.Add(FieldWithButton(label, input, "Select...", () => PickInto(label, scope, input, selected => selected)));
    }

    private void AddTextWithOptions(string label, string value, IEnumerable<string> options, Action<string> apply)
    {
        TextBox input = new()
        {
            Text = value
        };
        input.TextChanged += (_, _) =>
        {
            apply(input.Text?.Trim() ?? string.Empty);
            MarkSelectedObjectChanged();
        };
        _propertyPanel.Children.Add(FieldWithButton(label, input, "Select...", () =>
        {
            List<string> choices = options
                .Where(static option => !string.IsNullOrWhiteSpace(option))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (choices.Count == 0)
            {
                return;
            }

            OptionPickerWindow picker = new("Select " + label, choices, input.Text ?? string.Empty, selected =>
            {
                input.Text = selected.Trim();
            });
            picker.Show(this);
        }));
    }

    private TextBox AddFloat(string label, float value, Action<float> apply)
    {
        TextBox input = new()
        {
            Text = value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
        };
        input.TextChanged += (_, _) =>
        {
            if (_refreshingLayoutFields)
            {
                return;
            }

            if (float.TryParse(input.Text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float parsed))
            {
                apply(parsed);
                MarkSelectedObjectChanged();
            }
        };
        _propertyPanel.Children.Add(Field(label, input));
        return input;
    }

    private void AddInt(string label, int value, Action<int> apply)
    {
        TextBox input = new()
        {
            Text = value.ToString(System.Globalization.CultureInfo.InvariantCulture)
        };
        input.TextChanged += (_, _) =>
        {
            if (int.TryParse(input.Text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int parsed))
            {
                apply(parsed);
                MarkSelectedObjectChanged();
            }
        };
        _propertyPanel.Children.Add(Field(label, input));
    }

    private void AddColor(string label, KHColor value, Action<KHColor> apply)
    {
        TextBox input = new()
        {
            Text = FormatColor(value)
        };
        input.TextChanged += (_, _) =>
        {
            if (TryParseColor(input.Text, out KHColor parsed))
            {
                apply(parsed);
                MarkSelectedObjectChanged();
                RefreshPreview();
            }
        };
        _propertyPanel.Children.Add(Field(label + " ARGB", input));
    }

    private void AddOptionalColor(string label, KHColor? value, Action<KHColor?> apply)
    {
        CheckBox enabled = new()
        {
            Content = label,
            IsChecked = value.HasValue
        };
        TextBox input = new()
        {
            Text = value.HasValue ? FormatColor(value.Value) : FormatColor(KHColor.Transparent),
            IsEnabled = value.HasValue
        };

        enabled.PropertyChanged += (_, args) =>
        {
            if (args.Property != CheckBox.IsCheckedProperty)
            {
                return;
            }

            input.IsEnabled = enabled.IsChecked == true;
            KHColor? parsedColor = null;
            if (enabled.IsChecked == true && TryParseColor(input.Text, out KHColor parsed))
            {
                parsedColor = parsed;
            }

            apply(parsedColor);
            MarkSelectedObjectChanged();
            RefreshPreview();
        };
        input.TextChanged += (_, _) =>
        {
            if (enabled.IsChecked == true && TryParseColor(input.Text, out KHColor parsed))
            {
                apply(parsed);
                MarkSelectedObjectChanged();
                RefreshPreview();
            }
        };

        StackPanel stack = new()
        {
            Spacing = 3
        };
        stack.Children.Add(enabled);
        stack.Children.Add(input);
        _propertyPanel.Children.Add(stack);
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
            if (args.Property != CheckBox.IsCheckedProperty)
            {
                return;
            }

            apply(check.IsChecked == true);
            MarkSelectedObjectChanged();
        };
        _propertyPanel.Children.Add(check);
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
                apply(selected);
                MarkSelectedObjectChanged();
            }
        };
        _propertyPanel.Children.Add(Field(label, input));
    }

    private void MarkSelectedObjectChanged()
    {
        if (_selectedObject is not null)
        {
            _selectedObject.Dirty = true;
            MarkModelDirty();
        }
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
        => FieldWithButtons(label, input, [(buttonText, action)]);

    private static Control FieldWithButtons(string label, TextBox input, IReadOnlyList<(string Text, Action Action)> buttons)
    {
        StackPanel stack = new()
        {
            Spacing = 3
        };
        stack.Children.Add(new TextBlock { Text = label, Foreground = Brushes.DimGray });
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
            buttonRow.Children.Add(Button(text, action));
        }

        row.Children.Add(input);
        row.Children.Add(buttonRow);
        stack.Children.Add(row);
        return stack;
    }

    private static Border EditorCard(string title, Control content)
    {
        DockPanel panel = new();
        TextBlock heading = new()
        {
            Text = title,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64)),
            Margin = new Thickness(0, 0, 0, 6),
            TextWrapping = TextWrapping.Wrap
        };
        DockPanel.SetDock(heading, Dock.Top);
        panel.Children.Add(heading);
        panel.Children.Add(content);

        return new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(190, 203, 216)),
            BorderThickness = new Thickness(1),
            Background = new SolidColorBrush(Color.FromRgb(251, 253, 255)),
            Padding = new Thickness(10),
            Child = panel
        };
    }

    private void EditSkinEmulators()
        => EditSkinCatalog(
            "Skin Emulator Catalog",
            "emulators",
            ".emu",
            _skin.Emulators,
            files => _skinEmulators.Text = string.Join(Environment.NewLine, files));

    private void EditSkinGameCategories()
        => EditSkinCatalog(
            "Skin Game Category Catalog",
            "categories",
            ".kat",
            _skin.GameCategories,
            files => _skinGameCategories.Text = string.Join(Environment.NewLine, files));

    private void EditSkinCatalog(
        string title,
        string scope,
        string extension,
        IEnumerable<string> configuredFiles,
        Action<IReadOnlyList<string>> applied)
    {
        SkinCatalogEditorWindow window = new(title, _state.GetFiles(scope), configuredFiles, extension, files =>
        {
            applied(files);
            _summary.Text = BuildSummary(_skin);
            _status.Text = "Skin catalog updated. Save the skin to keep these changes.";
        });
        window.Show(this);
    }

    private static Control Field(string label, ComboBox input)
    {
        StackPanel stack = new()
        {
            Spacing = 3
        };
        stack.Children.Add(new TextBlock { Text = label, Foreground = Brushes.DimGray });
        stack.Children.Add(input);
        return stack;
    }

    private void PickInto(string label, string scope, TextBox target, Func<string, string> transform)
    {
        List<string> files = _state.GetFiles(scope);
        if (files.Count == 0)
        {
            _status.Text = $"No {scope} are available for {label}.";
            return;
        }

        OptionPickerWindow picker = new("Select " + label, files, target.Text ?? string.Empty, selected =>
        {
            target.Text = transform(selected.Trim());
        });
        picker.Show(this);
    }

    private static string TextureScope(TextureContentKind contentKind)
        => contentKind switch
        {
            TextureContentKind.Movie => "movies",
            TextureContentKind.Svg => "images",
            _ => "images"
        };

    private static string GuessObjectFileScope(UIObject obj)
        => obj switch
        {
            UIMovie => "movies",
            UIShape shape when string.Equals(UIShape.NormalizeSubtype(shape.Subtype), "model", StringComparison.OrdinalIgnoreCase) => "models",
            UIShape shape when shape.TextureAsset.ContentKind == TextureContentKind.Movie => "movies",
            UIGrid grid when grid.TextureAsset.ContentKind == TextureContentKind.Movie => "movies",
            UIParticleSystem particle when particle.TextureContentKind == TextureContentKind.Movie => "movies",
            _ => "images"
        };

    private void RefreshPreview()
    {
        SkinScreen? screen = SelectedScreen();
        bool showBackground = _showEditorBackground.IsChecked == true;
        UpdatePreviewStageSize();
        double availableWidth = _previewStage.Bounds.Width > 1.0 ? _previewStage.Bounds.Width : _previewStage.Width;
        double availableHeight = _previewStage.Bounds.Height > 1.0 ? _previewStage.Bounds.Height : _previewStage.Height;
        SkinEditorCanvasTransform transform = SkinEditorCanvas.Fit(
            availableWidth,
            availableHeight,
            _state.EditorCanvasWidth,
            _state.EditorCanvasHeight);
        Canvas root = new()
        {
            Width = availableWidth,
            Height = availableHeight,
            Background = Brushes.Black
        };
        Canvas canvas = new()
        {
            Width = transform.Width,
            Height = transform.Height,
            Background = showBackground && screen is not null
                ? ToBrush(screen.BackgroundColor)
                : Brushes.Black
        };
        Canvas.SetLeft(canvas, transform.OffsetX);
        Canvas.SetTop(canvas, transform.OffsetY);
        root.Children.Add(canvas);

        foreach (UIObject obj in SelectedScreenObjectsForPreview(showBackground))
        {
            double x = transform.ToCanvasX(obj.Rect.X);
            double y = transform.ToCanvasY(obj.Rect.Y);
            double width = Math.Max(3.0, transform.ToCanvasX(obj.Rect.Width));
            double height = Math.Max(3.0, transform.ToCanvasY(obj.Rect.Height));
            bool isBackgroundObject = screen is not null && ReferenceEquals(screen.BackgroundObject, obj);
            IBrush? previewBrush = screen is null ? null : _previewAssets.CreatePreviewBrush(_skin, screen, obj);
            Border rect = new()
            {
                Width = width,
                Height = height,
                Background = previewBrush
                    ?? (isBackgroundObject
                        ? new SolidColorBrush(Color.FromArgb(70, 120, 170, 120))
                        : new SolidColorBrush(Color.FromArgb(50, 255, 255, 255))),
                BorderBrush = ReferenceEquals(obj, _selectedObject) ? Brushes.DodgerBlue : Brushes.White,
                BorderThickness = new Thickness(1),
                Child = new TextBlock
                {
                    Text = GetObjectLabel(obj),
                    Foreground = Brushes.White,
                    FontSize = 10,
                    Margin = new Thickness(3, 1),
                    Background = new SolidColorBrush(Color.FromArgb(138, 0, 0, 0))
                }
            };
            rect.PointerPressed += (_, args) =>
            {
                Point local = args.GetPosition(rect);
                _dragObject = obj;
                _dragMode = ResolveDragMode(local, width, height);
                _dragChanged = false;
                _dragStart = args.GetPosition(canvas);
                _dragStartRect = obj.Rect;
                _objectList.SelectedItem = obj;
                SelectObject(obj);
                args.Pointer.Capture(rect);
                args.Handled = true;
            };
            rect.PointerMoved += (_, args) =>
            {
                if (!ReferenceEquals(_dragObject, obj))
                {
                    return;
                }

                if (!args.GetCurrentPoint(canvas).Properties.IsLeftButtonPressed)
                {
                    FinishPreviewDrag(obj, args.Pointer);
                    args.Handled = true;
                    return;
                }

                Point current = args.GetPosition(canvas);
                float dx = transform.ToEditorDeltaX(current.X - _dragStart.X);
                float dy = transform.ToEditorDeltaY(current.Y - _dragStart.Y);
                obj.Rect = ResolveDraggedBounds(_dragStartRect, _dragMode, dx, dy);
                SyncSceneFromRect(obj);
                double updatedX = transform.ToCanvasX(obj.Rect.X);
                double updatedY = transform.ToCanvasY(obj.Rect.Y);
                double updatedWidth = Math.Max(3.0, transform.ToCanvasX(obj.Rect.Width));
                double updatedHeight = Math.Max(3.0, transform.ToCanvasY(obj.Rect.Height));
                Canvas.SetLeft(rect, updatedX);
                Canvas.SetTop(rect, updatedY);
                rect.Width = updatedWidth;
                rect.Height = updatedHeight;
                _dragChanged = true;
                args.Handled = true;
            };
            rect.PointerReleased += (_, args) =>
            {
                FinishPreviewDrag(obj, args.Pointer);
                args.Handled = true;
            };
            rect.PointerCaptureLost += (_, _) => FinishPreviewDrag(obj);
            Canvas.SetLeft(rect, x);
            Canvas.SetTop(rect, y);
            canvas.Children.Add(rect);
            if (obj is UIGameList gameList)
            {
                SkinEditorGameListPreview.AddEntrySlots(canvas, gameList, transform);
            }
        }

        _previewStage.Child = root;
        _largeEditorWindow?.RefreshEditor();
    }

    private void UpdatePreviewStageSize()
    {
        const double width = 400.0;
        double aspectHeight = width * _state.EditorCanvasHeight / Math.Max(1.0, _state.EditorCanvasWidth);
        _previewStage.Width = width;
        _previewStage.Height = Math.Max(1.0, aspectHeight);
    }

    private void FinishPreviewDrag(UIObject obj, IPointer? pointer = null)
    {
        pointer?.Capture(null);
        if (!ReferenceEquals(_dragObject, obj))
        {
            return;
        }

        bool changed = _dragChanged;
        _dragObject = null;
        _dragMode = EditorDragMode.None;
        _dragChanged = false;
        if (changed)
        {
            RefreshProperties();
            RefreshPreview();
            MarkDirty();
        }
    }

    private IEnumerable<UIObject> SelectedScreenObjectsForPreview(bool includeBackground)
    {
        SkinScreen? screen = SelectedScreen();
        if (screen is null)
        {
            yield break;
        }

        if (includeBackground && screen.BackgroundObject is not null)
        {
            yield return screen.BackgroundObject;
        }

        foreach (UIObject obj in screen.Objects)
        {
            yield return obj;
        }
    }

    private static EditorDragMode ResolveDragMode(Point local, double width, double height)
    {
        const double HandleSize = 9.0;
        bool left = local.X <= HandleSize;
        bool right = local.X >= Math.Max(0.0, width - HandleSize);
        bool top = local.Y <= HandleSize;
        bool bottom = local.Y >= Math.Max(0.0, height - HandleSize);

        EditorDragMode mode = EditorDragMode.None;
        if (left)
        {
            mode |= EditorDragMode.Left;
        }
        else if (right)
        {
            mode |= EditorDragMode.Right;
        }

        if (top)
        {
            mode |= EditorDragMode.Top;
        }
        else if (bottom)
        {
            mode |= EditorDragMode.Bottom;
        }

        return mode == EditorDragMode.None ? EditorDragMode.Move : mode;
    }

    private static KHRect ResolveDraggedBounds(KHRect start, EditorDragMode mode, float dx, float dy)
    {
        const float MinimumSize = 1.0f;
        float x = start.X;
        float y = start.Y;
        float width = start.Width;
        float height = start.Height;

        if (mode == EditorDragMode.Move)
        {
            return new KHRect(x + dx, y + dy, width, height);
        }

        if ((mode & EditorDragMode.Left) == EditorDragMode.Left)
        {
            float right = start.X + start.Width;
            x = Math.Min(right - MinimumSize, x + dx);
            width = right - x;
        }
        else if ((mode & EditorDragMode.Right) == EditorDragMode.Right)
        {
            width = Math.Max(MinimumSize, start.Width + dx);
        }

        if ((mode & EditorDragMode.Top) == EditorDragMode.Top)
        {
            float bottom = start.Y + start.Height;
            y = Math.Min(bottom - MinimumSize, y + dy);
            height = bottom - y;
        }
        else if ((mode & EditorDragMode.Bottom) == EditorDragMode.Bottom)
        {
            height = Math.Max(MinimumSize, start.Height + dy);
        }

        return new KHRect(x, y, Math.Max(MinimumSize, width), Math.Max(MinimumSize, height));
    }

    private Control BuildNudgeControls()
    {
        Grid grid = new()
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto,Auto"),
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto"),
            ColumnSpacing = 6,
            RowSpacing = 6,
            Margin = new Thickness(0, 4, 0, 4)
        };

        TextBlock label = new()
        {
            Text = "Nudge",
            Foreground = Brushes.DimGray,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(label, 0);
        grid.Children.Add(label);

        TextBox nudgeAmount = new()
        {
            Text = _nudgeAmountText,
            Width = 72
        };
        nudgeAmount.TextChanged += (_, _) => _nudgeAmountText = nudgeAmount.Text ?? string.Empty;
        Grid.SetColumn(nudgeAmount, 1);
        grid.Children.Add(nudgeAmount);

        Button left = Button("X-", () => NudgeSelected(-ReadNudgeAmount(), 0.0f, 0.0f, 0.0f));
        Grid.SetRow(left, 1);
        Grid.SetColumn(left, 0);
        grid.Children.Add(left);

        Button right = Button("X+", () => NudgeSelected(ReadNudgeAmount(), 0.0f, 0.0f, 0.0f));
        Grid.SetRow(right, 1);
        Grid.SetColumn(right, 1);
        grid.Children.Add(right);

        Button up = Button("Y-", () => NudgeSelected(0.0f, -ReadNudgeAmount(), 0.0f, 0.0f));
        Grid.SetRow(up, 1);
        Grid.SetColumn(up, 2);
        grid.Children.Add(up);

        Button down = Button("Y+", () => NudgeSelected(0.0f, ReadNudgeAmount(), 0.0f, 0.0f));
        Grid.SetRow(down, 1);
        Grid.SetColumn(down, 3);
        grid.Children.Add(down);

        Button narrower = Button("W-", () => NudgeSelected(0.0f, 0.0f, -ReadNudgeAmount(), 0.0f));
        Grid.SetRow(narrower, 2);
        Grid.SetColumn(narrower, 0);
        grid.Children.Add(narrower);

        Button wider = Button("W+", () => NudgeSelected(0.0f, 0.0f, ReadNudgeAmount(), 0.0f));
        Grid.SetRow(wider, 2);
        Grid.SetColumn(wider, 1);
        grid.Children.Add(wider);

        Button shorter = Button("H-", () => NudgeSelected(0.0f, 0.0f, 0.0f, -ReadNudgeAmount()));
        Grid.SetRow(shorter, 2);
        Grid.SetColumn(shorter, 2);
        grid.Children.Add(shorter);

        Button taller = Button("H+", () => NudgeSelected(0.0f, 0.0f, 0.0f, ReadNudgeAmount()));
        Grid.SetRow(taller, 2);
        Grid.SetColumn(taller, 3);
        grid.Children.Add(taller);

        return grid;
    }

    private void NudgeSelected(float dx, float dy, float dw, float dh)
    {
        if (_selectedObject is null)
        {
            return;
        }

        _selectedObject.Rect.X += dx;
        _selectedObject.Rect.Y += dy;
        _selectedObject.Rect.Width = Math.Max(1.0f, _selectedObject.Rect.Width + dw);
        _selectedObject.Rect.Height = Math.Max(1.0f, _selectedObject.Rect.Height + dh);
        SyncSceneFromRect(_selectedObject);
        RefreshLayoutFields(_selectedObject);
        RefreshPreview();
        _status.Text = "Object layout updated.";
        MarkDirty();
    }

    private void RefreshLayoutFields(UIObject obj)
    {
        _refreshingLayoutFields = true;
        try
        {
            _layoutX?.SetCurrentValue(TextBox.TextProperty, FormatLayoutValue(obj.Rect.X));
            _layoutY?.SetCurrentValue(TextBox.TextProperty, FormatLayoutValue(obj.Rect.Y));
            _layoutWidth?.SetCurrentValue(TextBox.TextProperty, FormatLayoutValue(obj.Rect.Width));
            _layoutHeight?.SetCurrentValue(TextBox.TextProperty, FormatLayoutValue(obj.Rect.Height));
        }
        finally
        {
            _refreshingLayoutFields = false;
        }
    }

    private static string FormatLayoutValue(float value)
        => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    private float ReadNudgeAmount()
        => float.TryParse(_nudgeAmountText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float amount)
            ? Math.Max(1.0f, amount)
            : 64.0f;

    private void MoveSelectedObjectBy(int delta)
    {
        SkinScreen? screen = SelectedScreen();
        if (screen is null || _selectedObject is null)
        {
            return;
        }

        if (ReferenceEquals(screen.BackgroundObject, _selectedObject))
        {
            _status.Text = "Background object is drawn behind regular objects.";
            return;
        }

        int index = screen.Objects.IndexOf(_selectedObject);
        if (index < 0)
        {
            return;
        }

        int targetIndex = Math.Clamp(index + delta, 0, screen.Objects.Count - 1);
        if (targetIndex == index)
        {
            return;
        }

        screen.Objects.RemoveAt(index);
        screen.Objects.Insert(targetIndex, _selectedObject);
        RefreshObjectList();
        _objectList.SelectedItem = _selectedObject;
        RefreshPreview();
        _status.Text = "Object draw order updated.";
        MarkDirty();
    }

    private void MoveSelectedObjectToIndex(int targetIndex)
    {
        SkinScreen? screen = SelectedScreen();
        if (screen is null || _selectedObject is null)
        {
            return;
        }

        if (ReferenceEquals(screen.BackgroundObject, _selectedObject))
        {
            _status.Text = "Background object is drawn behind regular objects.";
            return;
        }

        int index = screen.Objects.IndexOf(_selectedObject);
        if (index < 0)
        {
            return;
        }

        int clampedIndex = targetIndex == int.MaxValue
            ? screen.Objects.Count - 1
            : Math.Clamp(targetIndex, 0, screen.Objects.Count - 1);
        if (clampedIndex == index)
        {
            return;
        }

        screen.Objects.RemoveAt(index);
        screen.Objects.Insert(clampedIndex, _selectedObject);
        RefreshObjectList();
        _objectList.SelectedItem = _selectedObject;
        RefreshPreview();
        _status.Text = "Object draw order updated.";
        MarkDirty();
    }

    private void SetSelectedObjectAsBackground()
    {
        SkinScreen? screen = SelectedScreen();
        if (screen is null || _selectedObject is null)
        {
            return;
        }

        UIObject target = _selectedObject;
        if (ReferenceEquals(screen.BackgroundObject, target))
        {
            _status.Text = "Object is already the background.";
            return;
        }

        screen.Objects.Remove(target);
        if (screen.BackgroundObject is not null)
        {
            screen.Objects.Insert(0, screen.BackgroundObject);
        }

        screen.BackgroundObject = target;
        RefreshObjectList();
        _objectList.SelectedItem = target;
        RefreshPreview();
        _status.Text = "Background object updated.";
        MarkDirty();
    }

    private void MoveSelectedBackgroundToObjects()
    {
        SkinScreen? screen = SelectedScreen();
        if (screen is null || _selectedObject is null || !ReferenceEquals(screen.BackgroundObject, _selectedObject))
        {
            return;
        }

        UIObject target = _selectedObject;
        screen.BackgroundObject = null;
        screen.Objects.Insert(0, target);
        RefreshObjectList();
        _objectList.SelectedItem = target;
        RefreshPreview();
        _status.Text = "Background moved to objects.";
        MarkDirty();
    }

    private static string GetObjectLabel(UIObject obj)
        => string.IsNullOrWhiteSpace(obj.Name) ? obj.GetType().Name : $"{obj.Name} ({obj.GetType().Name})";

    private static string GetScreenName(SkinScreen screen, int index)
        => string.IsNullOrWhiteSpace(screen.Name) ? $"Screen {index + 1}" : screen.Name;

    private XElement? FindSelectedSourceElement(XDocument document)
    {
        SkinScreen? screen = SelectedScreen();
        if (screen is null || _selectedObject is null)
        {
            return null;
        }

        XElement? root = document.Element("Skin_Definition") ?? document.Root;
        XElement? screenList = root is null ? null : FindXmlChild(root, "ScreenList");
        if (screenList is null)
        {
            return null;
        }

        List<XElement> screenElements = screenList.Elements()
            .Where(static element => IsXmlElement(element, "Screen"))
            .ToList();
        if (_selectedScreenIndex < 0 || _selectedScreenIndex >= screenElements.Count)
        {
            return null;
        }

        XElement screenElement = screenElements[_selectedScreenIndex];
        if (ReferenceEquals(screen.BackgroundObject, _selectedObject))
        {
            return FindXmlChild(screenElement, "Background");
        }

        int objectIndex = screen.Objects.IndexOf(_selectedObject);
        if (objectIndex < 0)
        {
            return null;
        }

        XElement? uiObjectsElement = FindXmlChild(screenElement, "UIObjects");
        if (uiObjectsElement is null)
        {
            return null;
        }

        List<XElement> objectElements = uiObjectsElement.Elements()
            .Where(static element => IsXmlElement(element, "Element"))
            .ToList();
        return objectIndex < objectElements.Count ? objectElements[objectIndex] : null;
    }

    private XElement? FindSelectedScreenSourceElement(XDocument document)
    {
        XElement? root = document.Element("Skin_Definition") ?? document.Root;
        XElement? screenList = root is null ? null : FindXmlChild(root, "ScreenList");
        if (screenList is null)
        {
            return null;
        }

        List<XElement> screenElements = screenList.Elements()
            .Where(static element => IsXmlElement(element, "Screen"))
            .ToList();
        return _selectedScreenIndex >= 0 && _selectedScreenIndex < screenElements.Count
            ? screenElements[_selectedScreenIndex]
            : null;
    }

    private XDocument RenderCurrentDocumentOrClone()
    {
        if (_state.TryRenderSkinDocument(_skin, _document, out XDocument renderedDocument, out string renderedContent, out _))
        {
            _document = renderedDocument;
            SetSourceText(renderedContent);
            return new XDocument(renderedDocument);
        }

        return _document.Root is null
            ? CreateDefaultSkinDocument(_skin)
            : new XDocument(_document);
    }

    private static XElement EnsureScreenListElement(XDocument document)
    {
        XElement root = document.Element("Skin_Definition") ?? document.Root ?? new XElement("Skin_Definition");
        if (document.Root is null)
        {
            document.Add(root);
        }

        XElement? screenList = FindXmlChild(root, "ScreenList");
        if (screenList is not null)
        {
            return screenList;
        }

        screenList = new XElement("ScreenList");
        root.Add(screenList);
        return screenList;
    }

    private static XElement EnsureUIObjectsElement(XElement screenElement)
    {
        XElement? uiObjects = FindXmlChild(screenElement, "UIObjects");
        if (uiObjects is not null)
        {
            return uiObjects;
        }

        uiObjects = new XElement("UIObjects");
        screenElement.Add(uiObjects);
        return uiObjects;
    }

    private static XElement EnsureShaderFilesElement(XDocument document)
    {
        XElement root = document.Element("Skin_Definition") ?? document.Root ?? new XElement("Skin_Definition");
        if (document.Root is null)
        {
            document.Add(root);
        }

        XElement? shaderFiles = FindXmlChild(root, "ShaderFiles");
        if (shaderFiles is not null)
        {
            return shaderFiles;
        }

        shaderFiles = new XElement("ShaderFiles");
        XElement? screenList = FindXmlChild(root, "ScreenList");
        if (screenList is not null)
        {
            screenList.AddBeforeSelf(shaderFiles);
        }
        else
        {
            root.Add(shaderFiles);
        }

        return shaderFiles;
    }

    private static XElement EnsureAnimationFilesElement(XDocument document)
    {
        XElement root = document.Element("Skin_Definition") ?? document.Root ?? new XElement("Skin_Definition");
        if (document.Root is null)
        {
            document.Add(root);
        }

        XElement? animationFiles = FindXmlChild(root, "AnimationFiles");
        if (animationFiles is not null)
        {
            return animationFiles;
        }

        animationFiles = new XElement("AnimationFiles");
        XElement? shaderFiles = FindXmlChild(root, "ShaderFiles");
        if (shaderFiles is not null)
        {
            shaderFiles.AddAfterSelf(animationFiles);
            return animationFiles;
        }

        XElement? screenList = FindXmlChild(root, "ScreenList");
        if (screenList is not null)
        {
            screenList.AddBeforeSelf(animationFiles);
        }
        else
        {
            root.Add(animationFiles);
        }

        return animationFiles;
    }

    private IReadOnlyList<string> AnimationClipNames()
        => _skin.AnimationLibrary
            .GetClips()
            .Select(static clip => clip.Name)
            .Where(static name => !string.IsNullOrWhiteSpace(name))
            .OrderBy(static name => name, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private void ReloadAnimationLibrary()
    {
        try
        {
            _skin.AnimationLibrary = Directory.Exists(_state.AnimationDirectory)
                ? Khameleon.LibCore.Animation.UiAnimationLoader.LoadFiles(
                    Directory.EnumerateFiles(_state.AnimationDirectory, "*.kan", CaseInsensitivePath.PatternOptions()))
                : new Khameleon.LibCore.Animation.UiAnimationLibrary();
            _status.Text = "Animation library reloaded.";
        }
        catch (Exception ex)
        {
            _status.Text = $"Animation library reload failed: {ex.Message}";
        }
    }

    private static void SyncSceneFromRect(UIObject obj)
    {
        obj.SceneParams.CenterX = obj.Rect.X + (obj.Rect.Width / 2.0f);
        obj.SceneParams.CenterY = obj.Rect.Y + (obj.Rect.Height / 2.0f);
        obj.SceneParams.SizeX = obj.Rect.Width;
        obj.SceneParams.SizeY = obj.Rect.Height;
        obj.Dirty = true;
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

    private static SkinScreen CloneScreen(SkinScreen source)
    {
        SkinScreen clone = new()
        {
            Name = source.Name,
            ListItemType = source.ListItemType,
            EmulatorFile = source.EmulatorFile,
            GameCategoryFile = source.GameCategoryFile,
            BackgroundColor = source.BackgroundColor,
            BackgroundObject = source.BackgroundObject is null ? null : CloneObject(source.BackgroundObject)
        };

        foreach (UIObject obj in source.Objects)
        {
            clone.Objects.Add(CloneObject(obj));
        }

        return clone;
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

    private static string BuildSummary(Skin skin)
    {
        int objectCount = skin.Screens.Sum(static screen => screen.Objects.Count + (screen.BackgroundObject is null ? 0 : 1));
        return $"{skin.Screens.Count} screen(s), {objectCount} object(s). Source edits are validated through LibCore before saving.";
    }

    private static Skin CreateDefaultSkin(string fileName)
    {
        Skin skin = new()
        {
            SkinFileName = fileName,
            Version = 2
        };
        skin.Screens.Add(new SkinScreen
        {
            Name = "Main",
            ListItemType = "GameList",
            BackgroundColor = KHColor.Black
        });
        return skin;
    }

    private static XDocument CreateDefaultSkinDocument(Skin skin)
        => new(
            new XDeclaration("1.0", "utf-8", null),
            new XElement(
                "Skin_Definition",
                new XElement("Version", skin.Version <= 0 ? 2 : skin.Version),
                new XElement("IsNativeSkin", false),
                new XElement("StartingSkinLevel", "GameList"),
                new XElement("Emulators", skin.Emulators.Select(static file => new XElement("Emulator", file))),
                new XElement("GameCategories", skin.GameCategories.Select(static file => new XElement("GameCategory", file))),
                new XElement(
                    "ScreenList",
                    skin.Screens.Select(screen => new XElement(
                        "Screen",
                        new XElement("Name", string.IsNullOrWhiteSpace(screen.Name) ? "Main" : screen.Name),
                        new XElement("ListItemType", string.IsNullOrWhiteSpace(screen.ListItemType) ? "GameList" : screen.ListItemType),
                        new XElement("EmulatorFile", screen.EmulatorFile),
                        new XElement("GameCategoryFile", screen.GameCategoryFile),
                        new XElement("UIObjects"))))));

    private static string FormatDocument(XDocument document)
    {
        string declaration = document.Declaration is null
            ? string.Empty
            : document.Declaration + Environment.NewLine;
        return declaration + document.ToString(SaveOptions.DisableFormatting);
    }

    private static XElement? FindXmlChild(XElement parent, string name)
        => parent.Elements().FirstOrDefault(element => IsXmlElement(element, name));

    private static bool IsXmlElement(XElement element, string name)
        => string.Equals(element.Name.LocalName, name, StringComparison.OrdinalIgnoreCase);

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

    private static string BuildDefaultCopyFileName(string fileName)
    {
        string normalized = NormalizeSkinName(fileName);
        string baseName = Path.GetFileNameWithoutExtension(normalized);
        return string.IsNullOrWhiteSpace(baseName) ? "copy.skn" : baseName + "_copy.skn";
    }

    private static string FormatColor(KHColor color)
        => $"{color.A},{color.R},{color.G},{color.B}";

    private static SolidColorBrush ToBrush(KHColor color)
        => new(Color.FromArgb(color.A, color.R, color.G, color.B));

    private static bool TryParseColor(string? value, out KHColor color)
    {
        color = KHColor.Black;
        string text = (value ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string[] parts = text.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 4
            && int.TryParse(parts[0], out int a)
            && int.TryParse(parts[1], out int r)
            && int.TryParse(parts[2], out int g)
            && int.TryParse(parts[3], out int b))
        {
            color = KHColor.FromArgb(a, r, g, b);
            return true;
        }

        if (parts.Length == 3
            && int.TryParse(parts[0], out r)
            && int.TryParse(parts[1], out g)
            && int.TryParse(parts[2], out b))
        {
            color = KHColor.FromArgb(r, g, b);
            return true;
        }

        return false;
    }

    private static string NormalizeSkinName(string fileName)
    {
        string normalized = Path.GetFileName((fileName ?? string.Empty).Trim());
        if (string.IsNullOrWhiteSpace(normalized))
        {
            normalized = "new.skn";
        }

        return normalized.EndsWith(".skn", StringComparison.OrdinalIgnoreCase)
            ? normalized
            : normalized + ".skn";
    }

    private static void ReplaceCatalogList(List<string> target, string? value, string extension)
    {
        target.Clear();
        foreach (string item in (value ?? string.Empty).Split([';', '\r', '\n'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            string normalized = NormalizeFileName(item, extension);
            if (!string.IsNullOrWhiteSpace(normalized)
                && !target.Any(existing => string.Equals(existing, normalized, StringComparison.OrdinalIgnoreCase)))
            {
                target.Add(normalized);
            }
        }
    }

    private static string NormalizeFileName(string? value, string extension)
    {
        string normalized = Path.GetFileName((value ?? string.Empty).Trim());
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return string.Empty;
        }

        return normalized.EndsWith(extension, StringComparison.OrdinalIgnoreCase)
            ? normalized
            : normalized + extension;
    }

    private static string DisplayOptional(string value)
        => string.IsNullOrWhiteSpace(value) ? "(default)" : value;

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

    [Flags]
    private enum EditorDragMode
    {
        None = 0,
        Move = 1,
        Left = 2,
        Right = 4,
        Top = 8,
        Bottom = 16
    }
}
