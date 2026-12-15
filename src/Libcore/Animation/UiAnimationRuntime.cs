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
using Khameleon.LibCore.Scene;
using Khameleon.LibCore.UI;

namespace Khameleon.LibCore.Animation;

public static class UiAnimationRuntime
{
    private const double Pi = 3.1415926535897932d;

    public static void Apply(
        UIObject obj,
        UiAnimationClip clip,
        long animationStartTicks,
        long nowTicks,
        TimeSpan? firstStepDurationOverride = null)
    {
        if (clip.Steps.Count == 0)
        {
            return;
        }

        TimeSpan elapsed = TimeSpan.FromMilliseconds(Math.Max(0L, nowTicks - animationStartTicks));
        if (elapsed < clip.Delay)
        {
            ApplyDelayStartPose(obj, clip, firstStepDurationOverride);
            return;
        }

        TimeSpan clipElapsed = elapsed - clip.Delay;
        TimeSpan contentDuration = GetEffectiveContentDuration(clip, firstStepDurationOverride);
        if (contentDuration <= TimeSpan.Zero)
        {
            return;
        }

        if (clip.Loop)
        {
            double loopMilliseconds = contentDuration.TotalMilliseconds;
            clipElapsed = TimeSpan.FromMilliseconds(clipElapsed.TotalMilliseconds % loopMilliseconds);
        }
        else if (clipElapsed > contentDuration)
        {
            clipElapsed = contentDuration;
        }

        TimeSpan stepStart = TimeSpan.Zero;
        for (int index = 0; index < clip.Steps.Count; index++)
        {
            UiAnimationStep step = clip.Steps[index];
            TimeSpan effectiveDuration = GetEffectiveStepDuration(step, index, firstStepDurationOverride);
            TimeSpan stepEnd = stepStart + effectiveDuration;
            if (clipElapsed <= stepEnd || index == clip.Steps.Count - 1)
            {
                ApplyStep(obj, step, clipElapsed - stepStart, effectiveDuration);
                return;
            }

            stepStart = stepEnd;
        }
    }

    private static void ApplyDelayStartPose(
        UIObject obj,
        UiAnimationClip clip,
        TimeSpan? firstStepDurationOverride)
    {
        if (clip.Steps.Count == 0)
        {
            return;
        }

        UiAnimationStep firstStep = clip.Steps[0];
        if (!HasDelayStartPose(firstStep))
        {
            return;
        }

        ApplyStep(obj, firstStep, TimeSpan.Zero, GetEffectiveStepDuration(firstStep, 0, firstStepDurationOverride));
    }

    private static bool HasDelayStartPose(UiAnimationStep step)
    {
        foreach (UiAnimationVariable variable in step.Variables.Values)
        {
            if (variable.Active && Math.Abs(variable.StartValue - variable.EndValue) > float.Epsilon)
            {
                return true;
            }
        }

        return false;
    }

    public static TimeSpan GetEffectiveTotalDuration(UiAnimationClip clip, TimeSpan? firstStepDurationOverride = null)
    {
        return clip.Delay + GetEffectiveContentDuration(clip, firstStepDurationOverride);
    }

    private static void ApplyStep(UIObject obj, UiAnimationStep step, TimeSpan stepElapsed, TimeSpan duration)
    {
        double durationMilliseconds = Math.Max(1.0d, duration.TotalMilliseconds);
        double normalizedTime = Math.Clamp(stepElapsed.TotalMilliseconds / durationMilliseconds, 0.0d, 1.0d);

        foreach (KeyValuePair<UiAnimationVariableKind, UiAnimationVariable> pair in step.Variables)
        {
            UiAnimationVariable variable = pair.Value;
            if (!variable.Active)
            {
                continue;
            }

            float value = Evaluate(variable, normalizedTime);
            ApplyVariable(obj, pair.Key, value);
        }
    }

    private static float Evaluate(UiAnimationVariable variable, double normalizedTime)
    {
        double start = variable.StartValue;
        double delta = variable.EndValue - variable.StartValue;
        double value = NormalizedPenner(variable.Function, variable.Easing, normalizedTime, start, delta);
        return (float)value;
    }

    private static void ApplyVariable(UIObject obj, UiAnimationVariableKind kind, float value)
    {
        KHSceneParams sceneParams = obj.SceneParams;

        switch (kind)
        {
            case UiAnimationVariableKind.PositionX:
                sceneParams.CenterX = value;
                UpdateBoundsFromSceneParams(obj);
                break;
            case UiAnimationVariableKind.PositionY:
                sceneParams.CenterY = value;
                UpdateBoundsFromSceneParams(obj);
                break;
            case UiAnimationVariableKind.PositionZ:
                sceneParams.CenterZ = value;
                break;
            case UiAnimationVariableKind.AngleX:
                sceneParams.AngleX = value;
                break;
            case UiAnimationVariableKind.AngleY:
                sceneParams.AngleY = value;
                break;
            case UiAnimationVariableKind.AngleZ:
                sceneParams.AngleZ = value;
                break;
            case UiAnimationVariableKind.SizeX:
                sceneParams.SizeX = value;
                UpdateBoundsFromSceneParams(obj);
                break;
            case UiAnimationVariableKind.SizeY:
                sceneParams.SizeY = value;
                UpdateBoundsFromSceneParams(obj);
                break;
            case UiAnimationVariableKind.SizeZ:
                sceneParams.SizeZ = value;
                break;
            case UiAnimationVariableKind.Opacity:
                sceneParams.Opacity = value;
                break;
            case UiAnimationVariableKind.RelativePositionX:
                sceneParams.CenterX += value;
                UpdateBoundsFromSceneParams(obj);
                break;
            case UiAnimationVariableKind.RelativePositionY:
                sceneParams.CenterY += value;
                UpdateBoundsFromSceneParams(obj);
                break;
            case UiAnimationVariableKind.RelativePositionZ:
                sceneParams.CenterZ += value;
                break;
            case UiAnimationVariableKind.RelativeAngleX:
                sceneParams.AngleX += value;
                break;
            case UiAnimationVariableKind.RelativeAngleY:
                sceneParams.AngleY += value;
                break;
            case UiAnimationVariableKind.RelativeAngleZ:
                sceneParams.AngleZ += value;
                break;
            case UiAnimationVariableKind.RelativeSizeX:
                sceneParams.SizeX *= value;
                UpdateBoundsFromSceneParams(obj);
                break;
            case UiAnimationVariableKind.RelativeSizeY:
                sceneParams.SizeY *= value;
                UpdateBoundsFromSceneParams(obj);
                break;
            case UiAnimationVariableKind.RelativeSizeZ:
                sceneParams.SizeZ *= value;
                break;
            case UiAnimationVariableKind.RelativeOpacity:
                sceneParams.Opacity *= value;
                break;
            case UiAnimationVariableKind.RelativeFontSize:
                if (obj is UIText text)
                {
                    text.FontSize *= value;
                }
                break;
            case UiAnimationVariableKind.RandomExit:
                break;
        }
    }

    private static void UpdateBoundsFromSceneParams(UIObject obj)
    {
        float width = obj.SceneParams.SizeX;
        float height = obj.SceneParams.SizeY;
        obj.Rect = new KHRect(
            obj.SceneParams.CenterX - (width / 2.0f),
            obj.SceneParams.CenterY - (height / 2.0f),
            width,
            height);
    }

    private static TimeSpan GetEffectiveContentDuration(UiAnimationClip clip, TimeSpan? firstStepDurationOverride)
    {
        TimeSpan total = TimeSpan.Zero;
        for (int index = 0; index < clip.Steps.Count; index++)
        {
            total += GetEffectiveStepDuration(clip.Steps[index], index, firstStepDurationOverride);
        }

        return total;
    }

    private static TimeSpan GetEffectiveStepDuration(
        UiAnimationStep step,
        int stepIndex,
        TimeSpan? firstStepDurationOverride)
    {
        if (stepIndex == 0 && firstStepDurationOverride.HasValue && firstStepDurationOverride.Value > TimeSpan.Zero)
        {
            return firstStepDurationOverride.Value;
        }

        return step.Duration;
    }

    private static double NormalizedPenner(UiAnimationFunction function, UiAnimationEasing easing, double t, double b, double c)
    {
        double s = 1.70158d;
        double p = 0.3d;
        double a;

        switch (function)
        {
            case UiAnimationFunction.Linear:
                return (c * t) + b;
            case UiAnimationFunction.Quadratic:
                switch (easing)
                {
                    case UiAnimationEasing.In:
                        return (c * t * t) + b;
                    case UiAnimationEasing.InOut:
                        t *= 2.0d;
                        if (t < 1.0d)
                        {
                            return ((c / 2.0d) * t * t) + b;
                        }

                        t -= 1.0d;
                        return ((-c / 2.0d) * ((t * (t - 2.0d)) - 1.0d)) + b;
                    default:
                        return (-c * t * (t - 2.0d)) + b;
                }
            case UiAnimationFunction.Cubic:
                switch (easing)
                {
                    case UiAnimationEasing.In:
                        return (c * t * t * t) + b;
                    case UiAnimationEasing.InOut:
                        t *= 2.0d;
                        if (t < 1.0d)
                        {
                            return ((c / 2.0d) * t * t * t) + b;
                        }

                        t -= 2.0d;
                        return ((c / 2.0d) * ((t * t * t) + 2.0d)) + b;
                    default:
                        t -= 1.0d;
                        return (c * ((t * t * t) + 1.0d)) + b;
                }
            case UiAnimationFunction.Quartic:
                switch (easing)
                {
                    case UiAnimationEasing.In:
                        return (c * t * t * t * t) + b;
                    case UiAnimationEasing.InOut:
                        t *= 2.0d;
                        if (t < 1.0d)
                        {
                            return ((c / 2.0d) * t * t * t * t) + b;
                        }

                        t -= 2.0d;
                        return ((-c / 2.0d) * ((t * t * t * t) - 2.0d)) + b;
                    default:
                        t -= 1.0d;
                        return (-c * ((t * t * t * t) - 1.0d)) + b;
                }
            case UiAnimationFunction.Quintic:
                switch (easing)
                {
                    case UiAnimationEasing.In:
                        return (c * t * t * t * t * t) + b;
                    case UiAnimationEasing.InOut:
                        t *= 2.0d;
                        if (t < 1.0d)
                        {
                            return ((c / 2.0d) * t * t * t * t * t) + b;
                        }

                        t -= 2.0d;
                        return ((c / 2.0d) * ((t * t * t * t * t) + 2.0d)) + b;
                    default:
                        t -= 1.0d;
                        return (c * ((t * t * t * t * t) + 1.0d)) + b;
                }
            case UiAnimationFunction.Sinusoidal:
                switch (easing)
                {
                    case UiAnimationEasing.In:
                        return (-c * Math.Cos((t * Pi) / 2.0d)) + c + b;
                    case UiAnimationEasing.InOut:
                        return ((-c / 2.0d) * (Math.Cos(t * Pi) - 1.0d)) + b;
                    default:
                        return (c * Math.Sin((t * Pi) / 2.0d)) + b;
                }
            case UiAnimationFunction.Exponential:
                switch (easing)
                {
                    case UiAnimationEasing.In:
                        return t == 0.0d ? b : (c * Math.Pow(2.0d, (10.0d * t) - 1.0d)) + b;
                    case UiAnimationEasing.InOut:
                        if (t == 0.0d)
                        {
                            return b;
                        }

                        if (t == 1.0d)
                        {
                            return b + c;
                        }

                        t *= 2.0d;
                        if (t < 1.0d)
                        {
                            return ((c / 2.0d) * Math.Pow(2.0d, 10.0d * (t - 1.0d))) + b;
                        }

                        t -= 1.0d;
                        return ((c / 2.0d) * ((-Math.Pow(2.0d, -10.0d * t)) + 2.0d)) + b;
                    default:
                        return t == 1.0d ? b + c : (c * ((-Math.Pow(2.0d, -10.0d * t)) + 1.0d)) + b;
                }
            case UiAnimationFunction.Circular:
                switch (easing)
                {
                    case UiAnimationEasing.In:
                        return (-c * (Math.Sqrt(1.0d - (t * t)) - 1.0d)) + b;
                    case UiAnimationEasing.InOut:
                        t *= 2.0d;
                        if (t < 1.0d)
                        {
                            return ((-c / 2.0d) * (Math.Sqrt(1.0d - (t * t)) - 1.0d)) + b;
                        }

                        t -= 2.0d;
                        return ((c / 2.0d) * (Math.Sqrt(1.0d - (t * t)) + 1.0d)) + b;
                    default:
                        t -= 1.0d;
                        return (c * Math.Sqrt(1.0d - (t * t))) + b;
                }
            case UiAnimationFunction.Elastic:
                switch (easing)
                {
                    case UiAnimationEasing.In:
                        if (t == 0.0d)
                        {
                            return b;
                        }

                        if (t == 1.0d)
                        {
                            return b + c;
                        }

                        a = c;
                        s = p / 4.0d;
                        t -= 1.0d;
                        return (-(a * Math.Pow(2.0d, 10.0d * t) * Math.Sin(((t - s) * (2.0d * Pi)) / p))) + b;
                    case UiAnimationEasing.InOut:
                        if (t == 0.0d)
                        {
                            return b;
                        }

                        if (t == 1.0d)
                        {
                            return b + c;
                        }

                        t *= 2.0d;
                        p = 0.45d;
                        a = c;
                        s = p / 4.0d;
                        if (t < 1.0d)
                        {
                            t -= 1.0d;
                            return (-0.5d * (a * Math.Pow(2.0d, 10.0d * t) * Math.Sin(((t - s) * (2.0d * Pi)) / p))) + b;
                        }

                        t -= 1.0d;
                        return ((a * Math.Pow(2.0d, -10.0d * t) * Math.Sin(((t - s) * (2.0d * Pi)) / p) * 0.5d) + c) + b;
                    default:
                        if (t == 0.0d)
                        {
                            return b;
                        }

                        if (t == 1.0d)
                        {
                            return b + c;
                        }

                        a = c;
                        s = p / 4.0d;
                        return (a * Math.Pow(2.0d, -10.0d * t) * Math.Sin(((t - s) * (2.0d * Pi)) / p) + c) + b;
                }
            case UiAnimationFunction.Back:
                switch (easing)
                {
                    case UiAnimationEasing.In:
                        return (c * t * t * (((s + 1.0d) * t) - s)) + b;
                    case UiAnimationEasing.InOut:
                        t *= 2.0d;
                        s *= 1.525d;
                        if (t < 1.0d)
                        {
                            return ((c / 2.0d) * (t * t * (((s + 1.0d) * t) - s))) + b;
                        }

                        t -= 2.0d;
                        return ((c / 2.0d) * ((t * t * (((s + 1.0d) * t) + s)) + 2.0d)) + b;
                    default:
                        t -= 1.0d;
                        return (c * ((t * t * (((s + 1.0d) * t) + s)) + 1.0d)) + b;
                }
            case UiAnimationFunction.Bounce:
                switch (easing)
                {
                    case UiAnimationEasing.In:
                        return c - NormalizedPenner(UiAnimationFunction.Bounce, UiAnimationEasing.Out, 1.0d - t, 0.0d, c) + b;
                    case UiAnimationEasing.InOut:
                        if (t < 0.5d)
                        {
                            return (NormalizedPenner(UiAnimationFunction.Bounce, UiAnimationEasing.In, t * 2.0d, 0.0d, c) * 0.5d) + b;
                        }

                        return (NormalizedPenner(UiAnimationFunction.Bounce, UiAnimationEasing.Out, (t * 2.0d) - 1.0d, 0.0d, c) * 0.5d) + (c * 0.5d) + b;
                    default:
                        if (t < (1.0d / 2.75d))
                        {
                            return (c * (7.5625d * t * t)) + b;
                        }

                        if (t < (2.0d / 2.75d))
                        {
                            t -= 1.5d / 2.75d;
                            return (c * ((7.5625d * t * t) + 0.75d)) + b;
                        }

                        if (t < (2.5d / 2.75d))
                        {
                            t -= 2.25d / 2.75d;
                            return (c * ((7.5625d * t * t) + 0.9375d)) + b;
                        }

                        t -= 2.625d / 2.75d;
                        return (c * ((7.5625d * t * t) + 0.984375d)) + b;
                }
            default:
                return b + c;
        }
    }
}

