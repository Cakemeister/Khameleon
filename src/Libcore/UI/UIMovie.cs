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

using Khameleon.LibCore.Images;
using Khameleon.LibCore.Input;

namespace Khameleon.LibCore.UI;

public sealed class UIMovie : UIObject
{
    private string _lastResolutionKey = string.Empty;

    public string Subtype = string.Empty;
    public TextureAsset Asset = new();
    public float Opacity = 1f;
    public bool Loop = true;
    public bool IsBackgroundMovie;
    public string FallbackImagePath = string.Empty;
    public static bool GetDefaultDelayWhenScrolling()
    {
        return true;
    }

    public UIMovie CreateRuntimeClone(
        UiAssetResolutionContext context,
        TimeSpan timeSinceLastInput,
        TimeSpan mediaDelay,
        Skin templateSkin,
        EventCode activeAnimationEventCode,
        long activeAnimationStartedTicks,
        long frameTicks,
        TimeSpan triggeredAnimationStepDurationOverride)
    {
        UpdateRuntimeState(context, timeSinceLastInput, mediaDelay);

        UIMovie movie = new UIMovie
        {
            Subtype = Subtype,
            Opacity = Opacity,
            Loop = Loop,
            IsBackgroundMovie = IsBackgroundMovie,
            Asset = Asset.Clone()
        };

        movie.CopyRuntimeStateFrom(this);
        movie.CopySharedPropertiesFrom(this);
        movie.ApplyRuntimeAnimations(this, templateSkin, activeAnimationEventCode, activeAnimationStartedTicks, frameTicks, triggeredAnimationStepDurationOverride);
        return movie;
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

    public string? GetResolvedFallbackImagePath()
    {
        if (string.IsNullOrWhiteSpace(FallbackImagePath))
        {
            return null;
        }

        return FallbackImagePath;
    }

    public bool CanRenderFallbackImage()
    {
        return !string.IsNullOrWhiteSpace(FallbackImagePath);
    }

    public void CopyRuntimeStateFrom(UIMovie source)
    {
        FallbackImagePath = source.FallbackImagePath;
        _lastResolutionKey = source._lastResolutionKey;
    }

    public void Stop()
    {
        Dirty = true;
    }

    public void UpdateRuntimeState(
        UiAssetResolutionContext context,
        TimeSpan timeSinceLastInput,
        TimeSpan mediaDelay)
    {
        if (ShouldDelayRender(timeSinceLastInput, mediaDelay))
        {
            return;
        }

        RefreshContents(context);
        FallbackImagePath = ResolveFallbackImagePath(context) ?? string.Empty;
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

        ResolveAssetPath(context);
        _lastResolutionKey = resolutionKey;
    }

    public string? ResolveAssetPath(UiAssetResolutionContext context)
    {
        string? resolvedPath = UiAssetResolver.ResolveMoviePath(this, context);
        Asset.ResolvedFileName = resolvedPath ?? string.Empty;
        Dirty = false;
        return resolvedPath;
    }

    public string? ResolveFallbackImagePath(UiAssetResolutionContext context)
    {
        return UiAssetResolver.ResolveMovieFallbackImagePath(this, context);
    }

    private string BuildResolutionKey(UiAssetResolutionContext context)
    {
        string resolvedRomName = UiAssetResolver.ResolveSelectedRomName(this, context);
        return string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{Subtype.Trim()}|{context.CurrentEmulatorFileName}|{context.CurrentCategoryFileName}|{resolvedRomName}|{context.UseSnapForMovie}|{Asset.FixedFileName}|{FixedFileName}");
    }
}

