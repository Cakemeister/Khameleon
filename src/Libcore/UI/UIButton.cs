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

public sealed class UIButton : UIObject
{
    public string Text = string.Empty;
    public string Action = string.Empty;
    public string FontName = "Segoe UI";
    public float FontSize = 16.0f;
    public KHColor ForeColor = KHColor.White;
    public KHColor BackgroundColor = KHColor.FromArgb(180, 36, 40, 48);
    public KHColor PressedBackgroundColor = KHColor.FromArgb(220, 72, 78, 92);
    public KHColor BorderColor = KHColor.FromArgb(200, 230, 230, 230);
    public bool Pressed;
    public UIButton CreateRuntimeClone(
        Skin templateSkin,
        EventCode activeAnimationEventCode,
        long activeAnimationStartedTicks,
        long frameTicks,
        TimeSpan triggeredAnimationStepDurationOverride)
    {
        UIButton button = new UIButton
        {
            Text = Text,
            Action = Action,
            FontName = FontName,
            FontSize = FontSize,
            ForeColor = ForeColor,
            BackgroundColor = BackgroundColor,
            PressedBackgroundColor = PressedBackgroundColor,
            BorderColor = BorderColor,
            Pressed = Pressed
        };

        button.CopySharedPropertiesFrom(this);
        button.ApplyRuntimeAnimations(this, templateSkin, activeAnimationEventCode, activeAnimationStartedTicks, frameTicks, triggeredAnimationStepDurationOverride);
        return button;
    }
}


