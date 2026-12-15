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

using System.CommandLine;
using System.CommandLine.Parsing;
using Khameleon.Common.Config;
using Khameleon.Common.Diagnostics;
using Khameleon.Common.Misc;
using Khameleon.LibCore.Configuration;

namespace Khameleon.Common.Runtime;

public static class ParamsCommandLine
{
    public static void ApplyTo(Params libcoreParams, string[] args, IKhameleonLogger logger, bool allowUnmatchedTokens = true)
    {
        ArgumentNullException.ThrowIfNull(libcoreParams);
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(logger);

        foreach (string arg in args)
        {
            logger.Info($"Command line arg = {arg}");
        }

        RootCommand command = new("Khameleon runtime options")
        {
            TreatUnmatchedTokensAsErrors = !allowUnmatchedTokens
        };

        Option<string?> resolutionOption = CreateStringOption(
            "--resolution",
            "screen resolution",
            "-resolution",
            "--res",
            "-res");
        Option<string?> skinOption = CreateStringOption(
            "--skinfile",
            "skin file",
            "-skinfile",
            "--skin",
            "-skin");
        Option<string?> categoryOption = CreateStringOption(
            "--categoryfile",
            "category file",
            "-categoryfile",
            "--category",
            "-category");
        Option<string?> romOption = CreateStringOption(
            "--romname",
            "selected ROM name",
            "-romname",
            "--rom",
            "-rom");
        Option<string?> windowModeOption = CreateStringOption(
            "--windowmode",
            "window mode",
            "-windowmode",
            "--window-mode",
            "-wm");
        Option<bool> windowedOption = CreateFlagOption("--windowed", "windowed mode", "-windowed");
        Option<bool> windowedFullscreenOption = CreateFlagOption(
            "--windowedfullscreen",
            "borderless fullscreen window mode",
            "-windowedfullscreen",
            "--windowed-fullscreen");
        Option<bool> fullscreenOption = CreateFlagOption("--fullscreen", "exclusive fullscreen mode", "-fullscreen");
        Option<bool> listWrapOption = CreateFlagOption(
            "--listwrap",
            "enable game list wraparound",
            "-listwrap",
            "--list-wrap");
        Option<bool> noListWrapOption = CreateFlagOption(
            "--nolistwrap",
            "disable game list wraparound",
            "-nolistwrap",
            "--no-list-wrap");
        Option<bool> muteOption = CreateFlagOption(
            "--mute",
            "mute all sound",
            "-mute",
            "--mute-all-sound",
            "-muteallsound",
            "--nosound",
            "-nosound");
        Option<bool> soundOption = CreateFlagOption("--sound", "enable sound", "-sound");
        Option<bool> previewOption = CreateFlagOption(
            "--preview",
            "run as a non-launching preview",
            "-preview",
            "--preview-mode");
        Option<int?> logOption = CreateIntOption(
            "--log",
            "log level; 0 disables the log file",
            "-log");
        Option<int?> debugShadersOption = CreateIntOption(
            "--debug-shaders",
            "shader diagnostics level",
            "-debugshaders",
            "--debugshaders");
        Option<int?> debugSkinOption = CreateIntOption(
            "--debug-skin",
            "skin diagnostics level",
            "-debugskin",
            "--debugskin");
        Option<int?> debugCaptureFramesOption = CreateIntOption(
            "--debug-capture-frames",
            "number of top-left diagnostic frames to capture",
            "-debugcaptureframes",
            "--debugcaptureframes");
        Option<string?> debugCapturePathOption = CreateStringOption(
            "--debug-capture-path",
            "diagnostic frame capture directory",
            "-debugcapturepath",
            "--debugcapturepath");
        Option<string?> mngWriteOption = CreateStringOption(
            "--mngwrite",
            "write SDL window captures to MNG diagnostics",
            "-mngwrite");
        Option<string?> modelExtensionOrderOption = CreateStringOption(
            "--model-extension-order",
            "model extension preference order, comma-separated without periods",
            "-model-extension-order",
            "--model-ext-order",
            "-model-ext-order");
        Option<bool> modelWireframeOnlyOption = CreateFlagOption(
            "--model-wireframe-only",
            "render model shapes as wireframes for mesh diagnostics",
            "-model-wireframe-only",
            "--model-wireframe",
            "-model-wireframe");
        Option<int?> modelFirstSegmentDiagnosticOption = CreateRequiredIntOption(
            "--model-first-segment-diagnostic",
            "render a 3DS wireframe with its first 0-6 source mesh segments highlighted",
            "-model-first-segment-diagnostic",
            "--3ds-first-segment-diagnostic",
            "--model-segment-diagnostic",
            "--3ds-segment-diagnostic");

        command.Add(resolutionOption);
        command.Add(skinOption);
        command.Add(categoryOption);
        command.Add(romOption);
        command.Add(windowModeOption);
        command.Add(windowedOption);
        command.Add(windowedFullscreenOption);
        command.Add(fullscreenOption);
        command.Add(listWrapOption);
        command.Add(noListWrapOption);
        command.Add(muteOption);
        command.Add(soundOption);
        command.Add(previewOption);
        command.Add(logOption);
        command.Add(debugShadersOption);
        command.Add(debugSkinOption);
        command.Add(debugCaptureFramesOption);
        command.Add(debugCapturePathOption);
        command.Add(mngWriteOption);
        command.Add(modelExtensionOrderOption);
        command.Add(modelWireframeOnlyOption);
        command.Add(modelFirstSegmentDiagnosticOption);

        ParseResult result = command.Parse(args, new ParserConfiguration { EnablePosixBundling = false });
        foreach (ParseError error in result.Errors)
        {
            logger.Warn($"Command line parse warning: {error.Message}");
        }

        if (WasProvided(result, resolutionOption))
        {
            string? resolutionText = result.GetValue(resolutionOption);
            if (DisplayResolution.TryParse(resolutionText, out DisplayResolution parsedResolution))
            {
                libcoreParams.OverrideResolution = parsedResolution.ToString();
                libcoreParams.ApplyResolution(parsedResolution);
                logger.Info($"Applied resolution override: {parsedResolution}");
            }
            else if (!string.IsNullOrWhiteSpace(resolutionText))
            {
                logger.Warn($"Ignoring invalid resolution override: {resolutionText}");
            }
        }

        ApplyStringOverride(result, skinOption, value =>
        {
            libcoreParams.SkinFile = value;
            logger.Info($"Applied skin override: {libcoreParams.SkinFile}");
        });

        ApplyStringOverride(result, categoryOption, value =>
        {
            libcoreParams.CategoryFile = value;
            logger.Info($"Applied category override: {libcoreParams.CategoryFile}");
        });

        ApplyStringOverride(result, romOption, value =>
        {
            libcoreParams.RomName = value;
            logger.Info($"Applied ROM override: {libcoreParams.RomName}");
        });

        if (WasProvided(result, windowModeOption))
        {
            string? windowModeText = result.GetValue(windowModeOption);
            if (TryParseWindowMode(windowModeText, out WindowMode parsedWindowMode))
            {
                ApplyWindowMode(libcoreParams, parsedWindowMode, logger);
            }
            else if (!string.IsNullOrWhiteSpace(windowModeText))
            {
                logger.Warn($"Ignoring invalid window mode override: {windowModeText}");
            }
        }

        if (WasProvided(result, windowedOption) && result.GetValue(windowedOption))
        {
            ApplyWindowMode(libcoreParams, WindowMode.Windowed, logger);
        }

        if (WasProvided(result, windowedFullscreenOption) && result.GetValue(windowedFullscreenOption))
        {
            ApplyWindowMode(libcoreParams, WindowMode.WindowedFullScreen, logger);
        }

        if (WasProvided(result, fullscreenOption) && result.GetValue(fullscreenOption))
        {
            ApplyWindowMode(libcoreParams, WindowMode.FullScreen, logger);
        }

        if (WasProvided(result, listWrapOption) && result.GetValue(listWrapOption))
        {
            libcoreParams.ListWraparound = true;
            logger.Info($"Applied list wrap override: {libcoreParams.ListWraparound}");
        }

        if (WasProvided(result, noListWrapOption) && result.GetValue(noListWrapOption))
        {
            libcoreParams.ListWraparound = false;
            logger.Info($"Applied list wrap override: {libcoreParams.ListWraparound}");
        }

        if (WasProvided(result, muteOption) && result.GetValue(muteOption))
        {
            libcoreParams.MuteAllSound = true;
            logger.Info($"Applied mute-all-sound override: {libcoreParams.MuteAllSound}");
        }

        if (WasProvided(result, soundOption) && result.GetValue(soundOption))
        {
            libcoreParams.MuteAllSound = false;
            logger.Info($"Applied mute-all-sound override: {libcoreParams.MuteAllSound}");
        }

        if (WasProvided(result, previewOption) && result.GetValue(previewOption))
        {
            libcoreParams.PreviewMode = true;
            libcoreParams.AppName = "Skin Preview";
            logger.Info("Applied preview mode override: game launching disabled");
        }

        if (WasProvided(result, logOption))
        {
            int? logLevel = result.GetValue(logOption);
            if (logLevel.HasValue)
            {
                libcoreParams.LogLevel = Math.Max(0, logLevel.Value);
                logger.Info($"Applied log level override: {libcoreParams.LogLevel}");
            }
        }

        if (WasProvided(result, debugShadersOption))
        {
            int? debugShaders = result.GetValue(debugShadersOption);
            if (debugShaders.HasValue)
            {
                libcoreParams.DebugShaders = Math.Max(0, debugShaders.Value);
                logger.Info($"Applied debug-shaders override: {libcoreParams.DebugShaders}");
            }
        }

        if (WasProvided(result, debugSkinOption))
        {
            int? debugSkin = result.GetValue(debugSkinOption);
            if (debugSkin.HasValue)
            {
                libcoreParams.DebugSkin = Math.Max(0, debugSkin.Value);
                logger.Info($"Applied debug-skin override: {libcoreParams.DebugSkin}");
            }
        }

        if (WasProvided(result, debugCaptureFramesOption))
        {
            int? debugCaptureFrames = result.GetValue(debugCaptureFramesOption);
            if (debugCaptureFrames.HasValue)
            {
                libcoreParams.DebugCaptureFrames = Math.Max(0, debugCaptureFrames.Value);
                logger.Info($"Applied debug-capture-frames override: {libcoreParams.DebugCaptureFrames}");
            }
        }

        ApplyStringOverride(result, debugCapturePathOption, value =>
        {
            libcoreParams.DebugCapturePath = value;
            logger.Info($"Applied debug-capture-path override: {libcoreParams.DebugCapturePath}");
        });

        ApplyStringOverride(result, modelExtensionOrderOption, value =>
        {
            libcoreParams.ModelExtensionOrder = value;
            logger.Info($"Applied model extension order override: {libcoreParams.ModelExtensionOrder}");
        });

        if (WasProvided(result, modelWireframeOnlyOption) && result.GetValue(modelWireframeOnlyOption))
        {
            libcoreParams.ModelWireframeOnly = true;
            logger.Info("Applied model wireframe-only override: True");
        }

        if (WasProvided(result, modelFirstSegmentDiagnosticOption))
        {
            int? requestedCount = result.GetValue(modelFirstSegmentDiagnosticOption);
            if (requestedCount.HasValue)
            {
                libcoreParams.ModelFirstSegmentDiagnostic = requestedCount.Value;
                logger.Info(
                    $"Applied model first-segment diagnostic override: " +
                    $"{libcoreParams.ModelFirstSegmentDiagnostic} (requested {requestedCount.Value})");
            }
        }

        if (WasProvided(result, mngWriteOption))
        {
            string? value = result.GetValue(mngWriteOption);
            libcoreParams.MngWritePath = string.IsNullOrWhiteSpace(value)
                ? Path.Combine("mng-captures")
                : value.Trim();
            logger.Info($"Applied mngwrite override: {libcoreParams.MngWritePath}");
        }
    }

    private static Option<string?> CreateStringOption(string name, string description, params string[] aliases)
        => new(name, aliases)
        {
            Description = description,
            Arity = ArgumentArity.ZeroOrOne
        };

    private static Option<bool> CreateFlagOption(string name, string description, params string[] aliases)
        => new(name, aliases)
        {
            Description = description
        };

    private static Option<int?> CreateIntOption(string name, string description, params string[] aliases)
        => new(name, aliases)
        {
            Description = description,
            Arity = ArgumentArity.ZeroOrOne
        };

    private static Option<int?> CreateRequiredIntOption(string name, string description, params string[] aliases)
        => new(name, aliases)
        {
            Description = description,
            Arity = ArgumentArity.ExactlyOne
        };

    private static void ApplyStringOverride(ParseResult result, Option<string?> option, Action<string> apply)
    {
        if (!WasProvided(result, option))
        {
            return;
        }

        string? value = result.GetValue(option);
        if (!string.IsNullOrWhiteSpace(value))
        {
            apply(value.Trim());
        }
    }

    private static bool WasProvided(ParseResult result, Option option)
        => result.GetResult(option) is { Implicit: false };

    private static void ApplyWindowMode(Params libcoreParams, WindowMode windowMode, IKhameleonLogger logger)
    {
        libcoreParams.WindowMode = windowMode;
        libcoreParams.Fullscreen = windowMode != WindowMode.Windowed;
        logger.Info($"Applied window mode override: {libcoreParams.WindowMode}");
    }

    private static bool TryParseWindowMode(string? value, out WindowMode windowMode)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            windowMode = WindowMode.FullScreen;
            return false;
        }

        string normalized = value.Trim()
            .Replace("_", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace(" ", string.Empty, StringComparison.Ordinal)
            .ToLowerInvariant();

        switch (normalized)
        {
            case "fullscreen":
                windowMode = WindowMode.FullScreen;
                return true;
            case "windowedfullscreen":
            case "borderless":
            case "borderlessfullscreen":
                windowMode = WindowMode.WindowedFullScreen;
                return true;
            case "windowed":
                windowMode = WindowMode.Windowed;
                return true;
            default:
                windowMode = WindowMode.FullScreen;
                return false;
        }
    }
}
