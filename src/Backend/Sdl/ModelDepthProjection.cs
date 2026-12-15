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

namespace Khameleon.Backend.Sdl;

internal static class ModelDepthProjection
{
    internal static float Interpolate(float a, float b, float c, float wa, float wb, float wc)
        => (float)(1.0 / (wa / (double)Math.Max(1, a) + wb / (double)Math.Max(1, b) + wc / (double)Math.Max(1, c)));

    // The depth range the hyperbolic mapping below is fitted to, refreshed once per frame from the model
    // geometry actually on screen (see Sdl3GpuDraw.BeginRecording). Defaults to the old fixed 1..10000.
    //
    // WHY THIS IS NOT COSMETIC. The mapping is A + B/distance, so almost all of its resolution sits just
    // beyond `near`. With near = 1 and the corpus's models sitting at a camera distance of 2257..2870
    // (measured, KHDEBUG_DEPTH_RANGE=1), there is essentially none left out there. Two surfaces a small
    // distance apart do not merely round to neighbouring depth values -- they round to the SAME float32:
    //
    //     near=1  far=10000, d=2300:  a 0.040-unit gap -> depth delta 0.0  (IDENTICAL values)
    //                                 a 0.097-unit gap -> depth delta 0.0  (IDENTICAL values)
    //                                 a 1.000-unit gap -> 3 ULP
    //     near=2000 far=3200, d=2300: 0.040 -> 1349 ULP,  0.097 -> 3271 ULP
    //
    // Those two gaps are exactly Aliens' side art (0.04 units proud of its panel) and Golden Tee's 0.097
    // tie -- the two surfaces the user still sees flickering. The depth buffer physically could not tell
    // them apart, which is why every previous attempt at this bug family (draw order, batching, decal
    // bias) failed: none of them addressed the fact that the two surfaces had equal depth.
    private static double _near = 1;
    private static double _far = 10000;

    // Fit to what is actually being drawn. Margin absorbs camera movement between the frame measured and
    // the frame rendered; anything still outside is clamped by Project, which keeps it in front of or
    // behind everything rather than producing a wrong ordering.
    internal static void SetRange(float lo, float hi)
    {
        if (!float.IsFinite(lo) || !float.IsFinite(hi) || hi <= lo)
        {
            return;
        }

        double near = Math.Max(1.0, lo * 0.95);
        double far = Math.Max(near + 1.0, hi * 1.05);
        _near = near;
        _far = far;
    }

    // CPU model projection divides screen X/Y by camera distance. Its depth must
    // therefore be A + B/distance, so clip Z is linear before division by W.
    // Linear camera distance in NDC instead makes overlapping planar triangles
    // disagree wherever their vertices/diagonals differ. Changing near/far keeps
    // that form -- only A and B move -- so the interpolation stays correct.
    internal static float Project(float distance)
    {
        double near = _near, far = _far;
        double d = Math.Clamp((double)distance, near, far);
        double normalized = (far / (far - near)) * (1 - near / d);
        // Preserve the model depth interval used alongside the 2D UI layers.
        return (float)(0.001 + 0.997 * normalized);
    }
}
