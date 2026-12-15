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
using Avalonia.Platform.Storage;
using Khameleon.LibCore.Games;
using System.Text;
using System.Xml.Linq;

namespace Konfig;

internal sealed class CategoryEditorWindow : Window
{
    private readonly KonfigState _state;
    private GameCategory _category;
    private readonly TextBox _fileName = new();
    private readonly TextBox _name = new();
    private readonly TextBox _gameList = new();
    private readonly TextBox _imageFile = new();
    private readonly TextBox _movieFile = new();
    private readonly TextBox _filterFile = new();
    private readonly TextBox _datFile = new();
    private readonly TextBox _xmlFile = new();
    private readonly TextBox _filterText = new()
    {
        AcceptsReturn = true,
        AcceptsTab = true,
        MinHeight = 150,
        FontFamily = FontFamily.Parse("Consolas, Menlo, monospace"),
        PlaceholderText = "select * from gamedata\nwhere is_bios='0' and manufacturer like '%Namco%'"
    };
    private readonly TextBox _unifiedListSources = new()
    {
        AcceptsReturn = true,
        MinHeight = 72,
        PlaceholderText = "source1.lst; source2.lst"
    };
    private readonly ComboBox _generationMethod = new();
    private readonly CheckBox _useCategoryImage = new() { Content = "Use Category Image" };
    private readonly CheckBox _useClones = new() { Content = "Use Clones" };
    private readonly CheckBox _uniqueGames = new() { Content = "Unique Games" };
    private readonly CheckBox _stripDescriptions = new() { Content = "Strip Descriptions" };
    private readonly CheckBox _auditRoms = new() { Content = "Audit ROMs" };
    private readonly CheckBox _mergeDescriptions = new() { Content = "Merge Games With the Same Description" };
    private readonly CheckBox _useCatver = new() { Content = "Use catver.ini (data/catver.ini)" };
    private readonly CheckBox _useControlsDat = new() { Content = "Use controls.xml (data/controls.xml)" };
    private readonly CheckBox _workingArcadeOnly = new() { Content = "Include Only Fully Working Arcade Games" };
    private readonly TextBlock _status = new();
    private bool _dirty;
    private bool _allowClose;
    private bool _closePromptOpen;
    private bool _loadingFields;

    public CategoryEditorWindow(KonfigState state, GameCategory category)
    {
        _state = state;
        _category = category;
        Title = "Category Editor";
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
            Text = "Game Category",
            FontSize = 22,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64)),
            Margin = new Thickness(0, 0, 0, 12)
        };
        DockPanel.SetDock(title, Dock.Top);
        shell.Children.Add(title);

        WrapPanel buttons = new()
        {
            ItemSpacing = 8,
            LineSpacing = 8,
            Margin = new Thickness(0, 12, 0, 0)
        };
        buttons.Children.Add(Button("Save", SaveAndClose));
        buttons.Children.Add(Button("Generate Game List", () => _ = GenerateGameListAsync()));
        buttons.Children.Add(Button("Create Unified Game List", CreateUnifiedGameList));
        buttons.Children.Add(Button("Edit Game List XML", EditGameListSource));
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

        _generationMethod.ItemsSource = new[] { ListGenerationMethod.FromMame, ListGenerationMethod.FromDat, ListGenerationMethod.FromXml };
        StackPanel fields = new()
        {
            Spacing = 10
        };
        fields.Children.Add(Field("File", _fileName));
        fields.Children.Add(Field("Name", _name));
        fields.Children.Add(FieldWithButton("Game List", _gameList, "Select...", () => PickInto("Select List File", "lists", _gameList, Path.GetFileName)));
        fields.Children.Add(FieldWithButton("Image File", _imageFile, "Select...", () => PickInto("Select Image File", "images", _imageFile, selected => selected)));
        fields.Children.Add(FieldWithButton("Movie File", _movieFile, "Select...", () => PickInto("Select Movie File", "movies", _movieFile, selected => selected)));
        fields.Children.Add(FieldWithButton("Filter File", _filterFile, "Select...", () => PickInto("Select Filter File", "filters", _filterFile, Path.GetFileName)));
        fields.Children.Add(FieldWithButton("DAT File", _datFile, "Select...", () => PickInto("Select DAT File", "data", _datFile, selected => selected)));
        fields.Children.Add(FieldWithButton("XML File", _xmlFile, "Select...", () => PickInto("Select XML File", "xml", _xmlFile, selected => selected)));
        fields.Children.Add(Field("List Generation Method", _generationMethod));
        fields.Children.Add(_useCategoryImage);
        fields.Children.Add(_useClones);
        fields.Children.Add(_uniqueGames);
        fields.Children.Add(_stripDescriptions);
        fields.Children.Add(_auditRoms);
        fields.Children.Add(_mergeDescriptions);
        fields.Children.Add(_useCatver);
        fields.Children.Add(_useControlsDat);
        fields.Children.Add(_workingArcadeOnly);
        ToolTip.SetTip(_mergeDescriptions, "Keep one game per description (the preferred regional version) instead of every version.");
        ToolTip.SetTip(_useCatver, "Read game categories from data/catver.ini, for filters (catver_category) and the list's category info.");
        ToolTip.SetTip(_useControlsDat, "Read data/controls.xml to set is_in_controls_dat and parent_in_controls_dat for filters.");
        ToolTip.SetTip(_workingArcadeOnly, "Also apply filters/arcade_working.flt: arcade machines only, status not preliminary, complete, with sound. Works best with catver.ini enabled.");
        fields.Children.Add(Field("Filter Criteria", _filterText));
        fields.Children.Add(Field("Unified List Sources", _unifiedListSources));
        shell.Children.Add(new ScrollViewer { Content = fields });
    }

    private void LoadFields(bool preserveDirty = false)
    {
        _loadingFields = true;
        try
        {
            EnsureCategoryDefaults(_category);
            _fileName.Text = _category.CategoryFilename;
            _name.Text = _category.CategoryName;
            _gameList.Text = _category.GameListFilename;
            _imageFile.Text = _category.CategoryImageFilename;
            _movieFile.Text = _category.CategoryMovieFilename;
            _filterFile.Text = _category.FilterFilename;
            _datFile.Text = _category.DatFilename;
            _xmlFile.Text = _category.XmlFilename;
            _generationMethod.SelectedItem = _category.ListGenerationMethod == ListGenerationMethod.Unknown
                ? ListGenerationMethod.FromMame
                : _category.ListGenerationMethod;
            _useCategoryImage.IsChecked = _category.UseCategoryImage;
            _useClones.IsChecked = _category.UseClones;
            _uniqueGames.IsChecked = _category.UniqueGames;
            _stripDescriptions.IsChecked = _category.StripDescriptions;
            _auditRoms.IsChecked = _category.AuditRoms;
            _mergeDescriptions.IsChecked = _category.MergeDescriptions;
            _useCatver.IsChecked = _category.UseCatver;
            _useControlsDat.IsChecked = _category.UseControlsDat;
            _workingArcadeOnly.IsChecked = _category.WorkingArcadeOnly;
            _filterText.Text = _state.LoadCategoryFilterText(_category);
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
        _category.CategoryFilename = _fileName.Text?.Trim() ?? string.Empty;
        _category.CategoryName = _name.Text?.Trim() ?? string.Empty;
        _category.GameListFilename = _gameList.Text?.Trim() ?? string.Empty;
        _category.CategoryImageFilename = _imageFile.Text?.Trim() ?? string.Empty;
        _category.CategoryMovieFilename = _movieFile.Text?.Trim() ?? string.Empty;
        _category.FilterFilename = _filterFile.Text?.Trim() ?? string.Empty;
        _category.DatFilename = _datFile.Text?.Trim() ?? string.Empty;
        _category.XmlFilename = _xmlFile.Text?.Trim() ?? string.Empty;
        if (_generationMethod.SelectedItem is ListGenerationMethod method)
        {
            _category.ListGenerationMethod = method;
        }

        _category.UseClones = _useClones.IsChecked == true;
        _category.UniqueGames = _uniqueGames.IsChecked == true;
        _category.StripDescriptions = _stripDescriptions.IsChecked == true;
        _category.AuditRoms = _auditRoms.IsChecked == true;
        _category.MergeDescriptions = _mergeDescriptions.IsChecked == true;
        _category.UseCatver = _useCatver.IsChecked == true;
        _category.UseControlsDat = _useControlsDat.IsChecked == true;
        _category.WorkingArcadeOnly = _workingArcadeOnly.IsChecked == true;
        _category.UseCategoryImage = _useCategoryImage.IsChecked == true;
        EnsureCategoryDefaults(_category);
        _fileName.Text = _category.CategoryFilename;
        _name.Text = _category.CategoryName;
        _gameList.Text = _category.GameListFilename;
        _filterFile.Text = _category.FilterFilename;
    }

    private void SaveAndClose()
    {
        if (SaveCategory())
        {
            CloseAfterPrompt();
        }
    }

    private bool SaveCategory()
    {
        try
        {
            ApplyFields();
            _state.SaveCategory(_category);
            _state.SaveCategoryFilterText(_category, _filterText.Text ?? string.Empty);
            _status.Foreground = new SolidColorBrush(Color.FromRgb(45, 107, 65));
            _status.Text = $"Saved {_category.CategoryFilename}";
            _dirty = false;
            return true;
        }
        catch (Exception ex)
        {
            _status.Foreground = Brushes.Firebrick;
            _status.Text = ex.Message;
            return false;
        }
    }

    private async Task GenerateGameListAsync()
    {
        if (!SaveCategory())
        {
            return;
        }

        _status.Foreground = new SolidColorBrush(Color.FromRgb(74, 85, 104));
        _status.Text = "Generating game list...";
        CategoryListGenerationResult result = await Task.Run(() => _state.GenerateCategoryList(_category));
        if (result.Succeeded)
        {
            _status.Foreground = new SolidColorBrush(Color.FromRgb(45, 107, 65));
            _status.Text = $"{result.Message} {result.OutputFile}";
            return;
        }

        _status.Foreground = Brushes.Firebrick;
        string detail = string.IsNullOrWhiteSpace(result.StandardError) ? result.StandardOutput : result.StandardError;
        _status.Text = string.IsNullOrWhiteSpace(detail)
            ? result.Message
            : result.Message + Environment.NewLine + detail;
    }

    private void CreateUnifiedGameList()
    {
        if (!SaveCategory())
        {
            return;
        }

        CategoryListGenerationResult result = _state.CreateUnifiedGameList(_category, ParseListFileInput(_unifiedListSources.Text));
        if (result.Succeeded)
        {
            _status.Foreground = new SolidColorBrush(Color.FromRgb(45, 107, 65));
            _status.Text = $"{result.Message} {result.OutputFile}";
            return;
        }

        _status.Foreground = Brushes.Firebrick;
        _status.Text = result.Message;
    }

    private void EditGameListSource()
    {
        ApplyFields();
        string fileName = Path.GetFileName(_category.GameListFilename);
        string path = Path.Combine(_state.ListDirectory, fileName);
        if (string.IsNullOrWhiteSpace(fileName) || !File.Exists(path))
        {
            _status.Foreground = Brushes.Firebrick;
            _status.Text = $"Game list not found: {fileName}";
            return;
        }

        string source;
        try
        {
            source = File.ReadAllText(path);
        }
        catch (Exception ex)
        {
            _status.Foreground = Brushes.Firebrick;
            _status.Text = $"Could not read {fileName}: {ex.Message}";
            return;
        }

        SkinElementSourceWindow window = new(
            $"Game List Source - {fileName}",
            $"Game List Source - {fileName}",
            source,
            rawXml => SaveGameListSource(path, rawXml));
        window.Show(this);
    }

    private string? SaveGameListSource(string path, string rawXml)
    {
        XDocument document;
        try
        {
            document = XDocument.Parse(rawXml, LoadOptions.PreserveWhitespace);
        }
        catch (Exception ex)
        {
            return $"Game list XML could not be parsed: {ex.Message}";
        }

        if (!string.Equals(document.Root?.Name.LocalName, "GameList", StringComparison.OrdinalIgnoreCase))
        {
            return "Game list XML must have a GameList root element.";
        }

        try
        {
            File.WriteAllText(path, rawXml, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            _status.Foreground = new SolidColorBrush(Color.FromRgb(45, 107, 65));
            _status.Text = $"Saved {Path.GetFileName(path)}.";
            return null;
        }
        catch (Exception ex)
        {
            return $"Could not save {Path.GetFileName(path)}: {ex.Message}";
        }
    }

    private void EditSource()
    {
        ApplyFields();
        string source = _state.RenderCategorySource(_category);
        SkinElementSourceWindow window = new(
            $"Category Source - {_category.CategoryFilename}",
            "Category Source",
            source,
            ApplySource);
        window.Show(this);
    }

    private async Task ImportSourceAsync()
    {
        IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Import Category Source",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Category Files") { Patterns = ["*.kat"] },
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
        string fallbackFileName = _fileName.Text ?? _category.CategoryFilename;
        if (!_state.TryApplyCategorySource(source, fallbackFileName, out GameCategory parsed, out string error))
        {
            return error;
        }

        _category = parsed;
        LoadFields(preserveDirty: true);
        MarkDirty();
        _status.Foreground = new SolidColorBrush(Color.FromRgb(45, 107, 65));
        _status.Text = "Category source applied. Save to keep these changes.";
        return null;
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
                     _fileName, _name, _gameList, _imageFile, _movieFile, _filterFile, _datFile, _xmlFile, _filterText
                 })
        {
            textBox.TextChanged += (_, _) => MarkDirty();
        }

        _generationMethod.SelectionChanged += (_, _) => MarkDirty();
        foreach (CheckBox checkBox in new[] { _useCategoryImage, _useClones, _uniqueGames, _stripDescriptions, _auditRoms, _mergeDescriptions, _useCatver, _useControlsDat, _workingArcadeOnly })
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
            _category.CategoryFilename,
            () =>
            {
                if (SaveCategory())
                {
                    CloseAfterPrompt();
                }
            },
            CloseAfterPrompt);
        prompt.Closed += (_, _) => _closePromptOpen = false;
        prompt.Show(this);
    }

    private static void EnsureCategoryDefaults(GameCategory category)
    {
        category.CategoryFilename = NormalizeFileName(category.CategoryFilename, ".kat", "new.kat");
        string baseName = Path.GetFileNameWithoutExtension(category.CategoryFilename);
        if (string.IsNullOrWhiteSpace(baseName))
        {
            baseName = "newcategory";
        }

        category.CategoryName = string.IsNullOrWhiteSpace(category.CategoryName) ? baseName : category.CategoryName.Trim();
        category.GameListFilename = NormalizeFileName(category.GameListFilename, ".lst", baseName + ".lst");
        category.FilterFilename = NormalizeFileName(category.FilterFilename, ".flt", baseName + ".flt");
        category.CategoryImageFilename = (category.CategoryImageFilename ?? string.Empty).Trim();
        category.CategoryMovieFilename = (category.CategoryMovieFilename ?? string.Empty).Trim();
        category.DatFilename = (category.DatFilename ?? string.Empty).Trim();
        category.XmlFilename = (category.XmlFilename ?? string.Empty).Trim();
        if (category.ListGenerationMethod == ListGenerationMethod.Unknown)
        {
            category.ListGenerationMethod = ListGenerationMethod.FromMame;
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

    private static IEnumerable<string> ParseListFileInput(string? value)
        => (value ?? string.Empty)
            .Split(['\r', '\n', ';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(static file => NormalizeFileName(file, ".lst", string.Empty))
            .Where(static file => !string.IsNullOrWhiteSpace(file))
            .Distinct(StringComparer.OrdinalIgnoreCase);

    private static Control Field(string label, Control input)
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
