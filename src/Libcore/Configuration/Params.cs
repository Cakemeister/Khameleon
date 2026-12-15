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
using System.Xml.Linq;
using Khameleon.LibCore.IO;

namespace Khameleon.LibCore.Configuration;

public class Params
{
    public string DefaultEmulator { get; set; } = "mame.emu";
    public string DefaultGameCategory { get; set; } = "allgames.kat";
    public List<string> ImageExtensions { get; set; } = ["png", "jpg", "tga", "bmp", "gif", "webp", "svg", "lbm", "psd"];
    public List<string> MovieExtensions { get; set; } = ["avi", "mpg", "mpeg", "mng", "flv", "gif"];
    public List<string> ModelExtensions
    {
        get; set;
    } =
    [
        "obj",
        "3ds",
        "w3d"
    ];
    // All supported model formats, a game's own .obj first, then .3ds, then .w3d.
    public string ModelExtensionOrder { get; set; } = "obj,3ds,w3d";
    public string DefaultSnapsPath { get; set; } = Path.Combine("images", "snaps");
    public string DefaultMoviesPath { get; set; } = "movies";
    public string DefaultTitlesPath { get; set; } = Path.Combine("images", "titles");
    public string DefaultMarqueesPath { get; set; } = Path.Combine("images", "marquees");
    public string DefaultCabinetsPath { get; set; } = Path.Combine("images", "cabinets");
    public string DefaultFlyersPath { get; set; } = Path.Combine("images", "flyers");
    public string DefaultCpanelsPath { get; set; } = Path.Combine("images", "cpanels");
    public string DefaultBezelsPath { get; set; } = Path.Combine("images", "bezels");
    public string DefaultBoxartsPath { get; set; } = Path.Combine("images", "boxarts");
    public string DefaultCoversPath { get; set; } = Path.Combine("images", "covers");
    public string DefaultControlsPath { get; set; } = Path.Combine("images", "controls");
    public string DefaultModelsPath { get; set; } = "models";
    public string MiscImagesPath { get; set; } = Path.Combine("images", "misc");
    public string MiscMoviesPath { get; set; } = "movies";
    public string EmulatorLogosPath { get; set; } = Path.Combine("images", "emulators");
    public string EmulatorDemoMoviesPath { get; set; } = Path.Combine("movies", "emulators");
    public string EmulatorImageOther1Path { get; set; } = Path.Combine("images", "emulators");
    public string EmulatorImageOther2Path { get; set; } = Path.Combine("images", "emulators");
    public string EmulatorImageOther3Path { get; set; } = Path.Combine("images", "emulators");
    public string EmulatorImageOther4Path { get; set; } = Path.Combine("images", "emulators");
    public string EmulatorMovieOther1Path { get; set; } = Path.Combine("movies", "emulators");
    public string EmulatorMovieOther2Path { get; set; } = Path.Combine("movies", "emulators");
    public string EmulatorMovieOther3Path { get; set; } = Path.Combine("movies", "emulators");
    public string EmulatorMovieOther4Path { get; set; } = Path.Combine("movies", "emulators");
    public string EmulatorMovieOverlayPath { get; set; } = Path.Combine("movies", "emulators");
    public string CategoryLogosPath { get; set; } = Path.Combine("images", "categories");
    public string CategoryDemoMoviesPath { get; set; } = Path.Combine("movies", "categories");
    public string CategoryImageOther1Path { get; set; } = Path.Combine("images", "categories");
    public string CategoryImageOther2Path { get; set; } = Path.Combine("images", "categories");
    public string CategoryImageOther3Path { get; set; } = Path.Combine("images", "categories");
    public string CategoryImageOther4Path { get; set; } = Path.Combine("images", "categories");
    public string CategoryMovieOther1Path { get; set; } = Path.Combine("movies", "categories");
    public string CategoryMovieOther2Path { get; set; } = Path.Combine("movies", "categories");
    public string CategoryMovieOther3Path { get; set; } = Path.Combine("movies", "categories");
    public string CategoryMovieOther4Path { get; set; } = Path.Combine("movies", "categories");
    public string CategoryMovieOverlayPath { get; set; } = Path.Combine("movies", "categories");
    public string ScreenSaverFileName { get; set; } = string.Empty;
    public string IntroVideoFilename { get; set; } = string.Empty;
    public string ExitVideoFilename { get; set; } = string.Empty;
    public string LaunchVideoFilename { get; set; } = string.Empty;
    public string SystemFontPath { get; set; } = string.Empty;

    // The folder holding this machine's emulators, which {emulators} in .emu files stands for. It differs between
    // machines, so it lives in config/local.kfg (see LoadLocalSettings), never in the shared khameleon.kfg.
    public string EmulatorsFolder { get; set; } = string.Empty;

    public const string LocalSettingsFileName = "local.kfg";
    public int LaunchStateExtraMilliseconds
    {
        get; set;
    }
    public bool UseIntroVideo
    {
        get; set;
    }
    public bool UseExitVideo
    {
        get; set;
    }
    public bool UseLaunchVideo
    {
        get; set;
    }
    public bool UseScreenSaver
    {
        get; set;
    }
    public bool ScreenSaverRunning
    {
        get; set;
    }
    public bool UseOsScreenSaver
    {
        get; set;
    }
    public bool HideTaskBar
    {
        get; set;
    }
    public bool HideMouse { get; set; } = true;
    public bool Paused
    {
        get; set;
    }
    public bool UseArcadeModes
    {
        get; set;
    }
    public bool UnifiedGameList
    {
        get; set;
    }
    public bool Fullscreen { get; set; } = true;
    public WindowMode WindowMode { get; set; } = WindowMode.FullScreen;
    public bool ListWraparound { get; set; } = true;
    public bool LogExceptions
    {
        get; set;
    }
    public int DebugImages
    {
        get; set;
    }
    public bool UseSnapForMovie
    {
        get; set;
    }
    public bool UseMovieForSnap
    {
        get; set;
    }
    public bool SuppressGameplaySound
    {
        get; set;
    }
    public bool MuteAllSound
    {
        get; set;
    }
    public bool PauseVideoWhenLoseFocus { get; set; } = true;
    public VsyncMode VsyncMode { get; set; } = VsyncMode.Frequency;
    public bool UseAntialiasing { get; set; } = true;
    public bool UseMultipleCores { get; set; } = true;
    public bool ModelWireframeOnly
    {
        get; set;
    }
    private int _modelFirstSegmentDiagnostic;
    public int ModelFirstSegmentDiagnostic
    {
        get => _modelFirstSegmentDiagnostic;
        set => _modelFirstSegmentDiagnostic = Math.Clamp(value, 0, 6);
    }
    public bool InvertYCoordinates
    {
        get; set;
    }
    public bool UseTextureRectangles
    {
        get; set;
    }
    public bool UseNpotTextures
    {
        get; set;
    }
    public bool ExternalMaskSupported
    {
        get; set;
    }
    public bool ExitFlag
    {
        get; set;
    }
    public int MainScreenXRes { get; set; } = 800;
    public int MainScreenYRes { get; set; } = 600;
    public int MainScreenZRes { get; set; } = 256;
    public int StartupXRes
    {
        get; set;
    }
    public int StartupYRes
    {
        get; set;
    }
    public int SecondScreenXRes { get; set; } = 640;
    public int SecondScreenYRes { get; set; } = 480;
    public int InputRepeatDelay { get; set; } = 125;
    public int ScreenSaverDelay { get; set; } = 20;
    public int MovieDelay { get; set; } = 100;
    public int KeepGraphicDistance { get; set; } = 10;
    public int LogLevel
    {
        get; set;
    }
    public int DebugFFMpeg
    {
        get; set;
    }
    public int DebugScreen
    {
        get; set;
    }
    public int DebugSound
    {
        get; set;
    }
    public int DebugSkin
    {
        get; set;
    }
    public int DebugXml
    {
        get; set;
    }
    public int DebugFonts
    {
        get; set;
    }
    public int DebugDisplay
    {
        get; set;
    }
    public int DebugMemory
    {
        get; set;
    }
    public int DebugFiles
    {
        get; set;
    }
    public int DebugScene
    {
        get; set;
    }
    public int DebugInput
    {
        get; set;
    }
    public int DebugAnimations
    {
        get; set;
    }
    public int DebugShaders
    {
        get; set;
    }
    public int DebugCaptureFrames
    {
        get; set;
    }
    public string DebugCapturePath { get; set; } = Path.Combine("debug-captures");
    public string MngWritePath { get; set; } = string.Empty;
    public int DebugModels
    {
        get; set;
    }
    public int DebugParticleSystem
    {
        get; set;
    }
    public int DebugLaunch
    {
        get; set;
    }
    public int DrawGrid
    {
        get; set;
    }
    public int DrawFps
    {
        get; set;
    }
    public int CurrentRenderingPrimitive { get; set; } = -1;
    // Set only by the command line (-resolution) for this run; never read from or saved to the configuration file.
    public string OverrideResolution { get; set; } = string.Empty;
    public string SkinFile { get; set; } = "khameleon.skn";

    // A rotation of skins, one per day: when the list is set, the frontend starts on the skin GetDailySkin picks for
    // today instead of SkinFile. An empty list keeps SkinFile.
    public List<string> DailySkins { get; set; } = [];
    public string CategoryFile { get; set; } = string.Empty;
    public string RomName { get; set; } = string.Empty;
    public string AppName { get; set; } = "Khameleon";
    public string PreviewApp { get; set; } = GetDefaultPreviewApp();
    public bool PreviewMode
    {
        get; set;
    }
    public ApplicationState AppState { get; set; } = ApplicationState.Startup;
    public DateTimeOffset? AppStartTimeUtc
    {
        get; set;
    }
    public DateTimeOffset? FirstFrameTimeUtc
    {
        get; set;
    }
    public bool Load(string fileName)
    {
        if (!CaseInsensitivePath.TryResolveFile(fileName, out fileName))
        {
            return false;
        }

        XDocument document = XDocument.Load(fileName);
        XElement? root = document.Element("Khameleon");
        if (root is null)
        {
            return false;
        }

        SkinFile = ReadString(root, "Skinfile", SkinFile);

        // Always replaced, so loading a configuration without a rotation into these settings clears the old one.
        ReplaceList(DailySkins, ReadList(root, "DailySkins", "Skin"));
        CategoryFile = ReadString(root, "CategoryFile", CategoryFile);
        RomName = ReadString(root, "RomName", RomName);
        AppName = ReadString(root, "AppName", AppName);
        PreviewApp = ReadString(root, "PreviewApp", PreviewApp);
        MainScreenXRes = ReadInt(root, "XRes", MainScreenXRes);
        MainScreenYRes = ReadInt(root, "YRes", MainScreenYRes);
        MainScreenZRes = ReadInt(root, "ZRes", MainScreenZRes);
        StartupXRes = ReadInt(root, "StartupXRes", StartupXRes);
        StartupYRes = ReadInt(root, "StartupYRes", StartupYRes);
        SecondScreenXRes = ReadInt(root, "SecondScreenXRes", SecondScreenXRes);
        SecondScreenYRes = ReadInt(root, "SecondScreenYRes", SecondScreenYRes);
        InputRepeatDelay = ReadInt(root, "InputRepeatDelay", InputRepeatDelay);
        ScreenSaverDelay = ReadInt(root, "ScreenSaverDelay", ScreenSaverDelay);
        MovieDelay = ReadInt(root, "MovieDelay", MovieDelay);
        KeepGraphicDistance = ReadInt(root, "KeepGraphicDistance", KeepGraphicDistance);

        ReplaceListIfPresent(root, "ImageExtensions", "Extension", ImageExtensions);
        ReplaceListIfPresent(root, "MovieExtensions", "Extension", MovieExtensions);
        ReplaceListIfPresent(root, "ModelExtensions", "Extension", ModelExtensions);
        ModelExtensionOrder = ReadString(root, "ModelExtensionOrder", ModelExtensionOrder);

        HideTaskBar = ReadBool(root, "HideTaskBar", HideTaskBar);
        HideMouse = ReadBool(root, "HideMouse", HideMouse);
        UseScreenSaver = ReadBool(root, "UseScreenSaver", UseScreenSaver);
        UseOsScreenSaver = ReadBool(root, "UseOSScreenSaver", UseOsScreenSaver);
        Fullscreen = ReadBool(root, "Fullscreen", Fullscreen);
        WindowMode = ParseWindowMode(
            ReadString(root, "WindowMode", string.Empty),
            Fullscreen ? WindowMode.FullScreen : WindowMode.Windowed);
        Fullscreen = WindowMode != WindowMode.Windowed;
        UseIntroVideo = ReadBool(root, "UseIntroVideo", UseIntroVideo);
        UseExitVideo = ReadBool(root, "UseExitVideo", UseExitVideo);
        UseLaunchVideo = ReadBool(root, "UseLaunchVideo", UseLaunchVideo);
        UseArcadeModes = ReadBool(root, "UseArcadeModes", UseArcadeModes);
        UnifiedGameList = ReadBool(root, "UnifiedGameList", UnifiedGameList);
        ListWraparound = ReadBool(root, "ListWraparound", ListWraparound);
        LogExceptions = ReadBool(root, "LogExceptions", LogExceptions);
        DebugImages = ReadInt(root, "DebugImages", DebugImages);
        UseSnapForMovie = ReadBool(root, "UseSnapForMovie", UseSnapForMovie);
        UseMovieForSnap = ReadBool(root, "UseMovieForSnap", UseMovieForSnap);
        SuppressGameplaySound = ReadBool(root, "SuppressGameplaySound", SuppressGameplaySound);
        MuteAllSound = ReadBool(root, "MuteAllSound", MuteAllSound);
        PauseVideoWhenLoseFocus = ReadBool(root, "PauseVideoWhenLoseFocus", PauseVideoWhenLoseFocus);
        VsyncMode = ReadVsyncMode(root, VsyncMode);
        UseAntialiasing = ReadBool(root, "UseAntialiasing", UseAntialiasing);
        UseMultipleCores = ReadBool(root, "UseMultipleCores", UseMultipleCores);
        ModelWireframeOnly = ReadBool(root, "ModelWireframeOnly", ModelWireframeOnly);
        ModelFirstSegmentDiagnostic = ReadIntOrBool(
            root,
            "ModelFirstSegmentDiagnostic",
            ModelFirstSegmentDiagnostic);
        InvertYCoordinates = ReadBool(root, "InvertYCoordinates", InvertYCoordinates);
        UseTextureRectangles = ReadBool(root, "UseTextureRectangles", UseTextureRectangles);
        UseNpotTextures = ReadBool(root, "UseNpotTextures", UseNpotTextures);
        ExternalMaskSupported = ReadBool(root, "ExternalMaskSupported", ExternalMaskSupported);

        ScreenSaverFileName = ReadString(root, "SSaverName", ScreenSaverFileName);
        IntroVideoFilename = ReadString(root, "IntroVideoFilename", IntroVideoFilename);
        ExitVideoFilename = ReadString(root, "ExitVideoFilename", ExitVideoFilename);
        LaunchVideoFilename = ReadString(root, "LaunchVideoFilename", LaunchVideoFilename);
        SystemFontPath = ReadString(root, "SystemFontPath", SystemFontPath);
        LaunchStateExtraMilliseconds = ReadInt(root, "LaunchStateExtraMilliseconds", LaunchStateExtraMilliseconds);

        MiscImagesPath = ReadString(root, "MiscImagesPath", MiscImagesPath);
        MiscMoviesPath = ReadString(root, "MiscMoviesPath", MiscMoviesPath);
        EmulatorLogosPath = ReadString(root, "EmulatorLogoPath", EmulatorLogosPath);
        EmulatorImageOther1Path = ReadString(root, "EmulatorImageOther1Path", EmulatorImageOther1Path);
        EmulatorImageOther2Path = ReadString(root, "EmulatorImageOther2Path", EmulatorImageOther2Path);
        EmulatorImageOther3Path = ReadString(root, "EmulatorImageOther3Path", EmulatorImageOther3Path);
        EmulatorImageOther4Path = ReadString(root, "EmulatorImageOther4Path", EmulatorImageOther4Path);
        EmulatorMovieOther1Path = ReadString(root, "EmulatorMovieOther1Path", EmulatorMovieOther1Path);
        EmulatorMovieOther2Path = ReadString(root, "EmulatorMovieOther2Path", EmulatorMovieOther2Path);
        EmulatorMovieOther3Path = ReadString(root, "EmulatorMovieOther3Path", EmulatorMovieOther3Path);
        EmulatorMovieOther4Path = ReadString(root, "EmulatorMovieOther4Path", EmulatorMovieOther4Path);
        EmulatorMovieOverlayPath = ReadString(root, "EmulatorMovieOverlayPath", EmulatorMovieOverlayPath);
        EmulatorDemoMoviesPath = ReadString(root, "EmulatorDemoMoviesPath", EmulatorDemoMoviesPath);
        CategoryDemoMoviesPath = ReadString(root, "CategoryDemoMoviesPath", CategoryDemoMoviesPath);
        CategoryLogosPath = ReadString(root, "CategoryLogoPath", CategoryLogosPath);
        CategoryImageOther1Path = ReadString(root, "CategoryImageOther1Path", CategoryImageOther1Path);
        CategoryImageOther2Path = ReadString(root, "CategoryImageOther2Path", CategoryImageOther2Path);
        CategoryImageOther3Path = ReadString(root, "CategoryImageOther3Path", CategoryImageOther3Path);
        CategoryImageOther4Path = ReadString(root, "CategoryImageOther4Path", CategoryImageOther4Path);
        CategoryMovieOther1Path = ReadString(root, "CategoryMovieOther1Path", CategoryMovieOther1Path);
        CategoryMovieOther2Path = ReadString(root, "CategoryMovieOther2Path", CategoryMovieOther2Path);
        CategoryMovieOther3Path = ReadString(root, "CategoryMovieOther3Path", CategoryMovieOther3Path);
        CategoryMovieOther4Path = ReadString(root, "CategoryMovieOther4Path", CategoryMovieOther4Path);
        CategoryMovieOverlayPath = ReadString(root, "CategoryMovieOverlayPath", CategoryMovieOverlayPath);

        DefaultSnapsPath = ReadString(root, "DefaultSnapsPath", DefaultSnapsPath);
        DefaultMoviesPath = ReadString(root, "DefaultMoviesPath", DefaultMoviesPath);
        DefaultTitlesPath = ReadString(root, "DefaultTitlesPath", DefaultTitlesPath);
        DefaultMarqueesPath = ReadString(root, "DefaultMarqueesPath", DefaultMarqueesPath);
        DefaultCabinetsPath = ReadString(root, "DefaultCabinetsPath", DefaultCabinetsPath);
        DefaultFlyersPath = ReadString(root, "DefaultFlyersPath", DefaultFlyersPath);
        DefaultCpanelsPath = ReadString(root, "DefaultCpanelsPath", DefaultCpanelsPath);
        DefaultBezelsPath = ReadString(root, "DefaultBezelsPath", DefaultBezelsPath);
        DefaultBoxartsPath = ReadString(root, "DefaultBoxartsPath", DefaultBoxartsPath);
        DefaultCoversPath = ReadString(root, "DefaultCoversPath", DefaultCoversPath);
        DefaultControlsPath = ReadString(root, "DefaultControlsPath", DefaultControlsPath);
        DefaultModelsPath = ReadString(root, "DefaultModelsPath", DefaultModelsPath);

        LogLevel = ReadInt(root, "Log", LogLevel);
        DebugFFMpeg = ReadInt(root, "DebugFFMpeg", DebugFFMpeg);
        DebugScreen = ReadInt(root, "DebugScreen", DebugScreen);
        DebugSound = ReadInt(root, "DebugSound", DebugSound);
        DebugFonts = ReadInt(root, "DebugFonts", DebugFonts);
        DebugSkin = ReadInt(root, "DebugSkin", DebugSkin);
        DebugXml = ReadInt(root, "DebugXML", DebugXml);
        DebugDisplay = ReadInt(root, "DebugDisplay", DebugDisplay);
        DebugFiles = ReadInt(root, "DebugFiles", DebugFiles);
        DebugMemory = ReadInt(root, "DebugMemory", DebugMemory);
        DebugScene = ReadInt(root, "DebugScene", DebugScene);
        DebugInput = ReadInt(root, "DebugInput", DebugInput);
        DebugAnimations = ReadInt(root, "DebugAnimations", DebugAnimations);
        DebugShaders = ReadInt(root, "DebugShaders", DebugShaders);
        DebugModels = ReadInt(root, "DebugModels", DebugModels);
        DebugParticleSystem = ReadInt(root, "DebugParticleSystem", DebugParticleSystem);
        DebugLaunch = ReadInt(root, "DebugLaunch", DebugLaunch);
        DebugCaptureFrames = ReadInt(root, "DebugCaptureFrames", DebugCaptureFrames);
        DebugCapturePath = ReadString(root, "DebugCapturePath", DebugCapturePath);
        MngWritePath = ReadString(root, "MngWritePath", MngWritePath);
        DrawGrid = ReadInt(root, "DrawGrid", DrawGrid);
        DrawFps = ReadInt(root, "DrawFPS", DrawFps);

        List<string> legacyEmulators = ReadList(root, "Emulators", "Emulator").ToList();
        List<string> legacyCategories = ReadList(root, "GameCategories", "GameCategory").ToList();
        DefaultEmulator = ReadString(root, "DefaultEmulator", legacyEmulators.FirstOrDefault() ?? DefaultEmulator);
        DefaultGameCategory = ReadString(root, "DefaultGameCategory", legacyCategories.FirstOrDefault() ?? DefaultGameCategory);
        EmulatorsFolder = ReadString(root, "EmulatorsFolder", EmulatorsFolder);

        return true;
    }

    // Machine-specific settings, kept out of the shared configuration so a data folder can be copied or updated
    // between machines and platforms: config/local.kfg, <Khameleon><EmulatorsFolder>...</EmulatorsFolder></Khameleon>.
    // A missing file leaves the current values.
    public bool LoadLocalSettings(string configDirectory)
    {
        string path = Path.Combine(configDirectory, LocalSettingsFileName);
        if (!CaseInsensitivePath.TryResolveFile(path, out path))
        {
            return false;
        }

        XElement? root = XDocument.Load(path).Element("Khameleon");
        if (root is null)
        {
            return false;
        }

        EmulatorsFolder = ReadString(root, "EmulatorsFolder", EmulatorsFolder);
        return true;
    }

    // Writes config/local.kfg when it exists or there is something to keep in it.
    public void SaveLocalSettings(string configDirectory)
    {
        string path = Path.Combine(configDirectory, LocalSettingsFileName);
        bool exists = CaseInsensitivePath.TryResolveFile(path, out string existingPath);
        if (!exists && string.IsNullOrWhiteSpace(EmulatorsFolder))
        {
            return;
        }

        XElement root = exists
            ? XDocument.Load(existingPath).Element("Khameleon") ?? new XElement("Khameleon")
            : new XElement("Khameleon");
        root.SetElementValue("EmulatorsFolder", EmulatorsFolder.Trim());
        new XDocument(root).Save(exists ? existingPath : path);
    }

    // The Julian Day Number of a calendar date: the count of days since noon on 1 January 4713 BC (Julian calendar).
    // DateOnly.DayNumber counts from 1 January AD 1 (Gregorian), whose Julian Day Number is 1721426.
    public static long JulianDayNumber(DateOnly date)
        => date.DayNumber + 1721426L;

    // The skin the daily rotation shows on a date: DailySkins[julian day number mod count], so the rotation steps to
    // the next skin in the list each day and wraps around. Null when there is no rotation.
    public string? GetDailySkin(DateOnly date)
    {
        if (DailySkins.Count == 0)
        {
            return null;
        }

        return DailySkins[(int)(JulianDayNumber(date) % DailySkins.Count)];
    }

    private static string GetDefaultPreviewApp()
        => Path.Combine(
            "src",
            "Khameleon",
            "bin",
            "Debug",
            "net10.0",
            OperatingSystem.IsWindows() ? "Khameleon.exe" : "Khameleon");

    public bool Save(string fileName)
    {
        XElement root = new XElement(
            "Khameleon",
            new XElement("Skinfile", SkinFile),
            new XElement("DailySkins", DailySkins.Select(static skin => new XElement("Skin", skin))),
            new XElement("CategoryFile", CategoryFile),
            new XElement("RomName", RomName),
            new XElement("AppName", AppName),
            new XElement("PreviewApp", PreviewApp),
            new XElement("DefaultEmulator", DefaultEmulator),
            new XElement("DefaultGameCategory", DefaultGameCategory),
            new XElement("ImageExtensions", ImageExtensions.Select(static extension => new XElement("Extension", extension))),
            new XElement("MovieExtensions", MovieExtensions.Select(static extension => new XElement("Extension", extension))),
            new XElement("ModelExtensions", ModelExtensions.Select(static extension => new XElement("Extension", extension))),
            new XElement("ModelExtensionOrder", ModelExtensionOrder),
            new XElement("XRes", MainScreenXRes),
            new XElement("YRes", MainScreenYRes),
            new XElement("ZRes", MainScreenZRes),
            new XElement("StartupXRes", StartupXRes),
            new XElement("StartupYRes", StartupYRes),
            new XElement("SecondScreenXRes", SecondScreenXRes),
            new XElement("SecondScreenYRes", SecondScreenYRes),
            new XElement("InputRepeatDelay", InputRepeatDelay),
            new XElement("ScreenSaverDelay", ScreenSaverDelay),
            new XElement("MovieDelay", MovieDelay),
            new XElement("KeepGraphicDistance", KeepGraphicDistance),
            new XElement("HideTaskBar", HideTaskBar),
            new XElement("HideMouse", HideMouse),
            new XElement("UseScreenSaver", UseScreenSaver),
            new XElement("UseOSScreenSaver", UseOsScreenSaver),
            new XElement("WindowMode", WindowMode),
            new XElement("Fullscreen", WindowMode != WindowMode.Windowed),
            new XElement("SSaverName", ScreenSaverFileName),
            new XElement("IntroVideoFilename", IntroVideoFilename),
            new XElement("ExitVideoFilename", ExitVideoFilename),
            new XElement("LaunchVideoFilename", LaunchVideoFilename),
            new XElement("SystemFontPath", SystemFontPath),
            new XElement("LaunchStateExtraMilliseconds", LaunchStateExtraMilliseconds),
            new XElement("UseIntroVideo", UseIntroVideo),
            new XElement("UseExitVideo", UseExitVideo),
            new XElement("UseLaunchVideo", UseLaunchVideo),
            new XElement("UseArcadeModes", UseArcadeModes),
            new XElement("UnifiedGameList", UnifiedGameList),
            new XElement("ListWraparound", ListWraparound),
            new XElement("LogExceptions", LogExceptions),
            new XElement("DebugImages", DebugImages),
            new XElement("UseSnapForMovie", UseSnapForMovie),
            new XElement("UseMovieForSnap", UseMovieForSnap),
            new XElement("SuppressGameplaySound", SuppressGameplaySound),
            new XElement("MuteAllSound", MuteAllSound),
            new XElement("PauseVideoWhenLoseFocus", PauseVideoWhenLoseFocus),
            new XElement("VsyncMode", VsyncMode),
            new XElement("UseVsync", VsyncMode != VsyncMode.Disabled),
            new XElement("UseAntialiasing", UseAntialiasing),
            new XElement("UseMultipleCores", UseMultipleCores),
            new XElement("ModelWireframeOnly", ModelWireframeOnly),
            new XElement("ModelFirstSegmentDiagnostic", ModelFirstSegmentDiagnostic),
            new XElement("InvertYCoordinates", InvertYCoordinates),
            new XElement("UseTextureRectangles", UseTextureRectangles),
            new XElement("UseNpotTextures", UseNpotTextures),
            new XElement("ExternalMaskSupported", ExternalMaskSupported),
            new XElement("MiscImagesPath", MiscImagesPath),
            new XElement("MiscMoviesPath", MiscMoviesPath),
            new XElement("EmulatorLogoPath", EmulatorLogosPath),
            new XElement("EmulatorImageOther1Path", EmulatorImageOther1Path),
            new XElement("EmulatorImageOther2Path", EmulatorImageOther2Path),
            new XElement("EmulatorImageOther3Path", EmulatorImageOther3Path),
            new XElement("EmulatorImageOther4Path", EmulatorImageOther4Path),
            new XElement("EmulatorMovieOther1Path", EmulatorMovieOther1Path),
            new XElement("EmulatorMovieOther2Path", EmulatorMovieOther2Path),
            new XElement("EmulatorMovieOther3Path", EmulatorMovieOther3Path),
            new XElement("EmulatorMovieOther4Path", EmulatorMovieOther4Path),
            new XElement("EmulatorMovieOverlayPath", EmulatorMovieOverlayPath),
            new XElement("CategoryLogoPath", CategoryLogosPath),
            new XElement("CategoryImageOther1Path", CategoryImageOther1Path),
            new XElement("CategoryImageOther2Path", CategoryImageOther2Path),
            new XElement("CategoryImageOther3Path", CategoryImageOther3Path),
            new XElement("CategoryImageOther4Path", CategoryImageOther4Path),
            new XElement("CategoryMovieOther1Path", CategoryMovieOther1Path),
            new XElement("CategoryMovieOther2Path", CategoryMovieOther2Path),
            new XElement("CategoryMovieOther3Path", CategoryMovieOther3Path),
            new XElement("CategoryMovieOther4Path", CategoryMovieOther4Path),
            new XElement("CategoryMovieOverlayPath", CategoryMovieOverlayPath),
            new XElement("EmulatorDemoMoviesPath", EmulatorDemoMoviesPath),
            new XElement("CategoryDemoMoviesPath", CategoryDemoMoviesPath),
            new XElement("DefaultSnapsPath", DefaultSnapsPath),
            new XElement("DefaultMoviesPath", DefaultMoviesPath),
            new XElement("DefaultTitlesPath", DefaultTitlesPath),
            new XElement("DefaultMarqueesPath", DefaultMarqueesPath),
            new XElement("DefaultCabinetsPath", DefaultCabinetsPath),
            new XElement("DefaultFlyersPath", DefaultFlyersPath),
            new XElement("DefaultCpanelsPath", DefaultCpanelsPath),
            new XElement("DefaultBezelsPath", DefaultBezelsPath),
            new XElement("DefaultBoxartsPath", DefaultBoxartsPath),
            new XElement("DefaultCoversPath", DefaultCoversPath),
            new XElement("DefaultControlsPath", DefaultControlsPath),
            new XElement("DefaultModelsPath", DefaultModelsPath),
            new XElement("Log", LogLevel),
            new XElement("DebugFFMpeg", DebugFFMpeg),
            new XElement("DebugScreen", DebugScreen),
            new XElement("DebugSound", DebugSound),
            new XElement("DebugFonts", DebugFonts),
            new XElement("DebugSkin", DebugSkin),
            new XElement("DebugXML", DebugXml),
            new XElement("DebugDisplay", DebugDisplay),
            new XElement("DebugFiles", DebugFiles),
            new XElement("DebugMemory", DebugMemory),
            new XElement("DebugScene", DebugScene),
            new XElement("DebugInput", DebugInput),
            new XElement("DebugAnimations", DebugAnimations),
            new XElement("DebugShaders", DebugShaders),
            new XElement("DebugModels", DebugModels),
            new XElement("DebugParticleSystem", DebugParticleSystem),
            new XElement("DebugLaunch", DebugLaunch),
            new XElement("DebugCaptureFrames", DebugCaptureFrames),
            new XElement("DebugCapturePath", DebugCapturePath),
            new XElement("MngWritePath", MngWritePath),
            new XElement("DrawGrid", DrawGrid),
            new XElement("DrawFPS", DrawFps));

        string? directory = Path.GetDirectoryName(Path.GetFullPath(fileName));
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        new XDocument(root).Save(fileName);
        return true;
    }

    public string ToXmlString()
    {
        string tempDirectory = Path.Combine(Path.GetTempPath(), "KhameleonKonfig");
        string tempPath = Path.Combine(tempDirectory, Guid.NewGuid().ToString("N") + ".kfg");
        try
        {
            Directory.CreateDirectory(tempDirectory);
            Save(tempPath);
            return File.ReadAllText(tempPath);
        }
        finally
        {
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch
            {
                // Temporary source files are best-effort cleanup only.
            }
        }
    }

    public static bool TryLoadFromContent(string content, out Params parameters, out string error)
    {
        parameters = new Params();
        error = string.Empty;
        string tempDirectory = Path.Combine(Path.GetTempPath(), "KhameleonKonfig");
        string tempPath = Path.Combine(tempDirectory, Guid.NewGuid().ToString("N") + ".kfg");
        try
        {
            Directory.CreateDirectory(tempDirectory);
            File.WriteAllText(tempPath, content);
            if (!parameters.Load(tempPath))
            {
                error = "Source is not a valid Khameleon configuration.";
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
        finally
        {
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch
            {
                // Temporary source files are best-effort cleanup only.
            }
        }
    }

    private static string ReadString(XElement parent, string elementName, string fallback)
        => parent.Element(elementName)?.Value.Trim() switch
        {
            null => fallback,
            "" => fallback,
            string value => value
        };

    private static int ReadInt(XElement parent, string elementName, int fallback)
        => int.TryParse(parent.Element(elementName)?.Value.Trim(), out int value) ? value : fallback;

    private static int ReadIntOrBool(XElement parent, string elementName, int fallback)
    {
        string? text = parent.Element(elementName)?.Value.Trim();
        if (int.TryParse(text, out int value))
        {
            return value;
        }

        return bool.TryParse(text, out bool enabled)
            ? enabled ? 1 : 0
            : fallback;
    }

    private static bool ReadBool(XElement parent, string elementName, bool fallback)
    {
        string? rawValue = parent.Element(elementName)?.Value.Trim();
        return TryParseBool(rawValue, out bool value) ? value : fallback;
    }

    private static VsyncMode ReadVsyncMode(XElement parent, VsyncMode fallback)
    {
        if (TryParseVsyncMode(parent.Element("VsyncMode")?.Value.Trim(), out VsyncMode parsed))
        {
            return parsed;
        }

        if (TryParseVsyncMode(parent.Element("UseVsync")?.Value.Trim(), out parsed))
        {
            return parsed;
        }

        return fallback;
    }

    private static bool TryParseBool(string? value, out bool parsed)
    {
        if (bool.TryParse(value, out parsed))
        {
            return true;
        }

        if (string.Equals(value, "1", StringComparison.Ordinal))
        {
            parsed = true;
            return true;
        }

        if (string.Equals(value, "0", StringComparison.Ordinal))
        {
            parsed = false;
            return true;
        }

        parsed = false;
        return false;
    }

    private static bool TryParseVsyncMode(string? value, out VsyncMode parsed)
    {
        if (TryParseBool(value, out bool enabled))
        {
            parsed = enabled ? VsyncMode.Frequency : VsyncMode.Disabled;
            return true;
        }

        if (int.TryParse(value, out int numericValue))
        {
            return TryMapVsyncMode(numericValue, out parsed);
        }

        if (string.IsNullOrWhiteSpace(value))
        {
            parsed = default;
            return false;
        }

        string normalized = value.Trim()
            .Replace("_", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace(" ", string.Empty, StringComparison.Ordinal)
            .ToLowerInvariant();

        return normalized switch
        {
            "sdlrenderervsyncdisabled" => ReturnVsyncMode(VsyncMode.Disabled, out parsed),
            "sdlrenderervsyncadaptive" => ReturnVsyncMode(VsyncMode.Adaptive, out parsed),
            "sdlrenderervsyncfrequency" => ReturnVsyncMode(VsyncMode.Frequency, out parsed),
            "sdlrenderervsyncfrequencyhalf" => ReturnVsyncMode(VsyncMode.FrequencyHalf, out parsed),
            "sdlrenderervsyncfrequencyquarter" => ReturnVsyncMode(VsyncMode.FrequencyQuarter, out parsed),
            "sdlrenderervsyncfrequencysixteenth" => ReturnVsyncMode(VsyncMode.FrequencySixteenth, out parsed),
            "frequency" => ReturnVsyncMode(VsyncMode.Frequency, out parsed),
            "frequencyhalf" => ReturnVsyncMode(VsyncMode.FrequencyHalf, out parsed),
            "frequencyquarter" => ReturnVsyncMode(VsyncMode.FrequencyQuarter, out parsed),
            "frequencysixteenth" => ReturnVsyncMode(VsyncMode.FrequencySixteenth, out parsed),
            "disabled" => ReturnVsyncMode(VsyncMode.Disabled, out parsed),
            "adaptive" => ReturnVsyncMode(VsyncMode.Adaptive, out parsed),
            "everyrefresh" => ReturnVsyncMode(VsyncMode.Frequency, out parsed),
            "everyvblank" => ReturnVsyncMode(VsyncMode.Frequency, out parsed),
            "everysecondrefresh" => ReturnVsyncMode(VsyncMode.Frequency, out parsed),
            "everysecondvblank" => ReturnVsyncMode(VsyncMode.Frequency, out parsed),
            "everythirdrefresh" => ReturnVsyncMode(VsyncMode.FrequencyHalf, out parsed),
            "everythirdvblank" => ReturnVsyncMode(VsyncMode.FrequencyHalf, out parsed),
            _ => ReturnNoVsyncMode(out parsed)
        };
    }

    private static bool TryMapVsyncMode(int value, out VsyncMode parsed)
    {
        switch (value)
        {
            case -1:
                parsed = VsyncMode.Adaptive;
                return true;
            case 0:
                parsed = VsyncMode.Disabled;
                return true;
            case 1:
                parsed = VsyncMode.Frequency;
                return true;
            case 2:
                parsed = VsyncMode.Frequency;
                return true;
            case 3:
                parsed = VsyncMode.FrequencyHalf;
                return true;
            case 4:
                parsed = VsyncMode.FrequencyHalf;
                return true;
            case 8:
                parsed = VsyncMode.FrequencyQuarter;
                return true;
            case 16:
                parsed = VsyncMode.FrequencySixteenth;
                return true;
            default:
                parsed = default;
                return false;
        }
    }

    private static bool ReturnVsyncMode(VsyncMode value, out VsyncMode parsed)
    {
        parsed = value;
        return true;
    }

    private static bool ReturnNoVsyncMode(out VsyncMode parsed)
    {
        parsed = default;
        return false;
    }

    private static WindowMode ParseWindowMode(string? value, WindowMode fallback)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        string normalized = value.Trim()
            .Replace("_", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace(" ", string.Empty, StringComparison.Ordinal)
            .ToLowerInvariant();

        return normalized switch
        {
            "fullscreen" => WindowMode.FullScreen,
            "windowedfullscreen" => WindowMode.WindowedFullScreen,
            "windowed" => WindowMode.Windowed,
            _ => fallback
        };
    }

    private static IEnumerable<string> ReadList(XElement parent, string listElementName, string itemElementName)
        => parent.Element(listElementName)?.Elements(itemElementName)
               .Select(static item => item.Value.Trim())
               .Where(static item => !string.IsNullOrWhiteSpace(item))
           ?? Enumerable.Empty<string>();

    private static void ReplaceList(List<string> target, IEnumerable<string> values)
    {
        target.Clear();
        target.AddRange(values);
    }

    private static void ReplaceListIfPresent(XElement parent, string listElementName, string itemElementName, List<string> target)
    {
        XElement? listElement = parent.Element(listElementName);
        if (listElement is null)
        {
            return;
        }

        ReplaceList(
            target,
            listElement.Elements(itemElementName)
                .Select(static item => item.Value.Trim())
                .Where(static item => !string.IsNullOrWhiteSpace(item)));
    }
}


