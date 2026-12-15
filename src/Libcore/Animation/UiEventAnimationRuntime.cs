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
using Khameleon.LibCore.Input;
using Khameleon.LibCore.UI;

namespace Khameleon.LibCore.Animation;

public static class UiEventAnimationRuntime
{
    public static bool HasActiveTriggeredAnimation(
        IEnumerable<UIObject> objects,
        UiAnimationLibrary animationLibrary,
        EventCode activeEventCode,
        long activeAnimationStartedTicks,
        long frameTicks,
        TimeSpan? firstStepDurationOverride = null)
    {
        Queue<UIObject> pendingObjects = new Queue<UIObject>();

        foreach (UIObject uiObject in objects)
        {
            pendingObjects.Enqueue(uiObject);
        }

        while (pendingObjects.Count > 0)
        {
            UIObject uiObject = pendingObjects.Dequeue();
            if (HasActiveTriggeredAnimation(
                    uiObject,
                    animationLibrary,
                    activeEventCode,
                    activeAnimationStartedTicks,
                    frameTicks,
                    firstStepDurationOverride))
            {
                return true;
            }

            if (uiObject is UIPanel panel)
            {
                foreach (UIObject child in panel.Children)
                {
                    pendingObjects.Enqueue(child);
                }
            }
            else if (uiObject is UIWindow window)
            {
                foreach (UIObject child in window.Children)
                {
                    pendingObjects.Enqueue(child);
                }
            }
        }

        return false;
    }

    public static TimeSpan GetTriggeredAnimationDuration(
        IEnumerable<UIObject> objects,
        UiAnimationLibrary animationLibrary,
        EventCode activeEventCode,
        TimeSpan? firstStepDurationOverride = null)
    {
        TimeSpan maximumDuration = TimeSpan.Zero;
        Queue<UIObject> pendingObjects = new Queue<UIObject>();

        foreach (UIObject uiObject in objects)
        {
            pendingObjects.Enqueue(uiObject);
        }

        while (pendingObjects.Count > 0)
        {
            UIObject uiObject = pendingObjects.Dequeue();
            maximumDuration = Max(maximumDuration, GetTriggeredAnimationDuration(uiObject, animationLibrary, activeEventCode, firstStepDurationOverride));

            if (uiObject is UIPanel panel)
            {
                foreach (UIObject child in panel.Children)
                {
                    pendingObjects.Enqueue(child);
                }
            }
            else if (uiObject is UIWindow window)
            {
                foreach (UIObject child in window.Children)
                {
                    pendingObjects.Enqueue(child);
                }
            }
        }

        return maximumDuration;
    }

    public static TimeSpan GetTriggeredAnimationDuration(
        UIObject templateObject,
        UiAnimationLibrary animationLibrary,
        EventCode activeEventCode,
        TimeSpan? firstStepDurationOverride = null)
    {
        TimeSpan maximumDuration = TimeSpan.Zero;

        foreach (UiEventAnimation eventAnimation in templateObject.GetEventAnimations(activeEventCode))
        {
            UiAnimationClip? clip = animationLibrary.Find(eventAnimation.AnimationName);
            if (clip is null || clip.Loop)
            {
                continue;
            }

            maximumDuration = Max(maximumDuration, UiAnimationRuntime.GetEffectiveTotalDuration(clip, firstStepDurationOverride));
        }

        return maximumDuration;
    }

    public static bool HasActiveTriggeredAnimation(
        UIObject templateObject,
        UiAnimationLibrary animationLibrary,
        EventCode activeEventCode,
        long activeAnimationStartedTicks,
        long frameTicks,
        TimeSpan? firstStepDurationOverride = null)
    {
        foreach (UiEventAnimation eventAnimation in templateObject.GetEventAnimations(activeEventCode))
        {
            UiAnimationClip? clip = animationLibrary.Find(eventAnimation.AnimationName);
            if (clip is null)
            {
                continue;
            }

            if (IsAnimationActive(clip, activeAnimationStartedTicks, frameTicks, firstStepDurationOverride))
            {
                return true;
            }
        }

        return false;
    }

    public static bool ApplyTriggeredAnimations(
        UIObject obj,
        UIObject templateObject,
        UiAnimationLibrary animationLibrary,
        EventCode activeEventCode,
        long activeAnimationStartedTicks,
        long frameTicks,
        TimeSpan? firstStepDurationOverride = null)
    {
        bool applied = false;

        foreach (UiEventAnimation eventAnimation in templateObject.GetEventAnimations(activeEventCode))
        {
            UiAnimationClip? clip = animationLibrary.Find(eventAnimation.AnimationName);
            if (clip is null)
            {
                continue;
            }

            // A finished clip normally lets the object return to its resting pose. Exit animations are the last
            // thing on screen while the frontend closes, so they keep their final pose (spun away, faded out)
            // instead of putting everything back; UiAnimationRuntime.Apply holds a finished clip at its end.
            if (!IsAnimationActive(clip, activeAnimationStartedTicks, frameTicks, firstStepDurationOverride)
                && activeEventCode != EventCode.ExitFrontend)
            {
                continue;
            }

            UiAnimationRuntime.Apply(obj, clip, activeAnimationStartedTicks, frameTicks, firstStepDurationOverride);
            applied = true;
        }

        return applied;
    }

    public static bool ApplyRestAnimations(
        UIObject obj,
        UIObject templateObject,
        UiAnimationLibrary animationLibrary,
        long frameTicks)
    {
        bool applied = false;

        foreach (UiEventAnimation eventAnimation in templateObject.GetEventAnimations(EventCode.Rest))
        {
            UiAnimationClip? clip = animationLibrary.Find(eventAnimation.AnimationName);
            if (clip is null)
            {
                continue;
            }

            UiAnimationRuntime.Apply(obj, clip, 0L, frameTicks);
            applied = true;
        }

        return applied;
    }

    private static bool IsAnimationActive(
        UiAnimationClip clip,
        long animationStartTicks,
        long frameTicks,
        TimeSpan? firstStepDurationOverride)
    {
        if (clip.Loop)
        {
            return true;
        }

        long elapsedTicks = Math.Max(0L, frameTicks - animationStartTicks);
        long totalDurationTicks = Math.Max(0L, (long)UiAnimationRuntime.GetEffectiveTotalDuration(clip, firstStepDurationOverride).TotalMilliseconds);

        if (totalDurationTicks <= 0L)
        {
            return false;
        }

        return elapsedTicks <= totalDurationTicks;
    }

    private static TimeSpan Max(TimeSpan left, TimeSpan right)
    {
        return left >= right ? left : right;
    }
}
