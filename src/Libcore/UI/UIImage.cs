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

using System.Diagnostics;
using Khameleon.LibCore.Animation;
using Khameleon.LibCore.Images;
using Khameleon.LibCore.Input;

namespace Khameleon.LibCore.UI;

public sealed class UIImage : UIObject
{
    private string _lastResolutionKey = string.Empty;

    public string Subtype = string.Empty;
    public TextureAsset Asset = new();
    public float Opacity = 1f;
    // Scroll positions are doubles: speed x elapsed time grows without bound, and a float loses whole pixels of
    // precision within hours, which makes the scrolling step instead of glide. The renderer wraps them by the tile size.
    public double ScrollPositionX;
    public double ScrollPositionY;
    public double ScrollPositionZ;
    public float ScrollSpeedX;
    public float ScrollSpeedY;
    public float ScrollSpeedZ;

    public bool PreserveLoadedAsset()
    {
        return IsPreservedAssetSubtype(Subtype);
    }

    public static bool GetDefaultDelayWhenScrolling(string subtype)
    {
        string normalizedSubtype = NormalizeSubtype(subtype);
        return normalizedSubtype switch
        {
            "static" => false,
            "emulator" => false,
            "category" => false,
            _ => true
        };
    }

    public static UiAspectConstraint GetDefaultAspectConstraint(string subtype)
    {
        string normalizedSubtype = NormalizeSubtype(subtype);
        return normalizedSubtype switch
        {
            "static" => UiAspectConstraint.None,
            "emulator" => UiAspectConstraint.Both,
            "category" => UiAspectConstraint.Both,
            "snapshot" => UiAspectConstraint.None,
            "snap" => UiAspectConstraint.None,
            "marquee" => UiAspectConstraint.Both,
            "title" => UiAspectConstraint.Both,
            "cabinet" => UiAspectConstraint.Both,
            "flyer" => UiAspectConstraint.Both,
            "controlpanel" => UiAspectConstraint.Both,
            "cpanel" => UiAspectConstraint.Both,
            "bezel" => UiAspectConstraint.Both,
            "boxart" => UiAspectConstraint.Both,
            "cover" => UiAspectConstraint.Both,
            "controls" => UiAspectConstraint.Both,
            "gameother1" => UiAspectConstraint.Both,
            "gameother2" => UiAspectConstraint.Both,
            "gameother3" => UiAspectConstraint.Both,
            "gameother4" => UiAspectConstraint.Both,
            "emulatorother1" => UiAspectConstraint.Both,
            "emulatorother2" => UiAspectConstraint.Both,
            "emulatorother3" => UiAspectConstraint.Both,
            "emulatorother4" => UiAspectConstraint.Both,
            "categoryother1" => UiAspectConstraint.Both,
            "categoryother2" => UiAspectConstraint.Both,
            "categoryother3" => UiAspectConstraint.Both,
            "categoryother4" => UiAspectConstraint.Both,
            "gamemovieoverlay" => UiAspectConstraint.Both,
            "emulatormovieoverlay" => UiAspectConstraint.Both,
            "categorymovieoverlay" => UiAspectConstraint.Both,
            "particle" => UiAspectConstraint.Both,
            _ => UiAspectConstraint.None
        };
    }

    public UIImage CreateRuntimeClone(
        UiAssetResolutionContext context,
        TimeSpan timeSinceLastInput,
        TimeSpan mediaDelay,
        Skin templateSkin,
        EventCode activeAnimationEventCode,
        long activeAnimationStartedTicks,
        long frameTicks,
        TimeSpan triggeredAnimationStepDurationOverride)
    {
        UpdateRuntimeState(context, timeSinceLastInput, mediaDelay, frameTicks);

        UIImage image = new UIImage
        {
            Subtype = Subtype,
            Opacity = Opacity,
            ScrollPositionX = ScrollPositionX,
            ScrollPositionY = ScrollPositionY,
            ScrollPositionZ = ScrollPositionZ,
            ScrollSpeedX = ScrollSpeedX,
            ScrollSpeedY = ScrollSpeedY,
            ScrollSpeedZ = ScrollSpeedZ,
            Asset = Asset.Clone()
        };

        image.CopySharedPropertiesFrom(this);
        image.ApplyRuntimeAnimations(this, templateSkin, activeAnimationEventCode, activeAnimationStartedTicks, frameTicks, triggeredAnimationStepDurationOverride);
        return image;
    }

    public void UpdateRuntimeState(
        UiAssetResolutionContext context,
        TimeSpan timeSinceLastInput,
        TimeSpan mediaDelay,
        long frameTicks)
    {
        if (!ShouldDelayRender(timeSinceLastInput, mediaDelay))
        {
            RefreshContents(context);
        }

        ScrollPositionX = ComputeScrollPosition(ScrollSpeedX, frameTicks);
        ScrollPositionY = ComputeScrollPosition(ScrollSpeedY, frameTicks);
        ScrollPositionZ = ComputeScrollPosition(ScrollSpeedZ, frameTicks);
    }

    public void RefreshContents(UiAssetResolutionContext context)
    {
        string resolutionKey = BuildResolutionKey(context);
        bool shouldRefresh = Dirty
            || !string.Equals(_lastResolutionKey, resolutionKey, StringComparison.Ordinal);
        if (!shouldRefresh)
        {
            return;
        }

        string previousResolvedFileName = Asset.ResolvedFileName;
        string? resolvedPath = ResolveAssetPath(context);
        if (string.IsNullOrWhiteSpace(resolvedPath) &&
            !string.IsNullOrWhiteSpace(previousResolvedFileName) &&
            ShouldPreserveResolvedAssetDuringNavigation(context))
        {
            Asset.ResolvedFileName = previousResolvedFileName;
            Dirty = false;
            return;
        }

        _lastResolutionKey = resolutionKey;
    }

    public string? ResolveAssetPath(UiAssetResolutionContext context)
    {
        string? resolvedPath = UiAssetResolver.ResolveImagePath(this, context);
        Asset.ResolvedFileName = resolvedPath ?? string.Empty;
        Dirty = false;
        return resolvedPath;
    }

    public string? GetResolvedAssetPath()
    {
        if (string.IsNullOrWhiteSpace(Asset.ResolvedFileName))
        {
            return null;
        }

        return Asset.ResolvedFileName;
    }

    public bool CanRenderResolvedAsset()
    {
        return !Dirty && !string.IsNullOrWhiteSpace(Asset.ResolvedFileName);
    }

    public void Stop()
    {
        Dirty = true;
    }

    // Scrolling runs off a high-resolution clock rather than the frame's millisecond tick count: on Windows that
    // count only advances every ~15.6 ms, so at 60 fps some frames would not move and others would jump.
    private static readonly long s_scrollClockOrigin = Stopwatch.GetTimestamp();

    private static double ComputeScrollPosition(float scrollSpeed, long frameTicks)
    {
        _ = frameTicks;
        if (Math.Abs(scrollSpeed) < float.Epsilon)
        {
            return 0.0d;
        }

        double seconds = Stopwatch.GetElapsedTime(s_scrollClockOrigin).TotalSeconds;
        return scrollSpeed * seconds;
    }

    private static bool IsPreservedAssetSubtype(string subtype)
    {
        string normalizedSubtype = NormalizeSubtype(subtype);
        return normalizedSubtype == "static"
            || normalizedSubtype == "emulator"
            || normalizedSubtype == "category";
    }

    private bool ShouldPreserveResolvedAssetDuringNavigation(UiAssetResolutionContext context)
    {
        if (context.ActiveAnimationEventCode is not (
                EventCode.PrevItem or
                EventCode.NextItem or
                EventCode.PrevGame or
                EventCode.NextGame or
                EventCode.PrevCategory or
                EventCode.NextCategory or
                EventCode.PrevEmulator or
                EventCode.NextEmulator))
        {
            return false;
        }

        return UiObjectAnimationState.HasActiveTriggeredAnimation(
            this,
            context.AnimationLibrary,
            context.ActiveAnimationEventCode,
            context.ActiveAnimationStartedTicks,
            context.FrameTicks,
            context.TriggeredAnimationStepDurationOverride);
    }

    private static string NormalizeSubtype(string subtype)
    {
        return new string(subtype.Where(static character => !char.IsWhiteSpace(character) && character != '_').ToArray()).ToLowerInvariant();
    }

    private string BuildResolutionKey(UiAssetResolutionContext context)
    {
        string resolvedRomName = UiAssetResolver.ResolveSelectedRomName(this, context);
        return string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{NormalizeSubtype(Subtype)}|{context.CurrentEmulatorFileName}|{context.CurrentCategoryFileName}|{resolvedRomName}|{context.UseSnapForMovie}|{Asset.FixedFileName}|{FixedFileName}");
    }
}

