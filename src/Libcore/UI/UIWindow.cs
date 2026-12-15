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
using Khameleon.LibCore.Input;

namespace Khameleon.LibCore.UI;

public sealed class UIWindow : UIObject
{
    public string Title = "Window";
    public KHColor TitleBarColor = KHColor.FromArgb(210, 0, 128, 0);
    public KHColor TitleColor = KHColor.White;
    public KHColor BackgroundColor = KHColor.FromArgb(180, 24, 28, 36);
    public bool Moving;
    public List<UIObject> Children = new List<UIObject>();
    public UIWindow CreateRuntimeClone(
        Func<UIObject, UIObject?> childCloner,
        Skin templateSkin,
        EventCode activeAnimationEventCode,
        long activeAnimationStartedTicks,
        long frameTicks,
        TimeSpan triggeredAnimationStepDurationOverride)
    {
        UIWindow window = new UIWindow
        {
            Title = Title,
            TitleBarColor = TitleBarColor,
            TitleColor = TitleColor,
            BackgroundColor = BackgroundColor,
            Moving = Moving
        };

        window.CopySharedPropertiesFrom(this);
        foreach (UIObject child in Children)
        {
            UIObject? childClone = childCloner(child);
            if (childClone is not null)
            {
                window.Children.Add(childClone);
            }
        }

        window.ApplyRuntimeAnimations(this, templateSkin, activeAnimationEventCode, activeAnimationStartedTicks, frameTicks, triggeredAnimationStepDurationOverride);
        return window;
    }
}


