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
using Khameleon.LibCore.Primitives;
using Khameleon.LibCore.Animation;
using Khameleon.LibCore.Input;
using Khameleon.LibCore.Scene;

namespace Khameleon.LibCore.UI;

public sealed class SkinScreen
{
    public string Name = string.Empty;
    public string ListItemType = "GameList";
    public string EmulatorFile = string.Empty;
    public string GameCategoryFile = string.Empty;
    public KHColor BackgroundColor = KHColor.Black;
    public UIObject? BackgroundObject;
    public List<UIObject> Objects = [];
    public KHScene Scene = new();
    public TimeSpan GetTriggeredAnimationDuration(
        UiAnimationLibrary animationLibrary,
        EventCode eventCode,
        TimeSpan? firstStepDurationOverride = null)
    {
        List<UIObject> objects = new List<UIObject>();
        if (BackgroundObject is not null)
        {
            objects.Add(BackgroundObject);
        }

        objects.AddRange(Objects);
        return UiEventAnimationRuntime.GetTriggeredAnimationDuration(objects, animationLibrary, eventCode, firstStepDurationOverride);
    }

    public bool HasActiveTriggeredAnimation(
        UiAnimationLibrary animationLibrary,
        EventCode eventCode,
        long activeAnimationStartedTicks,
        long frameTicks,
        TimeSpan? firstStepDurationOverride = null)
    {
        List<UIObject> objects = new List<UIObject>();
        if (BackgroundObject is not null)
        {
            objects.Add(BackgroundObject);
        }

        objects.AddRange(Objects);
        return UiEventAnimationRuntime.HasActiveTriggeredAnimation(
            objects,
            animationLibrary,
            eventCode,
            activeAnimationStartedTicks,
            frameTicks,
            firstStepDurationOverride);
    }
}


