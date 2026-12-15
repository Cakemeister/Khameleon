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
using Khameleon.LibCore.Games;
using Khameleon.LibCore.Input;
using Khameleon.LibCore.UI;

namespace Khameleon.LibCore.Animation;

public static class UiObjectAnimationState
{
    public static bool HasActiveTriggeredAnimation(
        UIObject templateObject,
        UiAnimationLibrary animationLibrary,
        EventCode activeEventCode,
        long activeAnimationStartedTicks,
        long frameTicks,
        TimeSpan? firstStepDurationOverride = null)
    {
        return UiEventAnimationRuntime.HasActiveTriggeredAnimation(
            templateObject,
            animationLibrary,
            activeEventCode,
            activeAnimationStartedTicks,
            frameTicks,
            firstStepDurationOverride);
    }

    public static int ResolveAnimatedListOffset(
        UIObject templateObject,
        UiAnimationLibrary animationLibrary,
        EventCode activeEventCode,
        long activeAnimationStartedTicks,
        long frameTicks,
        int listOffset,
        TimeSpan? firstStepDurationOverride = null)
    {
        if (!HasActiveTriggeredAnimation(
                templateObject,
                animationLibrary,
                activeEventCode,
                activeAnimationStartedTicks,
                frameTicks,
                firstStepDurationOverride))
        {
            return listOffset;
        }

        // Navigation updates the active list before the transition frame is built.
        // Keep each moving object's configured offset relative to that new selection.
        return listOffset;
    }

    public static GameEntry? ResolveAnimatedEntry(
        GameList list,
        UIObject templateObject,
        UiAnimationLibrary animationLibrary,
        EventCode activeEventCode,
        long activeAnimationStartedTicks,
        long frameTicks,
        int listOffset,
        GameEntry? currentEntry,
        TimeSpan? firstStepDurationOverride = null)
    {
        int animatedOffset = ResolveAnimatedListOffset(
            templateObject,
            animationLibrary,
            activeEventCode,
            activeAnimationStartedTicks,
            frameTicks,
            listOffset,
            firstStepDurationOverride);

        return list.FindByListoffset(animatedOffset) ?? currentEntry;
    }
}
