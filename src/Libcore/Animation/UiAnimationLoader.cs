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
using System.Xml.Linq;
using Khameleon.LibCore.IO;
using Khameleon.LibCore.UI;

namespace Khameleon.LibCore.Animation;

public static class UiAnimationLoader
{
    private static readonly Dictionary<string, UiAnimationVariableKind> VariableByTag = new(StringComparer.OrdinalIgnoreCase)
    {
        ["StartPositionX"] = UiAnimationVariableKind.PositionX,
        ["EndPositionX"] = UiAnimationVariableKind.PositionX,
        ["StartPositionY"] = UiAnimationVariableKind.PositionY,
        ["EndPositionY"] = UiAnimationVariableKind.PositionY,
        ["StartPositionZ"] = UiAnimationVariableKind.PositionZ,
        ["EndPositionZ"] = UiAnimationVariableKind.PositionZ,
        ["StartOffsetX"] = UiAnimationVariableKind.RelativePositionX,
        ["EndOffsetX"] = UiAnimationVariableKind.RelativePositionX,
        ["StartOffsetY"] = UiAnimationVariableKind.RelativePositionY,
        ["EndOffsetY"] = UiAnimationVariableKind.RelativePositionY,
        ["StartOffsetZ"] = UiAnimationVariableKind.RelativePositionZ,
        ["EndOffsetZ"] = UiAnimationVariableKind.RelativePositionZ,
        ["StartAngleX"] = UiAnimationVariableKind.AngleX,
        ["EndAngleX"] = UiAnimationVariableKind.AngleX,
        ["StartAngleY"] = UiAnimationVariableKind.AngleY,
        ["EndAngleY"] = UiAnimationVariableKind.AngleY,
        ["StartAngleZ"] = UiAnimationVariableKind.AngleZ,
        ["EndAngleZ"] = UiAnimationVariableKind.AngleZ,
        ["StartRelativeAngleX"] = UiAnimationVariableKind.RelativeAngleX,
        ["EndRelativeAngleX"] = UiAnimationVariableKind.RelativeAngleX,
        ["StartRelativeAngleY"] = UiAnimationVariableKind.RelativeAngleY,
        ["EndRelativeAngleY"] = UiAnimationVariableKind.RelativeAngleY,
        ["StartRelativeAngleZ"] = UiAnimationVariableKind.RelativeAngleZ,
        ["EndRelativeAngleZ"] = UiAnimationVariableKind.RelativeAngleZ,
        ["StartRelativeSizeX"] = UiAnimationVariableKind.RelativeSizeX,
        ["EndRelativeSizeX"] = UiAnimationVariableKind.RelativeSizeX,
        ["StartRelativeSizeY"] = UiAnimationVariableKind.RelativeSizeY,
        ["EndRelativeSizeY"] = UiAnimationVariableKind.RelativeSizeY,
        ["StartRelativeSizeZ"] = UiAnimationVariableKind.RelativeSizeZ,
        ["EndRelativeSizeZ"] = UiAnimationVariableKind.RelativeSizeZ,
        ["StartRelativeOpacity"] = UiAnimationVariableKind.RelativeOpacity,
        ["EndRelativeOpacity"] = UiAnimationVariableKind.RelativeOpacity,
        ["StartRelativeFontSize"] = UiAnimationVariableKind.RelativeFontSize,
        ["EndRelativeFontSize"] = UiAnimationVariableKind.RelativeFontSize,
        ["StartOpacity"] = UiAnimationVariableKind.Opacity,
        ["EndOpacity"] = UiAnimationVariableKind.Opacity
    };

    private static readonly Dictionary<string, UiAnimationVariableKind> FunctionByTag = new(StringComparer.OrdinalIgnoreCase)
    {
        ["FunctionPositionX"] = UiAnimationVariableKind.PositionX,
        ["FunctionPositionY"] = UiAnimationVariableKind.PositionY,
        ["FunctionPositionZ"] = UiAnimationVariableKind.PositionZ,
        ["FunctionOffsetX"] = UiAnimationVariableKind.RelativePositionX,
        ["FunctionOffsetY"] = UiAnimationVariableKind.RelativePositionY,
        ["FunctionOffsetZ"] = UiAnimationVariableKind.RelativePositionZ,
        ["FunctionAngleX"] = UiAnimationVariableKind.AngleX,
        ["FunctionAngleY"] = UiAnimationVariableKind.AngleY,
        ["FunctionAngleZ"] = UiAnimationVariableKind.AngleZ,
        ["FunctionRelativeAngleX"] = UiAnimationVariableKind.RelativeAngleX,
        ["FunctionRelativeAngleY"] = UiAnimationVariableKind.RelativeAngleY,
        ["FunctionRelativeAngleZ"] = UiAnimationVariableKind.RelativeAngleZ,
        ["FunctionRelSizeX"] = UiAnimationVariableKind.RelativeSizeX,
        ["FunctionRelSizeY"] = UiAnimationVariableKind.RelativeSizeY,
        ["FunctionRelSizeZ"] = UiAnimationVariableKind.RelativeSizeZ,
        ["FunctionRelOpacity"] = UiAnimationVariableKind.RelativeOpacity,
        ["FunctionOpacity"] = UiAnimationVariableKind.Opacity,
        ["FunctionRelFontSize"] = UiAnimationVariableKind.RelativeFontSize
    };

    private static readonly Dictionary<string, UiAnimationVariableKind> EasingByTag = new(StringComparer.OrdinalIgnoreCase)
    {
        ["EasingPositionX"] = UiAnimationVariableKind.PositionX,
        ["EasingPositionY"] = UiAnimationVariableKind.PositionY,
        ["EasingPositionZ"] = UiAnimationVariableKind.PositionZ,
        ["EasingOffsetX"] = UiAnimationVariableKind.RelativePositionX,
        ["EasingOffsetY"] = UiAnimationVariableKind.RelativePositionY,
        ["EasingOffsetZ"] = UiAnimationVariableKind.RelativePositionZ,
        ["EasingAngleX"] = UiAnimationVariableKind.AngleX,
        ["EasingAngleY"] = UiAnimationVariableKind.AngleY,
        ["EasingAngleZ"] = UiAnimationVariableKind.AngleZ,
        ["EasingRelativeAngleX"] = UiAnimationVariableKind.RelativeAngleX,
        ["EasingRelativeAngleY"] = UiAnimationVariableKind.RelativeAngleY,
        ["EasingRelativeAngleZ"] = UiAnimationVariableKind.RelativeAngleZ,
        ["EasingRelSizeX"] = UiAnimationVariableKind.RelativeSizeX,
        ["EasingRelSizeY"] = UiAnimationVariableKind.RelativeSizeY,
        ["EasingRelSizeZ"] = UiAnimationVariableKind.RelativeSizeZ,
        ["EasingRelOpacity"] = UiAnimationVariableKind.RelativeOpacity,
        ["EasingRelFontSize"] = UiAnimationVariableKind.RelativeFontSize,
        ["EasingOpacity"] = UiAnimationVariableKind.Opacity
    };

    // Animation files give positions, offsets and sizes in skin units (the 8192 x 8192 skin grid), like the skin's own
    // coordinates. The skin loader scales its objects to screen pixels, so it passes the same factors here
    // (screen width / 8192, screen height / 8192) and the clips move objects by the distances their authors meant.
    // Z uses the horizontal factor, as the skin loader does for object depth. Angles, opacity and relative sizes are
    // unitless and are left alone. The defaults (1, 1) keep the file's raw values.
    public static UiAnimationLibrary LoadFiles(IEnumerable<string> animationFilePaths, float scaleX = 1.0f, float scaleY = 1.0f)
    {
        UiAnimationLibrary library = new UiAnimationLibrary();

        foreach (string animationFilePath in animationFilePaths)
        {
            if (!CaseInsensitivePath.TryResolveFile(animationFilePath, out string resolvedAnimationPath))
            {
                continue;
            }

            XDocument document = XDocument.Load(resolvedAnimationPath, LoadOptions.PreserveWhitespace);
            XElement? root = document.Element("AnimationFile");
            XElement? animationsElement = root?.Element("Animations");
            if (animationsElement is null)
            {
                continue;
            }

            foreach (XElement animationElement in animationsElement.Elements("Animation"))
            {
                UiAnimationClip? clip = ReadAnimation(animationElement);
                if (clip is not null)
                {
                    ScaleClip(clip, scaleX, scaleY);
                    library.Add(clip);
                }
            }
        }

        return library;
    }

    private static void ScaleClip(UiAnimationClip clip, float scaleX, float scaleY)
    {
        if (scaleX == 1.0f && scaleY == 1.0f)
        {
            return;
        }

        // A clip with an aspect constraint moves and sizes in square units (see UiAnimationClip.AspectConstraint).
        float uniformScale = clip.AspectConstraint switch
        {
            UiAspectConstraint.Horizontal => scaleX,
            UiAspectConstraint.Vertical => scaleY,
            UiAspectConstraint.Both => Math.Min(scaleX, scaleY),
            _ => 0.0f
        };
        float shapeScaleX = uniformScale > 0.0f ? uniformScale : scaleX;
        float shapeScaleY = uniformScale > 0.0f ? uniformScale : scaleY;

        foreach (UiAnimationStep step in clip.Steps)
        {
            foreach (KeyValuePair<UiAnimationVariableKind, UiAnimationVariable> pair in step.Variables)
            {
                float scale = pair.Key switch
                {
                    UiAnimationVariableKind.PositionX or UiAnimationVariableKind.PositionZ
                        or UiAnimationVariableKind.RelativePositionZ or UiAnimationVariableKind.SizeZ => scaleX,
                    UiAnimationVariableKind.PositionY => scaleY,
                    UiAnimationVariableKind.RelativePositionX or UiAnimationVariableKind.SizeX => shapeScaleX,
                    UiAnimationVariableKind.RelativePositionY or UiAnimationVariableKind.SizeY => shapeScaleY,
                    _ => 1.0f
                };

                pair.Value.StartValue *= scale;
                pair.Value.EndValue *= scale;
            }
        }
    }

    private static UiAnimationClip? ReadAnimation(XElement animationElement)
    {
        string name = ReadString(animationElement, "Name");
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        UiAnimationClip clip = new UiAnimationClip
        {
            Name = name,
            Delay = TimeSpan.FromSeconds(ReadFloat(animationElement, "Delay", 0.0f)),
            Loop = ReadBool(animationElement, "Loop", false),
            AspectConstraint = ReadAspectConstraint(ReadString(animationElement, "AspectRatioConstraint"))
        };

        foreach (XElement stepElement in animationElement.Elements("AnimationStep"))
        {
            clip.Steps.Add(ReadStep(stepElement));
        }

        return clip;
    }

    private static UiAnimationStep ReadStep(XElement stepElement)
    {
        UiAnimationStep step = new UiAnimationStep
        {
            Duration = TimeSpan.FromSeconds(ReadFloat(stepElement, "Duration", 0.0f))
        };

        foreach (XElement element in stepElement.Elements())
        {
            string tagName = element.Name.LocalName;
            if (VariableByTag.TryGetValue(tagName, out UiAnimationVariableKind variableKind))
            {
                UiAnimationVariable variable = GetOrCreate(step, variableKind);
                variable.Active = true;

                if (tagName.StartsWith("Start", StringComparison.OrdinalIgnoreCase))
                {
                    variable.StartValue = ReadFloatValue(element.Value, 0.0f);
                }
                else if (tagName.StartsWith("End", StringComparison.OrdinalIgnoreCase))
                {
                    variable.EndValue = ReadFloatValue(element.Value, 0.0f);
                }
            }

            if (FunctionByTag.TryGetValue(tagName, out UiAnimationVariableKind functionKind))
            {
                UiAnimationVariable variable = GetOrCreate(step, functionKind);
                variable.Function = ParseFunction(element.Value);
            }

            if (EasingByTag.TryGetValue(tagName, out UiAnimationVariableKind easingKind))
            {
                UiAnimationVariable variable = GetOrCreate(step, easingKind);
                variable.Easing = ParseEasing(element.Value);
            }
        }

        return step;
    }

    private static UiAnimationVariable GetOrCreate(UiAnimationStep step, UiAnimationVariableKind kind)
    {
        if (step.Variables.TryGetValue(kind, out UiAnimationVariable? variable))
        {
            return variable;
        }

        UiAnimationVariable created = new UiAnimationVariable();
        step.Variables[kind] = created;
        return created;
    }

    private static UiAnimationFunction ParseFunction(string value)
    {
        string normalized = value.Trim().ToLowerInvariant();
        return normalized switch
        {
            "linear" => UiAnimationFunction.Linear,
            "quadratic" => UiAnimationFunction.Quadratic,
            "cubic" => UiAnimationFunction.Cubic,
            "quartic" => UiAnimationFunction.Quartic,
            "quintic" => UiAnimationFunction.Quintic,
            "sinusoidal" => UiAnimationFunction.Sinusoidal,
            "exponential" => UiAnimationFunction.Exponential,
            "circular" => UiAnimationFunction.Circular,
            "elastic" => UiAnimationFunction.Elastic,
            "back" => UiAnimationFunction.Back,
            "bounce" => UiAnimationFunction.Bounce,
            _ => UiAnimationFunction.Linear
        };
    }

    private static UiAnimationEasing ParseEasing(string value)
    {
        string normalized = value.Trim().ToLowerInvariant();
        return normalized switch
        {
            "in" => UiAnimationEasing.In,
            "inout" => UiAnimationEasing.InOut,
            "out" => UiAnimationEasing.Out,
            _ => UiAnimationEasing.Out
        };
    }

    private static UiAspectConstraint ReadAspectConstraint(string value)
        => value.Trim().ToLowerInvariant() switch
        {
            "horizontal" => UiAspectConstraint.Horizontal,
            "vertical" => UiAspectConstraint.Vertical,
            "both" => UiAspectConstraint.Both,
            _ => UiAspectConstraint.None
        };

    private static string ReadString(XElement element, string name)
    {
        XElement? child = element.Element(name);
        if (child is null)
        {
            return string.Empty;
        }

        return child.Value.Trim();
    }

    private static float ReadFloat(XElement element, string name, float fallback)
    {
        XElement? child = element.Element(name);
        if (child is null)
        {
            return fallback;
        }

        return ReadFloatValue(child.Value, fallback);
    }

    private static float ReadFloatValue(string value, float fallback)
    {
        if (float.TryParse(value.Trim(), NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out float parsed))
        {
            return parsed;
        }

        return fallback;
    }

    private static bool ReadBool(XElement element, string name, bool fallback)
    {
        XElement? child = element.Element(name);
        if (child is null)
        {
            return fallback;
        }

        if (bool.TryParse(child.Value.Trim(), out bool parsed))
        {
            return parsed;
        }

        if (string.Equals(child.Value.Trim(), "1", StringComparison.Ordinal))
        {
            return true;
        }

        if (string.Equals(child.Value.Trim(), "0", StringComparison.Ordinal))
        {
            return false;
        }

        return fallback;
    }
}
