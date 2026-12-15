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
namespace Khameleon.LibCore.Animation;

public sealed class UiAnimationStep
{
    public TimeSpan Duration = TimeSpan.Zero;
    public Dictionary<UiAnimationVariableKind, UiAnimationVariable> Variables = [];
    public UiAnimationStep Clone()
    {
        UiAnimationStep clone = new UiAnimationStep
        {
            Duration = Duration
        };

        foreach (KeyValuePair<UiAnimationVariableKind, UiAnimationVariable> pair in Variables)
        {
            clone.Variables[pair.Key] = pair.Value.Clone();
        }

        return clone;
    }
}

