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
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;
using System.Xml.Linq;
using Khameleon.LibCore.Configuration;
using Khameleon.LibCore.Games;
using Khameleon.LibCore.UI;
using Khameleon.LibCore.IO;

namespace Konfig;

internal sealed class KonfigState : INotifyPropertyChanged
{
    private string _status = string.Empty;

    public KonfigState()
    {
        ConfigPath = ResolveDefaultConfigPath();
        AppRoot = ResolveApplicationRoot(ConfigPath);
        EmulatorDirectory = Path.Combine(AppRoot, "emulators");
        CategoryDirectory = Path.Combine(AppRoot, "categories");
        FilterDirectory = Path.Combine(AppRoot, "filters");
        SkinDirectory = Path.Combine(AppRoot, "skins");
        ListDirectory = Path.Combine(AppRoot, "lists");
        ImageDirectory = Path.Combine(AppRoot, "images");
        MovieDirectory = Path.Combine(AppRoot, "movies");
        ModelDirectory = Path.Combine(AppRoot, "models");
        SoundDirectory = Path.Combine(AppRoot, "sounds");
        FontDirectory = Path.Combine(AppRoot, "fonts");
        ShaderDirectory = Path.Combine(AppRoot, "shaders");
        AnimationDirectory = Path.Combine(AppRoot, "animations");
        DataDirectory = Path.Combine(AppRoot, "data");
        LoadConfig();
        RefreshLibraries();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public Params Config { get; } = new();

    public string ConfigPath
    {
        get; private set;
    }

    public string ConfigDirectory
        => Path.GetDirectoryName(ConfigPath) ?? Path.Combine(AppRoot, "config");

    public string AppRoot { get; }

    public string EmulatorDirectory { get; }

    public string CategoryDirectory { get; }

    public string FilterDirectory { get; }

    public string SkinDirectory { get; }

    public string ListDirectory { get; }

    public string ImageDirectory { get; }

    public string MovieDirectory { get; }

    public string ModelDirectory { get; }

    public string SoundDirectory { get; }

    public string FontDirectory { get; }

    public string ShaderDirectory { get; }

    public string AnimationDirectory { get; }

    public string DataDirectory { get; }

    public ObservableCollection<string> Skins { get; } = [];

    public ObservableCollection<string> Emulators { get; } = [];

    public ObservableCollection<string> Categories { get; } = [];

    public ObservableCollection<string> ConfigFiles { get; } = [];

    public string Status
    {
        get => _status;
        private set
        {
            if (!string.Equals(_status, value, StringComparison.Ordinal))
            {
                _status = value;
                OnPropertyChanged();
            }
        }
    }

    public void LoadConfig()
    {
        if (Config.Load(ConfigPath))
        {
            Status = $"Loaded {ConfigPath}";
        }
        else
        {
            Status = $"Created default configuration at {ConfigPath}";
        }

        Config.LoadLocalSettings(ConfigDirectory);
        ConfiguredPath.EmulatorsFolder = Config.EmulatorsFolder;

        OnPropertyChanged(nameof(Config));
    }

    public void SaveConfig()
    {
        Config.Save(ConfigPath);
        SaveLocalSettings();
        Status = $"Saved {ConfigPath}";
        RefreshConfigFiles();
        OnPropertyChanged(nameof(Config));
    }

    // The emulators folder is a machine setting, saved to config/local.kfg rather than the shared .kfg; it is
    // not part of CopyConfig either, so loading another configuration keeps this machine's value.
    private void SaveLocalSettings()
    {
        Config.SaveLocalSettings(ConfigDirectory);
        ConfiguredPath.EmulatorsFolder = Config.EmulatorsFolder;
    }

    public bool LoadConfigFile(string fileName, out string error)
    {
        if (!TryResolveScopedPath(ConfigDirectory, fileName, ".kfg", out string path, out string normalized, out error))
        {
            return false;
        }

        Params selected = new();
        if (!selected.Load(path))
        {
            error = $"{normalized} is not a valid Khameleon configuration.";
            return false;
        }

        CopyConfig(selected, Config);
        ConfigPath = path;
        Status = $"Loaded {ConfigPath}";
        RefreshLibraries();
        OnPropertyChanged(nameof(ConfigPath));
        OnPropertyChanged(nameof(ConfigDirectory));
        OnPropertyChanged(nameof(Config));
        return true;
    }

    public bool SaveConfigAs(string fileName, out string error)
    {
        if (!TryResolveScopedPath(ConfigDirectory, fileName, ".kfg", out string path, out string normalized, out error))
        {
            return false;
        }

        Config.Save(path);
        ConfigPath = path;
        SaveLocalSettings();
        Status = $"Saved configuration copy {normalized}";
        RefreshConfigFiles();
        OnPropertyChanged(nameof(ConfigPath));
        OnPropertyChanged(nameof(ConfigDirectory));
        OnPropertyChanged(nameof(Config));
        return true;
    }

    public bool TryImportConfig(string path, out string error)
    {
        error = string.Empty;
        Params imported = new();
        if (!imported.Load(path))
        {
            error = "Selected file is not a valid Khameleon configuration.";
            return false;
        }

        CopyConfig(imported, Config);
        Status = $"Imported {path}";
        RefreshLibraries();
        OnPropertyChanged(nameof(Config));
        return true;
    }

    public string RenderConfigSource()
    {
        return Config.ToXmlString();
    }

    public bool TryApplyConfigSource(string content, out string error)
    {
        if (!Params.TryLoadFromContent(content, out Params imported, out error))
        {
            return false;
        }

        CopyConfig(imported, Config);
        Status = "Configuration source applied. Save to keep these changes.";
        RefreshLibraries();
        OnPropertyChanged(nameof(Config));
        return true;
    }

    public List<string> ValidateConfig()
    {
        List<string> messages = [];
        AddRequiredFileValidation(messages, "Skin file", SkinDirectory, Config.SkinFile, ".skn");
        foreach (string dailySkin in Config.DailySkins)
        {
            AddRequiredFileValidation(messages, "Daily skin", SkinDirectory, dailySkin, ".skn");
        }

        foreach (string emulatorFile in GetDefaultAndSkinCatalogFiles("emulators", Config.DefaultEmulator))
        {
            if (AddRequiredFileValidation(messages, "Emulator", EmulatorDirectory, emulatorFile, ".emu"))
            {
                Emulator emulator = LoadEmulator(emulatorFile);
                if (!string.IsNullOrWhiteSpace(emulator.CategoryFilename))
                {
                    AddRequiredFileValidation(messages, $"Category referenced by {NormalizeFileName(emulatorFile, ".emu")}", CategoryDirectory, emulator.CategoryFilename, ".kat");
                }
            }
        }

        foreach (string categoryFile in GetDefaultAndSkinCatalogFiles("categories", Config.DefaultGameCategory))
        {
            string normalizedCategory = NormalizeFileName(categoryFile, ".kat");
            if (AddRequiredFileValidation(messages, "Category", CategoryDirectory, categoryFile, ".kat"))
            {
                GameCategory category = LoadCategory(categoryFile);
                AddOptionalFileValidation(messages, $"Game list for {normalizedCategory}", ListDirectory, category.GameListFilename, ".lst");
                AddOptionalFileValidation(messages, $"Filter for {normalizedCategory}", FilterDirectory, category.FilterFilename, ".flt");
                if (category.ListGenerationMethod == ListGenerationMethod.FromDat)
                {
                    AddOptionalFileValidation(messages, $"DAT source for {normalizedCategory}", DataDirectory, category.DatFilename, ".dat");
                }
                else if (category.ListGenerationMethod == ListGenerationMethod.FromXml)
                {
                    AddOptionalFileValidation(messages, $"XML source for {normalizedCategory}", DataDirectory, category.XmlFilename, ".xml");
                }
            }
        }

        AddDirectoryValidation(messages, "Misc images path", Config.MiscImagesPath);
        AddDirectoryValidation(messages, "Misc movies path", Config.MiscMoviesPath);
        AddDirectoryValidation(messages, "Default snaps path", Config.DefaultSnapsPath);
        AddDirectoryValidation(messages, "Default movies path", Config.DefaultMoviesPath);
        AddDirectoryValidation(messages, "Default titles path", Config.DefaultTitlesPath);
        AddDirectoryValidation(messages, "Default marquees path", Config.DefaultMarqueesPath);
        AddDirectoryValidation(messages, "Default models path", Config.DefaultModelsPath);

        if (Config.MainScreenXRes <= 0 || Config.MainScreenYRes <= 0)
        {
            messages.Add($"Main resolution should be positive. Current value: {Config.MainScreenXRes} x {Config.MainScreenYRes}.");
        }

        if (messages.Count == 0)
        {
            messages.Add("No configuration problems found.");
        }

        Status = messages.Count == 1 && messages[0].StartsWith("No ", StringComparison.Ordinal)
            ? "Configuration validated successfully."
            : $"Configuration validation found {messages.Count} item(s).";
        return messages;
    }

    public bool TryLoadSkin(string fileName, out Skin skin, out string content, out string error)
    {
        string path = Path.Combine(SkinDirectory, NormalizeFileName(fileName, ".skn"));
        return SkinEditorDocumentService.TryLoad(path, out skin, out content, out error);
    }

    public bool TryLoadSkinDocument(string fileName, out Skin skin, out XDocument document, out string content, out string error)
    {
        string path = Path.Combine(SkinDirectory, NormalizeFileName(fileName, ".skn"));
        return SkinEditorDocumentService.TryLoad(path, EditorCanvasWidth, EditorCanvasHeight, out skin, out document, out content, out error);
    }

    public bool TrySaveSkin(string fileName, string content, out Skin skin, out string savedContent, out string error)
    {
        string path = Path.Combine(SkinDirectory, NormalizeFileName(fileName, ".skn"));
        bool saved = SkinEditorDocumentService.TrySave(path, content, out skin, out savedContent, out error);
        if (saved)
        {
            RefreshLibraries();
            Status = $"Saved skin {Path.GetFileName(path)}";
        }

        return saved;
    }

    public bool TryParseSkinContent(string content, out Skin skin, out XDocument document, out string normalizedContent, out string error)
        => SkinEditorDocumentService.TryParseContent(content, EditorCanvasWidth, EditorCanvasHeight, out skin, out document, out normalizedContent, out error);

    public bool TrySaveSkinDocument(string fileName, Skin skin, XDocument document, out Skin savedSkin, out XDocument savedDocument, out string savedContent, out string error)
    {
        string path = Path.Combine(SkinDirectory, NormalizeFileName(fileName, ".skn"));
        bool saved = SkinEditorDocumentService.TrySave(path, skin, document, EditorCanvasWidth, EditorCanvasHeight, out savedSkin, out savedDocument, out savedContent, out error);
        if (saved)
        {
            RefreshLibraries();
            Status = $"Saved skin {Path.GetFileName(path)}";
        }

        return saved;
    }

    public bool TryRenderSkinDocument(Skin skin, XDocument document, out XDocument renderedDocument, out string renderedContent, out string error)
        => SkinEditorDocumentService.TryRender(skin, document, EditorCanvasWidth, EditorCanvasHeight, out renderedDocument, out renderedContent, out error);

    public int EditorCanvasWidth => Math.Max(1, Config.MainScreenXRes > 0 ? Config.MainScreenXRes : (int)SkinEditorCanvas.DefaultAspectWidth);

    public int EditorCanvasHeight => Math.Max(1, Config.MainScreenYRes > 0 ? Config.MainScreenYRes : (int)SkinEditorCanvas.DefaultAspectHeight);

    public void RefreshLibraries()
    {
        RefreshConfigFiles();
        Replace(Skins, GetScopedFileNames(SkinDirectory, ".skn"));
        Replace(Emulators, GetScopedFileNames(EmulatorDirectory, ".emu"));
        Replace(Categories, GetScopedFileNames(CategoryDirectory, ".kat"));
    }

    private void RefreshConfigFiles()
        => Replace(ConfigFiles, GetScopedFileNames(ConfigDirectory, ".kfg"));

    public List<string> GetFiles(string scope)
    {
        string normalizedScope = (scope ?? string.Empty).Trim().ToLowerInvariant();
        return normalizedScope switch
        {
            "skins" => GetScopedFileNames(SkinDirectory, ".skn"),
            "emulators" => GetScopedFileNames(EmulatorDirectory, ".emu"),
            "categories" => GetScopedFileNames(CategoryDirectory, ".kat"),
            "filters" => GetScopedFileNames(FilterDirectory, ".flt"),
            "lists" => GetScopedFileNames(ListDirectory, ".lst"),
            "images" => GetScopedRelativeFileNames(ImageDirectory, [".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp", ".svg"], recursive: true),
            "movies" => GetScopedRelativeFileNames(MovieDirectory, NormalizeExtensions(Config.MovieExtensions, [".avi", ".mpg", ".mpeg", ".mng", ".flv", ".gif", ".mp4", ".mov", ".mkv", ".webm"]), recursive: true),
            "models" => GetScopedRelativeFileNames(ModelDirectory, UIModel.ResolveLibraryExtensions(Config.ModelExtensions), recursive: true),
            "sounds" => GetScopedRelativeFileNames(SoundDirectory, [".wav", ".ogg", ".mp3", ".flac", ".mod", ".xm", ".it", ".s3m"], recursive: true),
            "fonts" => GetFontNames(),
            "shaders" => GetScopedRelativeFileNames(ShaderDirectory, [".hlsl", ".spv", ".shader"], recursive: true),
            "shaderdefinitions" => GetScopedRelativeFileNames(ShaderDirectory, [".shf"], recursive: true),
            "animationdefinitions" => GetScopedRelativeFileNames(AnimationDirectory, [".kan"], recursive: true),
            "soundmaps" => GetScopedRelativeFileNames(Path.Combine(AppRoot, "soundmaps"), [".smp"], recursive: true),
            "data" => GetScopedRelativeFileNames(DataDirectory, [".dat"], recursive: true),
            // controls.xml lives here too but is not MAME game data; it is read via "Use controls.xml".
            "xml" => GetScopedRelativeFileNames(DataDirectory, [".xml"], recursive: true)
                .Where(static name => !Path.GetFileName(name).Equals("controls.xml", StringComparison.OrdinalIgnoreCase))
                .ToList(),
            "executables" => GetExecutableCandidates(),
            "previewapps" => GetPreviewAppCandidates(),
            _ => []
        };
    }

    public Emulator LoadEmulator(string fileName)
    {
        Emulator emulator = new();
        string path = Path.Combine(EmulatorDirectory, NormalizeFileName(fileName, ".emu"));
        emulator.Load(path, loadSkinAndGameList: false);
        return emulator;
    }

    public void SaveEmulator(Emulator emulator)
    {
        string fileName = NormalizeFileName(emulator.EmulatorFilename, ".emu");
        if (string.IsNullOrWhiteSpace(fileName))
        {
            fileName = "emulator.emu";
        }

        emulator.Save(Path.Combine(EmulatorDirectory, fileName));
        if (string.IsNullOrWhiteSpace(Config.DefaultEmulator))
        {
            Config.DefaultEmulator = fileName;
        }
        RefreshLibraries();
        Status = $"Saved emulator {fileName}";
    }

    public string RenderEmulatorSource(Emulator emulator)
    {
        return emulator.ToXmlString(NormalizeFileName(emulator.EmulatorFilename, ".emu"));
    }

    public bool TryApplyEmulatorSource(string content, string fallbackFileName, out Emulator emulator, out string error)
    {
        string fileName = NormalizeFileName(fallbackFileName, ".emu");
        if (string.IsNullOrWhiteSpace(fileName))
        {
            fileName = "emulator.emu";
        }

        return Emulator.TryLoadFromContent(content, fileName, out emulator, out error);
    }

    public bool DeleteEmulator(string fileName, out string error)
    {
        if (!TryResolveScopedPath(EmulatorDirectory, fileName, ".emu", out string path, out string normalized, out error))
        {
            return false;
        }

        if (File.Exists(path))
        {
            File.Delete(path);
        }

        if (string.Equals(NormalizeFileName(Config.DefaultEmulator, ".emu"), normalized, StringComparison.OrdinalIgnoreCase))
        {
            Config.DefaultEmulator = GetScopedFileNames(EmulatorDirectory, ".emu")
                .FirstOrDefault(file => !string.Equals(file, normalized, StringComparison.OrdinalIgnoreCase))
                ?? string.Empty;
        }
        RefreshLibraries();
        Status = $"Removed emulator {normalized}";
        return true;
    }

    public GameCategory LoadCategory(string fileName)
    {
        GameCategory category = new();
        string path = Path.Combine(CategoryDirectory, NormalizeFileName(fileName, ".kat"));
        category.Load(path);
        return category;
    }

    public string LoadCategoryFilterText(GameCategory category)
    {
        string filterFile = NormalizeFileName(category.FilterFilename, ".flt");
        if (string.IsNullOrWhiteSpace(filterFile))
        {
            filterFile = Path.GetFileNameWithoutExtension(category.CategoryFilename) + ".flt";
        }

        string path = Path.Combine(FilterDirectory, filterFile);
        return File.Exists(path)
            ? File.ReadAllText(path)
            : "select * from gamedata;";
    }

    public void SaveCategory(GameCategory category)
    {
        string fileName = NormalizeFileName(category.CategoryFilename, ".kat");
        if (string.IsNullOrWhiteSpace(fileName))
        {
            fileName = "category.kat";
        }

        category.Save(Path.Combine(CategoryDirectory, fileName));
        if (string.IsNullOrWhiteSpace(Config.DefaultGameCategory))
        {
            Config.DefaultGameCategory = fileName;
        }
        RefreshLibraries();
        Status = $"Saved category {fileName}";
    }

    public string RenderCategorySource(GameCategory category)
    {
        return category.ToXmlString(NormalizeFileName(category.CategoryFilename, ".kat"));
    }

    public bool TryApplyCategorySource(string content, string fallbackFileName, out GameCategory category, out string error)
    {
        string fileName = NormalizeFileName(fallbackFileName, ".kat");
        if (string.IsNullOrWhiteSpace(fileName))
        {
            fileName = "category.kat";
        }

        return GameCategory.TryLoadFromContent(content, fileName, out category, out error);
    }

    public bool DeleteCategory(string fileName, out string error)
    {
        if (!TryResolveScopedPath(CategoryDirectory, fileName, ".kat", out string path, out string normalized, out error))
        {
            return false;
        }

        string filterFile = string.Empty;
        if (File.Exists(path))
        {
            GameCategory category = new();
            if (category.Load(path))
            {
                filterFile = NormalizeFileName(category.FilterFilename, ".flt");
            }

            File.Delete(path);
        }

        if (!string.IsNullOrWhiteSpace(filterFile)
            && TryResolveScopedPath(FilterDirectory, filterFile, ".flt", out string filterPath, out _, out _)
            && File.Exists(filterPath))
        {
            File.Delete(filterPath);
        }

        if (string.Equals(NormalizeFileName(Config.DefaultGameCategory, ".kat"), normalized, StringComparison.OrdinalIgnoreCase))
        {
            Config.DefaultGameCategory = GetScopedFileNames(CategoryDirectory, ".kat")
                .FirstOrDefault(file => !string.Equals(file, normalized, StringComparison.OrdinalIgnoreCase))
                ?? string.Empty;
        }
        RefreshLibraries();
        Status = $"Removed category {normalized}";
        return true;
    }

    public void SaveCategoryFilterText(GameCategory category, string filterText)
    {
        string filterFile = NormalizeFileName(category.FilterFilename, ".flt");
        if (string.IsNullOrWhiteSpace(filterFile))
        {
            filterFile = Path.GetFileNameWithoutExtension(category.CategoryFilename) + ".flt";
            category.FilterFilename = filterFile;
        }

        Directory.CreateDirectory(FilterDirectory);
        File.WriteAllText(Path.Combine(FilterDirectory, filterFile), filterText ?? string.Empty, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        Status = $"Saved category filter {filterFile}";
    }

    public CategoryListGenerationResult GenerateCategoryList(GameCategory category)
    {
        CategoryListGenerationResult result = new CategoryListGenerationService(this).Generate(category);
        Status = result.Succeeded
            ? $"Generated game list {Path.GetFileName(result.OutputFile)}"
            : result.Message;
        return result;
    }

    public CategoryListGenerationResult CreateUnifiedGameList(GameCategory category, IEnumerable<string> listFiles)
    {
        CategoryListGenerationResult result = new();
        try
        {
            string categoryFile = NormalizeFileName(category.CategoryFilename, ".kat");
            string categoryBaseName = Path.GetFileNameWithoutExtension(categoryFile);
            if (string.IsNullOrWhiteSpace(categoryBaseName))
            {
                categoryBaseName = "newcategory";
            }

            string outputListFile = NormalizeFileName(category.GameListFilename, ".lst");
            if (string.IsNullOrWhiteSpace(outputListFile))
            {
                outputListFile = categoryBaseName + ".lst";
            }

            List<string> sources = NormalizeList(listFiles, ".lst").ToList();
            if (sources.Count < 2)
            {
                result.Succeeded = false;
                result.Message = "Choose at least two source list files.";
                result.OutputFile = Path.Combine(ListDirectory, outputListFile);
                return result;
            }

            GameList unified = new()
            {
                GameListFilename = outputListFile,
                FilterFilename = NormalizeFileName(category.FilterFilename, ".flt")
            };

            foreach (string sourceFile in sources)
            {
                if (!TryResolveScopedPath(ListDirectory, sourceFile, ".lst", out string sourcePath, out _, out string error))
                {
                    result.Succeeded = false;
                    result.Message = error;
                    result.OutputFile = Path.Combine(ListDirectory, outputListFile);
                    return result;
                }

                GameList source = new();
                if (!source.Load(sourcePath))
                {
                    result.Succeeded = false;
                    result.Message = $"Could not load list {sourceFile}.";
                    result.OutputFile = Path.Combine(ListDirectory, outputListFile);
                    return result;
                }

                unified.AppendFrom(source);
            }

            unified.GameListFilename = outputListFile;
            string outputPath = Path.Combine(ListDirectory, outputListFile);
            Directory.CreateDirectory(ListDirectory);
            bool saved = unified.Save(outputPath);
            result.Succeeded = saved;
            result.OutputFile = outputPath;
            result.Message = saved
                ? $"Unified game list created with {unified.Items.Count} games."
                : "Could not save unified game list.";
            Status = result.Succeeded ? result.Message : result.Message;
            return result;
        }
        catch (Exception ex)
        {
            result.Succeeded = false;
            result.ExitCode = -1;
            result.Message = ex.Message;
            Status = result.Message;
            return result;
        }
    }

    public void SaveConfigLibraryLists(IEnumerable<string> emulators, IEnumerable<string> categories)
    {
        Config.DefaultEmulator = NormalizeList(emulators, ".emu").FirstOrDefault() ?? string.Empty;
        Config.DefaultGameCategory = NormalizeList(categories, ".kat").FirstOrDefault() ?? string.Empty;
        SaveConfig();
    }

    public bool DeleteSkin(string fileName, out string error)
    {
        if (!TryResolveScopedPath(SkinDirectory, fileName, ".skn", out string path, out string normalized, out error))
        {
            return false;
        }

        if (File.Exists(path))
        {
            File.Delete(path);
        }

        RefreshLibraries();
        Status = $"Removed skin {normalized}";
        return true;
    }

    private static void Replace(ObservableCollection<string> collection, IEnumerable<string> values)
    {
        collection.Clear();
        foreach (string value in values)
        {
            collection.Add(value);
        }
    }

    private static void ReplaceList(List<string> target, IEnumerable<string> values)
    {
        target.Clear();
        target.AddRange(values);
    }

    private static void AddUnique(List<string> target, string value)
    {
        string normalized = (value ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(normalized)
            || target.Any(existing => string.Equals(existing, normalized, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        target.Add(normalized);
    }

    private static IEnumerable<string> NormalizeList(IEnumerable<string> values, string extension)
    {
        return values
            .Select(value => NormalizeFileName(value, extension))
            .Where(static value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private IEnumerable<string> GetDefaultAndSkinCatalogFiles(string scope, string defaultFile)
    {
        string extension = string.Equals(scope, "emulators", StringComparison.OrdinalIgnoreCase) ? ".emu" : ".kat";
        HashSet<string> files = new(StringComparer.OrdinalIgnoreCase);
        string normalizedDefault = NormalizeFileName(defaultFile, extension);
        if (!string.IsNullOrWhiteSpace(normalizedDefault))
        {
            files.Add(normalizedDefault);
        }

        foreach (string skinFile in GetScopedFileNames(SkinDirectory, ".skn"))
        {
            if (!TryLoadSkin(skinFile, out Skin skin, out _, out _))
            {
                continue;
            }

            IEnumerable<string> skinCatalog = string.Equals(scope, "emulators", StringComparison.OrdinalIgnoreCase)
                ? skin.Emulators
                : skin.GameCategories;
            foreach (string file in skinCatalog)
            {
                string normalized = NormalizeFileName(file, extension);
                if (!string.IsNullOrWhiteSpace(normalized))
                {
                    files.Add(normalized);
                }
            }
        }

        return files;
    }

    private static void CopyConfig(Params source, Params target)
    {
        target.DefaultEmulator = source.DefaultEmulator;
        target.DefaultGameCategory = source.DefaultGameCategory;
        ReplaceList(target.ImageExtensions, source.ImageExtensions);
        ReplaceList(target.MovieExtensions, source.MovieExtensions);
        ReplaceList(target.ModelExtensions, source.ModelExtensions);
        target.ModelExtensionOrder = source.ModelExtensionOrder;
        target.DefaultSnapsPath = source.DefaultSnapsPath;
        target.DefaultMoviesPath = source.DefaultMoviesPath;
        target.DefaultTitlesPath = source.DefaultTitlesPath;
        target.DefaultMarqueesPath = source.DefaultMarqueesPath;
        target.DefaultCabinetsPath = source.DefaultCabinetsPath;
        target.DefaultFlyersPath = source.DefaultFlyersPath;
        target.DefaultCpanelsPath = source.DefaultCpanelsPath;
        target.DefaultBezelsPath = source.DefaultBezelsPath;
        target.DefaultBoxartsPath = source.DefaultBoxartsPath;
        target.DefaultCoversPath = source.DefaultCoversPath;
        target.DefaultControlsPath = source.DefaultControlsPath;
        target.DefaultModelsPath = source.DefaultModelsPath;
        target.MiscImagesPath = source.MiscImagesPath;
        target.MiscMoviesPath = source.MiscMoviesPath;
        target.EmulatorLogosPath = source.EmulatorLogosPath;
        target.EmulatorDemoMoviesPath = source.EmulatorDemoMoviesPath;
        target.EmulatorImageOther1Path = source.EmulatorImageOther1Path;
        target.EmulatorImageOther2Path = source.EmulatorImageOther2Path;
        target.EmulatorImageOther3Path = source.EmulatorImageOther3Path;
        target.EmulatorImageOther4Path = source.EmulatorImageOther4Path;
        target.EmulatorMovieOther1Path = source.EmulatorMovieOther1Path;
        target.EmulatorMovieOther2Path = source.EmulatorMovieOther2Path;
        target.EmulatorMovieOther3Path = source.EmulatorMovieOther3Path;
        target.EmulatorMovieOther4Path = source.EmulatorMovieOther4Path;
        target.EmulatorMovieOverlayPath = source.EmulatorMovieOverlayPath;
        target.CategoryLogosPath = source.CategoryLogosPath;
        target.CategoryDemoMoviesPath = source.CategoryDemoMoviesPath;
        target.CategoryImageOther1Path = source.CategoryImageOther1Path;
        target.CategoryImageOther2Path = source.CategoryImageOther2Path;
        target.CategoryImageOther3Path = source.CategoryImageOther3Path;
        target.CategoryImageOther4Path = source.CategoryImageOther4Path;
        target.CategoryMovieOther1Path = source.CategoryMovieOther1Path;
        target.CategoryMovieOther2Path = source.CategoryMovieOther2Path;
        target.CategoryMovieOther3Path = source.CategoryMovieOther3Path;
        target.CategoryMovieOther4Path = source.CategoryMovieOther4Path;
        target.CategoryMovieOverlayPath = source.CategoryMovieOverlayPath;
        target.ScreenSaverFileName = source.ScreenSaverFileName;
        target.IntroVideoFilename = source.IntroVideoFilename;
        target.ExitVideoFilename = source.ExitVideoFilename;
        target.LaunchVideoFilename = source.LaunchVideoFilename;
        target.SystemFontPath = source.SystemFontPath;
        target.LaunchStateExtraMilliseconds = source.LaunchStateExtraMilliseconds;
        target.UseIntroVideo = source.UseIntroVideo;
        target.UseExitVideo = source.UseExitVideo;
        target.UseLaunchVideo = source.UseLaunchVideo;
        target.UseScreenSaver = source.UseScreenSaver;
        target.UseOsScreenSaver = source.UseOsScreenSaver;
        target.HideTaskBar = source.HideTaskBar;
        target.HideMouse = source.HideMouse;
        target.UseArcadeModes = source.UseArcadeModes;
        target.UnifiedGameList = source.UnifiedGameList;
        target.Fullscreen = source.Fullscreen;
        target.WindowMode = source.WindowMode;
        target.ListWraparound = source.ListWraparound;
        target.LogExceptions = source.LogExceptions;
        target.DebugImages = source.DebugImages;
        target.UseSnapForMovie = source.UseSnapForMovie;
        target.UseMovieForSnap = source.UseMovieForSnap;
        target.SuppressGameplaySound = source.SuppressGameplaySound;
        target.MuteAllSound = source.MuteAllSound;
        target.PauseVideoWhenLoseFocus = source.PauseVideoWhenLoseFocus;
        target.VsyncMode = source.VsyncMode;
        target.UseAntialiasing = source.UseAntialiasing;
        target.UseMultipleCores = source.UseMultipleCores;
        target.ModelWireframeOnly = source.ModelWireframeOnly;
        target.ModelFirstSegmentDiagnostic = source.ModelFirstSegmentDiagnostic;
        target.InvertYCoordinates = source.InvertYCoordinates;
        target.UseTextureRectangles = source.UseTextureRectangles;
        target.UseNpotTextures = source.UseNpotTextures;
        target.ExternalMaskSupported = source.ExternalMaskSupported;
        target.MainScreenXRes = source.MainScreenXRes;
        target.MainScreenYRes = source.MainScreenYRes;
        target.MainScreenZRes = source.MainScreenZRes;
        target.StartupXRes = source.StartupXRes;
        target.StartupYRes = source.StartupYRes;
        target.SecondScreenXRes = source.SecondScreenXRes;
        target.SecondScreenYRes = source.SecondScreenYRes;
        target.InputRepeatDelay = source.InputRepeatDelay;
        target.ScreenSaverDelay = source.ScreenSaverDelay;
        target.MovieDelay = source.MovieDelay;
        target.KeepGraphicDistance = source.KeepGraphicDistance;
        target.LogLevel = source.LogLevel;
        target.DebugFFMpeg = source.DebugFFMpeg;
        target.DebugScreen = source.DebugScreen;
        target.DebugSound = source.DebugSound;
        target.DebugSkin = source.DebugSkin;
        target.DebugXml = source.DebugXml;
        target.DebugFonts = source.DebugFonts;
        target.DebugDisplay = source.DebugDisplay;
        target.DebugMemory = source.DebugMemory;
        target.DebugFiles = source.DebugFiles;
        target.DebugScene = source.DebugScene;
        target.DebugInput = source.DebugInput;
        target.DebugAnimations = source.DebugAnimations;
        target.DebugShaders = source.DebugShaders;
        target.DebugCaptureFrames = source.DebugCaptureFrames;
        target.DebugCapturePath = source.DebugCapturePath;
        target.DebugModels = source.DebugModels;
        target.DebugParticleSystem = source.DebugParticleSystem;
        target.DebugLaunch = source.DebugLaunch;
        target.DrawGrid = source.DrawGrid;
        target.DrawFps = source.DrawFps;
        target.CurrentRenderingPrimitive = source.CurrentRenderingPrimitive;
        target.SkinFile = source.SkinFile;
        ReplaceList(target.DailySkins, source.DailySkins);
        target.CategoryFile = source.CategoryFile;
        target.RomName = source.RomName;
        target.AppName = source.AppName;
        target.PreviewApp = source.PreviewApp;
        target.PreviewMode = source.PreviewMode;
    }

    private static List<string> GetScopedFileNames(string directory, string extension)
    {
        Directory.CreateDirectory(directory);
        return Directory
            .EnumerateFiles(directory, "*" + extension, CaseInsensitivePath.PatternOptions())
            .Select(Path.GetFileName)
            .Where(static name => !string.IsNullOrWhiteSpace(name))
            .Cast<string>()
            .OrderBy(static name => name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static List<string> GetScopedRelativeFileNames(string directory, IReadOnlyList<string> extensions, bool recursive)
    {
        Directory.CreateDirectory(directory);
        HashSet<string> allowedExtensions = new(StringComparer.OrdinalIgnoreCase);
        foreach (string extension in extensions)
        {
            if (string.IsNullOrWhiteSpace(extension))
            {
                continue;
            }

            allowedExtensions.Add(extension.StartsWith(".", StringComparison.Ordinal) ? extension : "." + extension);
        }

        SearchOption searchOption = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
        List<string> relativePaths = [];
        foreach (string filePath in Directory.EnumerateFiles(directory, "*", searchOption))
        {
            if (!allowedExtensions.Contains(Path.GetExtension(filePath)))
            {
                continue;
            }

            relativePaths.Add(Path.GetRelativePath(directory, filePath)
                .Replace(Path.DirectorySeparatorChar, '/')
                .Replace(Path.AltDirectorySeparatorChar, '/'));
        }

        return relativePaths
            .OrderBy(static value => value, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static IReadOnlyList<string> NormalizeExtensions(IReadOnlyList<string> configuredExtensions, IReadOnlyList<string> fallback)
    {
        List<string> normalized = configuredExtensions
            .Where(static extension => !string.IsNullOrWhiteSpace(extension))
            .Select(static extension => extension.Trim())
            .Select(static extension => extension.StartsWith(".", StringComparison.Ordinal) ? extension : "." + extension)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return normalized.Count == 0 ? fallback : normalized;
    }

    private List<string> GetFontNames()
    {
        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
        string[] roots =
        [
            FontDirectory,
            Environment.GetFolderPath(Environment.SpecialFolder.Fonts)
        ];
        string[] extensions = [".ttf", ".otf", ".ttc", ".fon", ".fnt"];

        foreach (string root in roots.Where(static value => !string.IsNullOrWhiteSpace(value)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(root))
            {
                continue;
            }

            foreach (string extension in extensions)
            {
                foreach (string file in Directory.EnumerateFiles(root, "*" + extension, CaseInsensitivePath.PatternOptions()))
                {
                    string name = Path.GetFileNameWithoutExtension(file).Trim();
                    if (!string.IsNullOrWhiteSpace(name))
                    {
                        names.Add(name);
                    }
                }
            }
        }

        return names.OrderBy(static value => value, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private List<string> GetExecutableCandidates()
    {
        HashSet<string> candidates = new(StringComparer.OrdinalIgnoreCase);
        string[] roots =
        [
            AppRoot,
            Path.Combine(AppRoot, "emulators"),
            Path.Combine(AppRoot, "mame"),
            Path.Combine(AppRoot, "bin")
        ];

        foreach (string root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(root))
            {
                continue;
            }

            foreach (string executablePath in Directory.EnumerateFiles(root, "*", SearchOption.TopDirectoryOnly))
            {
                string extension = Path.GetExtension(executablePath);
                if (!string.IsNullOrWhiteSpace(extension) && !string.Equals(extension, ".exe", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string displayPath = executablePath.StartsWith(AppRoot, StringComparison.OrdinalIgnoreCase)
                    ? Path.GetRelativePath(AppRoot, executablePath)
                    : executablePath;
                candidates.Add(displayPath
                    .Replace(Path.DirectorySeparatorChar, '/')
                    .Replace(Path.AltDirectorySeparatorChar, '/'));
            }
        }

        return candidates
            .OrderBy(static value => value, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private List<string> GetPreviewAppCandidates()
    {
        HashSet<string> candidates = new(GetExecutableCandidates(), StringComparer.OrdinalIgnoreCase);
        AddPreviewCandidate(candidates, Config.PreviewApp);

        string[] roots =
        [
            Path.Combine(AppRoot, "src", "Khameleon", "bin", "Debug", "net10.0"),
            Path.Combine(AppRoot, "src", "Khameleon", "bin", "Release", "net10.0"),
            Path.Combine(AppRoot, "src", "Khameleon")
        ];

        string[] fileNames = ["Khameleon.exe", "Khameleon", "Khameleon.dll", "Khameleon.csproj"];
        foreach (string root in roots)
        {
            foreach (string fileName in fileNames)
            {
                AddPreviewCandidate(candidates, Path.Combine(root, fileName));
            }
        }

        return candidates
            .OrderBy(static value => value, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private void AddPreviewCandidate(HashSet<string> candidates, string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        string candidate = Path.IsPathRooted(path)
            ? path
            : Path.Combine(AppRoot, path);
        if (!File.Exists(candidate))
        {
            return;
        }

        string displayPath = candidate.StartsWith(AppRoot, StringComparison.OrdinalIgnoreCase)
            ? Path.GetRelativePath(AppRoot, candidate)
            : candidate;
        candidates.Add(displayPath
            .Replace(Path.DirectorySeparatorChar, '/')
            .Replace(Path.AltDirectorySeparatorChar, '/'));
    }

    private static string NormalizeFileName(string fileName, string extension)
    {
        string normalized = Path.GetFileName((fileName ?? string.Empty).Trim());
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return string.Empty;
        }

        return normalized.EndsWith(extension, StringComparison.OrdinalIgnoreCase)
            ? normalized
            : normalized + extension;
    }

    private static bool TryResolveScopedPath(
        string directory,
        string fileName,
        string extension,
        out string path,
        out string normalizedName,
        out string error)
    {
        path = string.Empty;
        normalizedName = NormalizeFileName(fileName, extension);
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedName))
        {
            error = "File name is required.";
            return false;
        }

        string root = Path.GetFullPath(directory);
        string candidate = Path.GetFullPath(Path.Combine(root, normalizedName));
        string relative = Path.GetRelativePath(root, candidate);
        if (relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative))
        {
            error = "File is outside the expected directory.";
            return false;
        }

        Directory.CreateDirectory(root);
        path = candidate;
        return true;
    }

    private static bool AddRequiredFileValidation(List<string> messages, string label, string directory, string fileName, string extension)
    {
        string normalized = NormalizeFileName(fileName, extension);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            messages.Add($"{label} is not set.");
            return false;
        }

        string path = Path.Combine(directory, normalized);
        if (!File.Exists(path))
        {
            messages.Add($"{label} not found: {normalized}");
            return false;
        }

        return true;
    }

    private static void AddOptionalFileValidation(List<string> messages, string label, string directory, string fileName, string extension)
    {
        string normalized = NormalizeFileName(fileName, extension);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return;
        }

        string path = Path.Combine(directory, normalized);
        if (!File.Exists(path))
        {
            messages.Add($"{label} not found: {normalized}");
        }
    }

    private void AddDirectoryValidation(List<string> messages, string label, string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return;
        }

        string path = Path.IsPathRooted(relativePath)
            ? relativePath
            : Path.Combine(AppRoot, relativePath);
        if (!Directory.Exists(path))
        {
            messages.Add($"{label} directory not found: {relativePath}");
        }
    }

    private static string ResolveDefaultConfigPath()
    {
        string[] roots =
        [
            Directory.GetCurrentDirectory(),
            AppContext.BaseDirectory
        ];

        foreach (string root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            DirectoryInfo? current = new(root);
            while (current is not null)
            {
                string candidate = Path.Combine(current.FullName, "config", "khameleon.kfg");
                if (File.Exists(candidate))
                {
                    return candidate;
                }

                current = current.Parent;
            }
        }

        return Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "config", "khameleon.kfg"));
    }

    private static string ResolveApplicationRoot(string configPath)
    {
        string configDirectory = Path.GetDirectoryName(configPath) ?? Directory.GetCurrentDirectory();
        DirectoryInfo? parent = Directory.GetParent(configDirectory);
        return parent?.FullName ?? Directory.GetCurrentDirectory();
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
