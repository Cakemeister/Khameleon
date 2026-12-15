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
using Khameleon.LibCore.UI;
using Khameleon.LibCore.Input;
using System.Globalization;

namespace Khameleon.LibCore.Animation;

public static class UiCannedAnimationRuntime
{
    private const double TwoPi = Math.PI * 2.0d;
    private const float OffscreenMarginFactor = 0.05f;

    public static bool ApplyTriggeredAnimations(
        UIObject obj,
        EventCode activeEventCode,
        long activeAnimationStartedTicks,
        long frameTicks)
    {
        bool applied = false;

        foreach (UiCannedAnimation cannedAnimation in obj.CannedAnimations)
        {
            string? animationName = GetTriggeredAnimationName(cannedAnimation, activeEventCode);
            if (string.IsNullOrWhiteSpace(animationName))
            {
                continue;
            }

            long localTicks;
            if (!TryGetLocalAnimationTicks(cannedAnimation, activeAnimationStartedTicks, frameTicks, out localTicks))
            {
                continue;
            }

            TimeSpan? durationOverride = ParseDuration(cannedAnimation.Time) ?? ParseDuration(cannedAnimation.Length);
            ApplyNamedAnimation(obj, cannedAnimation, animationName, localTicks, durationOverride);
            applied = true;
        }

        return applied;
    }

    public static void ApplyRestAnimations(UIObject obj, long frameTicks)
    {
        foreach (UiCannedAnimation cannedAnimation in obj.CannedAnimations)
        {
            if (string.IsNullOrWhiteSpace(cannedAnimation.Rest))
            {
                continue;
            }

            TimeSpan? durationOverride = ParseDuration(cannedAnimation.Time) ?? ParseDuration(cannedAnimation.Length);
            ApplyNamedAnimation(obj, cannedAnimation, cannedAnimation.Rest, frameTicks, durationOverride);
        }
    }

    private static void ApplyNamedAnimation(
        UIObject obj,
        UiCannedAnimation cannedAnimation,
        string animationName,
        long frameTicks,
        TimeSpan? durationOverride)
    {
        string normalized = animationName.Trim().ToLowerInvariant();
        if (normalized.Length == 0 || normalized == "none")
        {
            return;
        }

        switch (normalized)
        {
            case "ease":
                ApplyEase(obj, cannedAnimation, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(1000.0d));
                break;
            case "bounce":
                ApplyDirectionalTranslation(obj, cannedAnimation, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(1000.0d), TranslationEasing.BounceOut);
                break;
            case "elastic":
            case "elastic bounce":
                ApplyDirectionalTranslation(obj, cannedAnimation, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(1000.0d), TranslationEasing.ElasticOut);
                break;
            case "normal":
                ApplyDirectionalTranslation(obj, cannedAnimation, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(1000.0d), TranslationEasing.Linear);
                break;
            case "hover":
                ApplyHover(obj, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(1500.0d));
                break;
            case "fade":
                ApplyFade(obj, cannedAnimation, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(1000.0d));
                break;
            case "grow x":
                ApplyGrow(obj, cannedAnimation, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(1000.0d), growX: true, growY: false, startScale: 0.1f);
                break;
            case "grow y":
                ApplyGrow(obj, cannedAnimation, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(1000.0d), growX: false, growY: true, startScale: 0.1f);
                break;
            case "grow":
                ApplyGrow(obj, cannedAnimation, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(1000.0d), growX: true, growY: true, startScale: 0.1f);
                break;
            case "pump":
                ApplyPump(obj, cannedAnimation, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(1000.0d));
                break;
            case "grow bounce":
                ApplyGrowBounce(obj, cannedAnimation, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(1000.0d));
                break;
            case "grow center shrink":
                ApplyGrowCenterShrink(obj, cannedAnimation, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(1000.0d));
                break;
            case "linear grow shrink":
                ApplyLinearGrowShrink(obj, cannedAnimation, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(10000.0d));
                break;
            case "sweep left":
                ApplySweep(obj, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(1000.0d), leftToRight: true);
                break;
            case "sweep right":
                ApplySweep(obj, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(1000.0d), leftToRight: false);
                break;
            case "pulse":
                ApplyPulse(obj, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(1000.0d), 0.15f);
                break;
            case "pulse fast":
                ApplyPulse(obj, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(500.0d), 0.15f);
                break;
            case "rock":
                ApplyRock(obj, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(1000.0d), 10.0f);
                break;
            case "rock fast":
                ApplyRock(obj, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(500.0d), 10.0f);
                break;
            case "shoulder pivot":
                ApplyShoulderPivot(obj, cannedAnimation, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(850.0d), 34.0f);
                break;
            case "shoulder pivot fast":
                ApplyShoulderPivot(obj, cannedAnimation, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(650.0d), 36.0f);
                break;
            case "hand follow":
                ApplyHandFollow(obj, cannedAnimation, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(1200.0d), 44.0f);
                break;
            case "spin":
                ApplySpin(obj, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(1000.0d));
                break;
            case "spin fast":
                ApplySpin(obj, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(500.0d));
                break;
            case "squeeze":
                ApplySqueeze(obj, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(200.0d));
                break;
            case "zoom out":
                ApplyGrow(obj, cannedAnimation, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(1000.0d), growX: true, growY: true, startScale: 2.0f, endScale: 1.0f);
                break;
            case "chase":
                ApplyChase(obj, cannedAnimation, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(4000.0d));
                break;
            case "arc grow":
                ApplyArcGrow(obj, cannedAnimation, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(1000.0d));
                break;
            case "juggle throw":
                ApplyJuggleThrow(obj, cannedAnimation, frameTicks, durationOverride ?? TimeSpan.FromMilliseconds(3000.0d));
                break;
            case "none":
            case "rain float":
                break;
        }
    }

    private static string? GetTriggeredAnimationName(UiCannedAnimation cannedAnimation, EventCode activeEventCode)
    {
        if (activeEventCode != EventCode.Unknown
            && activeEventCode != EventCode.Rest
            && activeEventCode == cannedAnimation.EventCode
            && !string.IsNullOrWhiteSpace(cannedAnimation.Type))
        {
            return cannedAnimation.Type;
        }

        return null;
    }

    // How long a canned animation runs once its event fires: its delay plus its time (or length), the same values
    // the runtime plays it with, and the runtime's one-second default when neither is given.
    public static TimeSpan GetTriggeredDuration(UiCannedAnimation cannedAnimation)
    {
        TimeSpan delay = ParseDuration(cannedAnimation.Delay) ?? TimeSpan.Zero;
        TimeSpan run = ParseDuration(cannedAnimation.Time) ?? ParseDuration(cannedAnimation.Length) ?? TimeSpan.FromSeconds(1);
        return delay + run;
    }

    private static bool TryGetLocalAnimationTicks(
        UiCannedAnimation cannedAnimation,
        long activeAnimationStartedTicks,
        long frameTicks,
        out long localTicks)
    {
        long elapsedTicks = Math.Max(0L, frameTicks - activeAnimationStartedTicks);
        TimeSpan delay = ParseDuration(cannedAnimation.Delay) ?? TimeSpan.Zero;
        if (elapsedTicks < (long)delay.TotalMilliseconds)
        {
            localTicks = 0L;
            return !string.IsNullOrWhiteSpace(cannedAnimation.Start);
        }

        TimeSpan? length = ParseDuration(cannedAnimation.Length);
        long delayTicks = (long)delay.TotalMilliseconds;
        localTicks = Math.Max(0L, elapsedTicks - delayTicks);

        if (length.HasValue && localTicks > (long)length.Value.TotalMilliseconds)
        {
            return false;
        }

        return true;
    }

    private static TimeSpan? ParseDuration(string value)
    {
        string normalized = value.Trim();
        if (normalized.Length == 0)
        {
            return null;
        }

        if (normalized.EndsWith("ms", StringComparison.OrdinalIgnoreCase))
        {
            if (double.TryParse(normalized[..^2], out double millisecondsWithSuffix))
            {
                return TimeSpan.FromMilliseconds(Math.Max(0.0d, millisecondsWithSuffix));
            }
        }

        if (normalized.EndsWith("s", StringComparison.OrdinalIgnoreCase))
        {
            if (double.TryParse(normalized[..^1], out double secondsWithSuffix))
            {
                return TimeSpan.FromSeconds(Math.Max(0.0d, secondsWithSuffix));
            }
        }

        if (!double.TryParse(normalized, out double rawValue))
        {
            return null;
        }

        // Native skin canned-animation values are authored in seconds by default.
        // Explicit "ms" remains milliseconds, but bare numeric values like time="4"
        // should be treated as 4 seconds rather than 4 milliseconds.
        return TimeSpan.FromSeconds(Math.Max(0.0d, rawValue));
    }

    private static void ApplyHover(UIObject obj, long frameTicks, TimeSpan duration)
    {
        double phase = ComputePhase(frameTicks, duration);
        float offsetX = (float)(Math.Sin(phase) * 10.0d);
        float offsetY = (float)(Math.Cos(phase) * 10.0d);
        obj.SceneParams.CenterX += offsetX;
        obj.SceneParams.CenterY += offsetY;
        UpdateBoundsFromSceneParams(obj);
    }

    private static void ApplyPulse(UIObject obj, long frameTicks, TimeSpan duration, float amplitude)
    {
        double phase = ComputePhase(frameTicks, duration);
        float scale = 1.0f + ((float)((Math.Sin(phase) + 1.0d) * 0.5d) * amplitude);
        obj.SceneParams.SizeX *= scale;
        obj.SceneParams.SizeY *= scale;
        UpdateBoundsFromSceneParams(obj);
    }

    private static void ApplyRock(UIObject obj, long frameTicks, TimeSpan duration, float amplitudeDegrees)
    {
        double phase = ComputePhase(frameTicks, duration);
        obj.SceneParams.AngleZ += (float)(Math.Sin(phase) * amplitudeDegrees);
    }

    private static void ApplyShoulderPivot(
        UIObject obj,
        UiCannedAnimation cannedAnimation,
        long frameTicks,
        TimeSpan duration,
        float defaultAmplitudeDegrees)
    {
        AnimationDirection direction = ParseDirection(cannedAnimation.Start);
        if (direction is not AnimationDirection.Left and not AnimationDirection.Right)
        {
            direction = obj.SceneParams.CenterX < (obj.SceneParams.ViewportWidth / 2.0f)
                ? AnimationDirection.Right
                : AnimationDirection.Left;
        }

        float extensionSign = direction == AnimationDirection.Right ? 1.0f : -1.0f;
        float amplitudeDegrees = ParseFloatOrDefault(cannedAnimation.In, defaultAmplitudeDegrees);
        float baseAngle = obj.SceneParams.AngleZ;
        float halfLength = Math.Max(obj.SceneParams.SizeX, obj.Rect.Width) / 2.0f;
        float progress = ComputeLoopProgress(frameTicks, duration);
        float swing = ComputeJuggleArmSwing(progress);
        float pivotAngle = NormalizeDegrees(baseAngle - (extensionSign * amplitudeDegrees * swing));

        if (obj.RotationCenterSet && !ShouldMoveCenterForShoulderPivot(obj))
        {
            obj.SceneParams.AngleZ = pivotAngle;
            return;
        }

        float shoulderX;
        float shoulderY;
        if (obj.RotationCenterSet)
        {
            shoulderX = obj.RotationCenter.X;
            shoulderY = obj.RotationCenter.Y;
        }
        else
        {
            CreateUnitVector(baseAngle, out float baseUnitX, out float baseUnitY);
            shoulderX = obj.SceneParams.CenterX - (baseUnitX * extensionSign * halfLength);
            shoulderY = obj.SceneParams.CenterY - (baseUnitY * extensionSign * halfLength);
        }

        CreateUnitVector(pivotAngle, out float pivotUnitX, out float pivotUnitY);
        obj.SceneParams.CenterX = shoulderX + (pivotUnitX * extensionSign * halfLength);
        obj.SceneParams.CenterY = shoulderY + (pivotUnitY * extensionSign * halfLength);
        obj.SceneParams.AngleZ = pivotAngle;
        UpdateBoundsFromSceneParams(obj);
    }

    private static bool ShouldMoveCenterForShoulderPivot(UIObject obj)
    {
        if (obj is not UIShape shape)
        {
            return false;
        }

        string subtype = shape.Subtype.Trim().ToLowerInvariant();
        return subtype is "cube" or "rectangle3d" or "rect3d" or "box" or "cuboid";
    }

    private static void ApplyHandFollow(
        UIObject obj,
        UiCannedAnimation cannedAnimation,
        long frameTicks,
        TimeSpan duration,
        float defaultAmplitudeDegrees)
    {
        AnimationDirection direction = ParseDirection(cannedAnimation.Start);
        if (direction is not AnimationDirection.Left and not AnimationDirection.Right)
        {
            return;
        }

        float extensionSign = direction == AnimationDirection.Right ? 1.0f : -1.0f;
        float baseAngle = ParseFloatOrDefault(cannedAnimation.Out, direction == AnimationDirection.Right ? -26.0f : 26.0f);
        float length = Math.Max(1.0f, ParseFloatOrDefault(cannedAnimation.In, Math.Max(obj.SceneParams.SizeX, obj.SceneParams.SizeY) * 4.0f));
        float amplitudeDegrees = ParseFloatOrDefault(cannedAnimation.Length, defaultAmplitudeDegrees);
        float progress = ComputeLoopProgress(frameTicks, duration);
        float swing = ComputeJuggleArmSwing(progress);
        float pivotAngle = NormalizeDegrees(baseAngle - (extensionSign * amplitudeDegrees * swing));

        CreateUnitVector(baseAngle, out float baseUnitX, out float baseUnitY);
        float shoulderX = obj.SceneParams.CenterX - (baseUnitX * extensionSign * length);
        float shoulderY = obj.SceneParams.CenterY - (baseUnitY * extensionSign * length);

        CreateUnitVector(pivotAngle, out float pivotUnitX, out float pivotUnitY);
        obj.SceneParams.CenterX = shoulderX + (pivotUnitX * extensionSign * length);
        obj.SceneParams.CenterY = shoulderY + (pivotUnitY * extensionSign * length);
        UpdateBoundsFromSceneParams(obj);
    }

    private static void ApplySpin(UIObject obj, long frameTicks, TimeSpan duration)
    {
        double durationMilliseconds = Math.Max(1.0d, duration.TotalMilliseconds);
        double normalized = (frameTicks % durationMilliseconds) / durationMilliseconds;
        obj.SceneParams.AngleZ = (float)(normalized * 360.0d);
    }

    private static void ApplySqueeze(UIObject obj, long frameTicks, TimeSpan duration)
    {
        double durationMilliseconds = Math.Max(1.0d, duration.TotalMilliseconds);
        double normalized = (frameTicks % durationMilliseconds) / durationMilliseconds;
        float scaleX;
        float scaleY;

        if (normalized < 0.25d)
        {
            scaleX = Lerp(1.0f, 1.40f, (float)(normalized / 0.25d));
            scaleY = 1.0f;
        }
        else if (normalized < 0.50d)
        {
            scaleX = Lerp(1.40f, 1.0f, (float)((normalized - 0.25d) / 0.25d));
            scaleY = 1.0f;
        }
        else if (normalized < 0.75d)
        {
            scaleX = 1.0f;
            scaleY = Lerp(1.0f, 1.25f, (float)((normalized - 0.50d) / 0.25d));
        }
        else
        {
            scaleX = 1.0f;
            scaleY = Lerp(1.25f, 1.0f, (float)((normalized - 0.75d) / 0.25d));
        }

        obj.SceneParams.SizeX *= scaleX;
        obj.SceneParams.SizeY *= scaleY;
        UpdateBoundsFromSceneParams(obj);
    }

    private static void ApplyEase(UIObject obj, UiCannedAnimation cannedAnimation, long frameTicks, TimeSpan duration)
    {
        ApplyDirectionalTranslation(obj, cannedAnimation, frameTicks, duration, TranslationEasing.CubicOut);
    }

    private static void ApplyFade(UIObject obj, UiCannedAnimation cannedAnimation, long frameTicks, TimeSpan duration)
    {
        float progress = ComputeProgress(frameTicks, duration, loop: false);
        obj.SceneParams.Opacity *= Lerp(0.01f, 1.0f, progress);
        ApplyDirectionalTranslation(obj, cannedAnimation, frameTicks, duration, TranslationEasing.Linear);
    }

    private static void ApplyGrow(
        UIObject obj,
        UiCannedAnimation cannedAnimation,
        long frameTicks,
        TimeSpan duration,
        bool growX,
        bool growY,
        float startScale,
        float endScale = 1.0f)
    {
        float progress = ComputeProgress(frameTicks, duration, loop: false);
        float scale = Lerp(startScale, endScale, progress);

        if (growX)
        {
            obj.SceneParams.SizeX *= scale;
        }

        if (growY)
        {
            obj.SceneParams.SizeY *= scale;
        }

        UpdateBoundsFromSceneParams(obj);
        ApplyDirectionalTranslation(obj, cannedAnimation, frameTicks, duration, TranslationEasing.Linear);
    }

    private static void ApplyPump(UIObject obj, UiCannedAnimation cannedAnimation, long frameTicks, TimeSpan duration)
    {
        double durationMilliseconds = Math.Max(1.0d, duration.TotalMilliseconds);
        float progress = (float)Math.Clamp(frameTicks / durationMilliseconds, 0.0d, 1.0d);
        float scale = progress switch
        {
            < 0.25f => Lerp(0.05f, 0.25f, progress / 0.25f),
            < 0.50f => Lerp(0.25f, 0.50f, (progress - 0.25f) / 0.25f),
            < 0.75f => Lerp(0.50f, 0.75f, (progress - 0.50f) / 0.25f),
            _ => Lerp(0.75f, 1.0f, (progress - 0.75f) / 0.25f)
        };
        scale = EaseOutQuart(scale);
        obj.SceneParams.SizeX *= scale;
        obj.SceneParams.SizeY *= scale;
        UpdateBoundsFromSceneParams(obj);
        ApplyDirectionalTranslation(obj, cannedAnimation, frameTicks, duration, TranslationEasing.Linear);
    }

    private static void ApplyGrowBounce(UIObject obj, UiCannedAnimation cannedAnimation, long frameTicks, TimeSpan duration)
    {
        float progress = ComputeProgress(frameTicks, duration, loop: false);
        obj.SceneParams.SizeX *= Lerp(0.1f, 1.0f, EaseOutBounce(progress));
        obj.SceneParams.SizeY *= Lerp(0.1f, 1.0f, progress);
        UpdateBoundsFromSceneParams(obj);
        ApplyDirectionalTranslation(obj, cannedAnimation, frameTicks, duration, TranslationEasing.Linear);
    }

    private static void ApplyGrowCenterShrink(UIObject obj, UiCannedAnimation cannedAnimation, long frameTicks, TimeSpan duration)
    {
        InferScreenSize(obj, out float screenWidth, out float screenHeight);
        float centerScreenX = screenWidth / 2.0f;
        float centerScreenY = screenHeight / 2.0f;
        double durationMilliseconds = Math.Max(1.0d, duration.TotalMilliseconds);
        float progress = (float)Math.Clamp(frameTicks / durationMilliseconds, 0.0d, 1.0d);

        if (progress < 0.5f)
        {
            float local = progress / 0.5f;
            float scale = Lerp(0.1f, 2.0f, local);
            obj.SceneParams.CenterX = centerScreenX;
            obj.SceneParams.CenterY = centerScreenY;
            obj.SceneParams.SizeX *= scale;
            obj.SceneParams.SizeY *= scale;
            obj.SceneParams.AngleZ *= local;
        }
        else
        {
            float local = (progress - 0.5f) / 0.5f;
            float scale = Lerp(2.0f, 1.0f, local);
            obj.SceneParams.CenterX = Lerp(centerScreenX, obj.Rect.X + (obj.Rect.Width / 2.0f), local);
            obj.SceneParams.CenterY = Lerp(centerScreenY, obj.Rect.Y + (obj.Rect.Height / 2.0f), local);
            obj.SceneParams.SizeX *= scale;
            obj.SceneParams.SizeY *= scale;
        }

        UpdateBoundsFromSceneParams(obj);
    }

    private static void ApplyLinearGrowShrink(UIObject obj, UiCannedAnimation cannedAnimation, long frameTicks, TimeSpan duration)
    {
        float startScale = ParseFloatOrDefault(cannedAnimation.In, 1.0f);
        float endScale = ParseFloatOrDefault(cannedAnimation.Out, 6.0f);
        float progress = ComputeLoopProgress(frameTicks, duration);
        float local = progress < 0.5f
            ? progress * 2.0f
            : (1.0f - progress) * 2.0f;
        float scale = Lerp(startScale, endScale, local);
        obj.SceneParams.SizeX *= scale;
        obj.SceneParams.SizeY *= scale;
        UpdateBoundsFromSceneParams(obj);
    }

    private static void ApplySweep(UIObject obj, long frameTicks, TimeSpan duration, bool leftToRight)
    {
        InferScreenSize(obj, out float screenWidth, out float screenHeight);
        float oversizedWidth = obj.SceneParams.SizeX * 2.0f;
        float oversizedHeight = obj.SceneParams.SizeY * 2.0f;
        double durationMilliseconds = Math.Max(1.0d, duration.TotalMilliseconds);
        float progress = (float)Math.Clamp(frameTicks / durationMilliseconds, 0.0d, 1.0d);

        if (progress < 0.5f)
        {
            float local = progress / 0.5f;
            obj.SceneParams.CenterX = leftToRight
                ? Lerp(-obj.SceneParams.SizeX, screenWidth + obj.SceneParams.SizeX, local)
                : Lerp(screenWidth + obj.SceneParams.SizeX, -obj.SceneParams.SizeX, local);
            obj.SceneParams.CenterY = screenHeight / 2.0f;
            obj.SceneParams.SizeX = oversizedWidth;
            obj.SceneParams.SizeY = oversizedHeight;
        }
        else
        {
            float local = (progress - 0.5f) / 0.5f;
            obj.SceneParams.CenterY = Lerp(screenHeight + (obj.SceneParams.SizeY / 2.0f), obj.Rect.Y + (obj.Rect.Height / 2.0f), local);
        }

        UpdateBoundsFromSceneParams(obj);
    }

    private static void ApplyChase(UIObject obj, UiCannedAnimation cannedAnimation, long frameTicks, TimeSpan duration)
    {
        InferScreenSize(obj, out float screenWidth, out float screenHeight);
        float offscreenMarginX = Math.Max(obj.SceneParams.SizeX, screenWidth * 0.05f);
        float offscreenMarginY = Math.Max(obj.SceneParams.SizeY, screenHeight * 0.05f);
        AnimationDirection direction = ParseDirection(cannedAnimation.Start);
        double durationMilliseconds = Math.Max(1.0d, duration.TotalMilliseconds);
        float progress = (float)((frameTicks % durationMilliseconds) / durationMilliseconds);

        switch (direction)
        {
            case AnimationDirection.Right:
                obj.SceneParams.AngleY = 180.0f;
                obj.SceneParams.CenterX = Lerp(screenWidth + offscreenMarginX, -offscreenMarginX, progress);
                break;
            case AnimationDirection.Top:
                obj.SceneParams.CenterY = Lerp(-offscreenMarginY, screenHeight + offscreenMarginY, progress);
                break;
            case AnimationDirection.Bottom:
                obj.SceneParams.CenterY = Lerp(screenHeight + offscreenMarginY, -offscreenMarginY, progress);
                break;
            case AnimationDirection.Left:
            default:
                obj.SceneParams.AngleY = 0.0f;
                obj.SceneParams.CenterX = Lerp(-offscreenMarginX, screenWidth + offscreenMarginX, progress);
                break;
        }

        UpdateBoundsFromSceneParams(obj);
    }

    private static void ApplyArcGrow(UIObject obj, UiCannedAnimation cannedAnimation, long frameTicks, TimeSpan duration)
    {
        InferScreenSize(obj, out float screenWidth, out float screenHeight);
        float halfWidth = obj.SceneParams.SizeX / 2.0f;
        AnimationDirection direction = ParseDirection(cannedAnimation.Start);
        double durationMilliseconds = Math.Max(1.0d, duration.TotalMilliseconds);
        float progress = (float)((frameTicks % durationMilliseconds) / durationMilliseconds);

        float scale = Lerp(0.3f, 1.5f, EaseOutQuadratic(progress));
        obj.SceneParams.SizeX *= scale;
        obj.SceneParams.SizeY *= scale;

        float startX = direction == AnimationDirection.Right ? screenWidth + halfWidth : -halfWidth;
        float endX = direction == AnimationDirection.Right ? -halfWidth : screenWidth + halfWidth;
        float variation = ComputeStableUnitValue(obj.Name);
        float secondaryVariation = ComputeStableUnitValue(obj.Name + "|arc");
        obj.SceneParams.CenterX = Lerp(startX, endX, progress);
        float arcHeight = screenHeight * (0.31f + (variation * 0.08f));
        float wobble = (float)Math.Sin((progress * TwoPi * 2.0d) + (secondaryVariation * TwoPi)) * (screenHeight * 0.028f);
        obj.SceneParams.CenterY = obj.Rect.Y + (obj.Rect.Height / 2.0f) - (float)(Math.Sin(progress * Math.PI) * arcHeight) + wobble;
        float spinDirection = direction == AnimationDirection.Right ? -1.0f : 1.0f;
        obj.SceneParams.AngleX = NormalizeDegrees(obj.SceneParams.AngleX + (progress * (360.0f + (secondaryVariation * 180.0f)) * spinDirection));
        obj.SceneParams.AngleY = NormalizeDegrees(obj.SceneParams.AngleY + (progress * (540.0f + (variation * 180.0f))));
        obj.SceneParams.AngleZ = NormalizeDegrees(obj.SceneParams.AngleZ + (progress * (960.0f + (variation * 420.0f)) * spinDirection));
        if (direction == AnimationDirection.Right)
        {
            obj.SceneParams.AngleY = 180.0f;
        }

        UpdateBoundsFromSceneParams(obj);
    }

    private static void ApplyJuggleThrow(UIObject obj, UiCannedAnimation cannedAnimation, long frameTicks, TimeSpan duration)
    {
        if (frameTicks <= 0L)
        {
            obj.SceneParams.Opacity = 0.0f;
            return;
        }

        InferScreenSize(obj, out float screenWidth, out float screenHeight);
        AnimationDirection direction = ParseDirection(cannedAnimation.Start);
        if (direction is not AnimationDirection.Left and not AnimationDirection.Right)
        {
            direction = obj.SceneParams.CenterX < (screenWidth / 2.0f)
                ? AnimationDirection.Right
                : AnimationDirection.Left;
        }

        float progress = ComputeLoopProgress(frameTicks, duration);
        float variation = ComputeStableUnitValue(obj.Name);
        float secondaryVariation = ComputeStableUnitValue(obj.Name + "|juggle");
        float halfWidth = Math.Max(obj.SceneParams.SizeX, obj.Rect.Width) / 2.0f;
        float halfHeight = Math.Max(obj.SceneParams.SizeY, obj.Rect.Height) / 2.0f;
        float length = Math.Max(1.0f, ParseFloatOrDefault(cannedAnimation.In, 1120.0f));
        float baseAngle = ParseFloatOrDefault(cannedAnimation.Out, direction == AnimationDirection.Right ? -26.0f : 26.0f);
        ComputeArmEndpoint(
            obj.SceneParams.CenterX,
            obj.SceneParams.CenterY,
            direction,
            baseAngle,
            length,
            34.0f,
            0.66f,
            out float releaseX,
            out float releaseY);

        float tertiaryVariation = ComputeStableUnitValue(obj.Name + "|height");
        float throwSign = direction == AnimationDirection.Right ? 1.0f : -1.0f;
        releaseX += throwSign * halfWidth * (0.28f + (secondaryVariation * 0.28f));
        releaseY += (halfHeight * (0.08f + (tertiaryVariation * 0.16f))) + (screenHeight * 0.012f);

        float sizeFactor = Math.Clamp(Math.Max(obj.SceneParams.SizeX, obj.SceneParams.SizeY) / Math.Max(1.0f, screenHeight), 0.0f, 0.35f);
        float flightSeconds = 1.25f + (variation * 0.58f);
        float t = progress * flightSeconds;
        float initialVelocityX = throwSign * screenWidth * (0.62f + (secondaryVariation * 0.56f));
        float initialVelocityY = -screenHeight * Math.Max(0.30f, 0.45f + (tertiaryVariation * 0.38f) - (sizeFactor * 0.32f));
        float gravity = screenHeight * (1.35f + (variation * 0.40f));
        float groundY = screenHeight * (0.88f + (secondaryVariation * 0.035f)) - Math.Min(halfHeight * 0.34f, screenHeight * 0.08f);
        groundY = Math.Clamp(groundY, screenHeight * 0.72f, screenHeight - (halfHeight * 0.25f));

        float firstHitTime = ComputeGroundImpactTime(releaseY, initialVelocityY, gravity, groundY, flightSeconds);
        float centerX;
        float centerY;
        if (t <= firstHitTime)
        {
            centerX = releaseX + (initialVelocityX * t);
            centerY = releaseY + (initialVelocityY * t) + (0.5f * gravity * t * t);
        }
        else
        {
            float impactVelocityY = initialVelocityY + (gravity * firstHitTime);
            float bounceVelocityY = -impactVelocityY * (0.36f + (tertiaryVariation * 0.24f));
            float bounceTime = t - firstHitTime;
            float impactX = releaseX + (initialVelocityX * firstHitTime);
            float postBounceVelocityX = initialVelocityX * (0.92f + (variation * 0.42f));
            centerX = impactX + (postBounceVelocityX * bounceTime);
            centerY = groundY + (bounceVelocityY * bounceTime) + (0.5f * gravity * bounceTime * bounceTime);
            if (centerY > groundY)
            {
                float scrape = (float)Math.Abs(Math.Sin((bounceTime * 12.0f) + (variation * TwoPi))) * screenHeight * 0.018f;
                centerY = groundY - scrape;
                centerX += throwSign * screenWidth * 0.22f * bounceTime;
            }
        }

        obj.SceneParams.CenterX = centerX;
        obj.SceneParams.CenterY = Math.Max((halfHeight * 0.55f) + (screenHeight * 0.02f), centerY);

        float scale = Lerp(0.90f, 1.04f, (float)Math.Sin(progress * Math.PI));
        obj.SceneParams.SizeX *= scale;
        obj.SceneParams.SizeY *= scale;
        obj.SceneParams.SizeZ *= scale;

        float spinDirection = direction == AnimationDirection.Right ? 1.0f : -1.0f;
        if (direction == AnimationDirection.Left && IsFlatJuggleThrowObject(obj))
        {
            obj.SceneParams.AngleX = 0.0f;
            obj.SceneParams.AngleY = 0.0f;
        }
        else
        {
            obj.SceneParams.AngleX = NormalizeDegrees(obj.SceneParams.AngleX + (progress * (360.0f + (variation * 240.0f))));
            obj.SceneParams.AngleY = NormalizeDegrees(obj.SceneParams.AngleY + (progress * (420.0f + (secondaryVariation * 260.0f)) * spinDirection));
        }

        obj.SceneParams.AngleZ = NormalizeDegrees(obj.SceneParams.AngleZ + (progress * (880.0f + (variation * 520.0f)) * spinDirection));
        UpdateBoundsFromSceneParams(obj);
    }

    private static bool IsFlatJuggleThrowObject(UIObject obj)
    {
        if (obj is not UIShape shape)
        {
            return false;
        }

        string subtype = shape.Subtype.Trim().ToLowerInvariant();
        return subtype is "circle" or "ellipse" or "triangle" or
            "rectangle" or "rect" or "square" or "roundrect" or "roundrectangle" or
            "arc" or "pie" or "line";
    }

    private static void ApplyDirectionalTranslation(
        UIObject obj,
        UiCannedAnimation cannedAnimation,
        long frameTicks,
        TimeSpan duration,
        TranslationEasing translationEasing)
    {
        // An end side makes this an exit: from the resting place out to that side, rather than in from start.
        bool exit = !string.IsNullOrWhiteSpace(cannedAnimation.End);
        AnimationDirection direction = ParseDirection(exit ? cannedAnimation.End : cannedAnimation.Start);
        if (direction == AnimationDirection.None)
        {
            return;
        }

        float progress = ComputeProgress(frameTicks, duration, loop: false);
        progress = ApplyTranslationEasing(progress, translationEasing);
        // The entry formulas below run from offscreen (0) to rest (1); an exit runs them backwards.
        if (exit)
        {
            progress = 1.0f - progress;
        }

        float centerX = obj.SceneParams.CenterX;
        float centerY = obj.SceneParams.CenterY;
        InferScreenSize(obj, out float screenWidth, out float screenHeight);
        float halfWidth = Math.Max(obj.SceneParams.SizeX, obj.Rect.Width) / 2.0f;
        float halfHeight = Math.Max(obj.SceneParams.SizeY, obj.Rect.Height) / 2.0f;
        float offscreenX = Math.Max(halfWidth, screenWidth * OffscreenMarginFactor);
        float offscreenY = Math.Max(halfHeight, screenHeight * OffscreenMarginFactor);

        switch (direction)
        {
            case AnimationDirection.Top:
                obj.SceneParams.CenterY = Lerp(-offscreenY, centerY, progress);
                break;
            case AnimationDirection.Right:
                obj.SceneParams.CenterX = Lerp(screenWidth + offscreenX, centerX, progress);
                break;
            case AnimationDirection.Left:
                obj.SceneParams.CenterX = Lerp(-offscreenX, centerX, progress);
                break;
            case AnimationDirection.Bottom:
                obj.SceneParams.CenterY = Lerp(screenHeight + offscreenY, centerY, progress);
                break;
        }

        UpdateBoundsFromSceneParams(obj);
    }

    private static double ComputePhase(long frameTicks, TimeSpan duration)
    {
        double durationMilliseconds = Math.Max(1.0d, duration.TotalMilliseconds);
        double normalized = (frameTicks % durationMilliseconds) / durationMilliseconds;
        return normalized * TwoPi;
    }

    private static float ComputeLoopProgress(long frameTicks, TimeSpan duration)
    {
        double durationMilliseconds = Math.Max(1.0d, duration.TotalMilliseconds);
        return (float)((frameTicks % durationMilliseconds) / durationMilliseconds);
    }

    private static float ComputeJuggleArmSwing(float progress)
    {
        return (float)Math.Sin((progress - 0.55f) * TwoPi);
    }

    private static float ComputeProgress(long frameTicks, TimeSpan duration, bool loop)
    {
        double durationMilliseconds = Math.Max(1.0d, duration.TotalMilliseconds);
        double progress = frameTicks / durationMilliseconds;
        if (loop)
        {
            progress %= 1.0d;
        }

        return (float)Math.Clamp(progress, 0.0d, 1.0d);
    }

    private static float ComputeStableUnitValue(string value)
    {
        unchecked
        {
            uint hash = 2166136261u;
            foreach (char character in value)
            {
                hash ^= character;
                hash *= 16777619u;
            }

            return (hash & 0xFFFFu) / 65535.0f;
        }
    }

    private static float EaseOutCubic(float value)
    {
        float inverse = 1.0f - value;
        return 1.0f - (inverse * inverse * inverse);
    }

    private static float EaseOutQuart(float value)
    {
        float inverse = 1.0f - value;
        return 1.0f - (inverse * inverse * inverse * inverse);
    }

    private static float EaseOutQuadratic(float value)
    {
        return 1.0f - ((1.0f - value) * (1.0f - value));
    }

    private static float ApplyTranslationEasing(float value, TranslationEasing translationEasing)
    {
        return translationEasing switch
        {
            TranslationEasing.CubicOut => EaseOutCubic(value),
            TranslationEasing.BounceOut => EaseOutBounce(value),
            TranslationEasing.ElasticOut => EaseOutElastic(value),
            _ => value
        };
    }

    private static float EaseOutBounce(float value)
    {
        const float n1 = 7.5625f;
        const float d1 = 2.75f;

        if (value < 1.0f / d1)
        {
            return n1 * value * value;
        }

        if (value < 2.0f / d1)
        {
            value -= 1.5f / d1;
            return (n1 * value * value) + 0.75f;
        }

        if (value < 2.5f / d1)
        {
            value -= 2.25f / d1;
            return (n1 * value * value) + 0.9375f;
        }

        value -= 2.625f / d1;
        return (n1 * value * value) + 0.984375f;
    }

    private static float EaseOutElastic(float value)
    {
        if (value <= 0.0f)
        {
            return 0.0f;
        }

        if (value >= 1.0f)
        {
            return 1.0f;
        }

        const float c4 = (2.0f * (float)Math.PI) / 3.0f;
        return (float)(Math.Pow(2.0d, -10.0d * value) * Math.Sin(((value * 10.0f) - 0.75f) * c4) + 1.0d);
    }

    private static void InferScreenSize(UIObject obj, out float screenWidth, out float screenHeight)
    {
        screenWidth = Math.Max(1.0f, obj.SceneParams.ViewportWidth);
        screenHeight = Math.Max(1.0f, obj.SceneParams.ViewportHeight);
    }

    private static float ParseFloatOrDefault(string value, float fallback)
    {
        return float.TryParse(
            value.Trim(),
            NumberStyles.Float | NumberStyles.AllowThousands,
            CultureInfo.InvariantCulture,
            out float parsed)
            ? parsed
            : fallback;
    }

    private static void ComputeArmEndpoint(
        float baseCenterX,
        float baseCenterY,
        AnimationDirection direction,
        float baseAngle,
        float length,
        float amplitudeDegrees,
        float progress,
        out float endpointX,
        out float endpointY)
    {
        float extensionSign = direction == AnimationDirection.Right ? 1.0f : -1.0f;
        float swing = ComputeJuggleArmSwing(progress);
        float pivotAngle = NormalizeDegrees(baseAngle - (extensionSign * amplitudeDegrees * swing));

        CreateUnitVector(baseAngle, out float baseUnitX, out float baseUnitY);
        float shoulderX = baseCenterX - (baseUnitX * extensionSign * length);
        float shoulderY = baseCenterY - (baseUnitY * extensionSign * length);

        CreateUnitVector(pivotAngle, out float pivotUnitX, out float pivotUnitY);
        endpointX = shoulderX + (pivotUnitX * extensionSign * length);
        endpointY = shoulderY + (pivotUnitY * extensionSign * length);
    }

    private static float ComputeGroundImpactTime(float startY, float velocityY, float gravity, float groundY, float fallback)
    {
        float a = 0.5f * gravity;
        float b = velocityY;
        float c = startY - groundY;
        float discriminant = (b * b) - (4.0f * a * c);
        if (discriminant <= 0.0f || Math.Abs(a) < float.Epsilon)
        {
            return Math.Max(0.05f, fallback * 0.58f);
        }

        float sqrt = MathF.Sqrt(discriminant);
        float first = (-b - sqrt) / (2.0f * a);
        float second = (-b + sqrt) / (2.0f * a);
        if (first > 0.02f)
        {
            return first;
        }

        if (second > 0.02f)
        {
            return second;
        }

        return Math.Max(0.05f, fallback * 0.58f);
    }

    private static void CreateUnitVector(float angleDegrees, out float unitX, out float unitY)
    {
        double radians = angleDegrees * Math.PI / 180.0d;
        unitX = (float)Math.Cos(radians);
        unitY = (float)Math.Sin(radians);
    }

    private static AnimationDirection ParseDirection(string value)
    {
        string normalized = value.Trim().ToLowerInvariant();
        return normalized switch
        {
            "top" => AnimationDirection.Top,
            "right" => AnimationDirection.Right,
            "left" => AnimationDirection.Left,
            "bottom" => AnimationDirection.Bottom,
            _ => AnimationDirection.None
        };
    }

    private static float Lerp(float start, float end, float amount)
    {
        return start + ((end - start) * amount);
    }

    private static float NormalizeDegrees(float value)
    {
        float normalized = value % 360.0f;
        if (normalized < 0.0f)
        {
            normalized += 360.0f;
        }

        return normalized;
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

    private enum AnimationDirection
    {
        None,
        Top,
        Right,
        Left,
        Bottom
    }

    private enum TranslationEasing
    {
        Linear,
        CubicOut,
        BounceOut,
        ElasticOut
    }
}

