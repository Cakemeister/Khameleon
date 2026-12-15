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

namespace Khameleon.LibCore.Animation;

// The frontend's clock for animation, input and frame timing, in milliseconds.
//
// Environment.TickCount64 only advances every ~15.6 ms on Windows, so at 60 fps animations sampled from it would sit
// still for one frame and jump two frames' worth the next. This clock runs off the high-resolution Stopwatch but stays
// on the TickCount64 scale (it starts at TickCount64's value), so it still compares sensibly with tick counts taken
// elsewhere.
public static class AnimationClock
{
    private static readonly long s_originTickCount = Environment.TickCount64;
    private static readonly long s_originTimestamp = Stopwatch.GetTimestamp();

    public static long Milliseconds
        => s_originTickCount + (long)Stopwatch.GetElapsedTime(s_originTimestamp).TotalMilliseconds;
}
