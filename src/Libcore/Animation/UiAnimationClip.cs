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

namespace Khameleon.LibCore.Animation;

public sealed class UiAnimationClip
{
    public string Name = string.Empty;
    public TimeSpan Delay = TimeSpan.Zero;
    public bool Loop;

    // How the clip's offsets and sizes map from skin units to pixels. None scales X by screen width / 8192 and Y by
    // screen height / 8192, so equal X and Y distances are unequal on a non-square screen and a circular path comes
    // out as a flattened ellipse. Horizontal, Vertical and Both use one factor for both axes (the width factor, the
    // height factor, or the smaller of the two), as AspectRatioConstraint does for shape sizes, so the clip keeps
    // its shape. Absolute positions are screen places and always scale per axis.
    public UiAspectConstraint AspectConstraint = UiAspectConstraint.None;
    public List<UiAnimationStep> Steps = [];

    public TimeSpan GetTotalDuration()
    {
        TimeSpan total = Delay;
        foreach (UiAnimationStep step in Steps)
        {
            total += step.Duration;
        }

        return total;
    }

    public UiAnimationClip Clone()
    {
        UiAnimationClip clone = new UiAnimationClip
        {
            Name = Name,
            Delay = Delay,
            Loop = Loop,
            AspectConstraint = AspectConstraint
        };

        foreach (UiAnimationStep step in Steps)
        {
            clone.Steps.Add(step.Clone());
        }

        return clone;
    }
}

