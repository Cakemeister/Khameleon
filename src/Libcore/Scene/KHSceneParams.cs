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
namespace Khameleon.LibCore.Scene;

public sealed class KHSceneParams
{
    public float CenterX;
    public float CenterY;
    public float CenterZ;
    public float SizeX;
    public float SizeY;
    public float SizeZ;
    public float AngleX;
    public float AngleY;
    public float AngleZ;
    public float Radius;
    public float Opacity = 1f;
    public float ViewportWidth = 800f;
    public float ViewportHeight = 600f;
    public KHSceneParams Clone()
        => new()
        {
            CenterX = CenterX,
            CenterY = CenterY,
            CenterZ = CenterZ,
            SizeX = SizeX,
            SizeY = SizeY,
            SizeZ = SizeZ,
            AngleX = AngleX,
            AngleY = AngleY,
            AngleZ = AngleZ,
            Radius = Radius,
            Opacity = Opacity,
            ViewportWidth = ViewportWidth,
            ViewportHeight = ViewportHeight
        };
}

