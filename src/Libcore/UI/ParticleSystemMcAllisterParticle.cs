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

namespace Khameleon.LibCore.UI;

public sealed class ParticleSystemMcAllisterParticle
{
    public KHPoint Position;
    public float PositionZ;
    public KHPoint Velocity;
    public float VelocityZ;
    public float Width;
    public float Height;
    public float Depth;
    public float AgeSeconds;
    public float Opacity = 1.0f;
    public float RotationDegrees;
    public float RotationVelocityDegrees;
    public float RotationDegreesX;
    public float RotationDegreesY;
    public float RotationDegreesZ;
    public float RotationVelocityDegreesX;
    public float RotationVelocityDegreesY;
    public float RotationVelocityDegreesZ;
    public KHColor Color = KHColor.White;
    public string ShapeSubtype = string.Empty;
    public string TextureType = string.Empty;
}



