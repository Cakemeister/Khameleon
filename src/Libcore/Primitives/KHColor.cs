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

namespace Khameleon.LibCore.Primitives;

// for cross-platform compatibility, do not import System.Drawing or any other Windows-specific library.

public struct KHColor : IEquatable<KHColor>
{
    public KHColor(byte r, byte g, byte b, byte a = 255)
    {
        A = a;
        R = r;
        G = g;
        B = b;
    }

    public byte A;

    public byte R;

    public byte G;

    public byte B;

    public static readonly KHColor Empty = default;

    public static readonly KHColor Transparent = FromArgb(0, 255, 255, 255);

    public static readonly KHColor Black = FromArgb(255, 0, 0, 0);

    public static readonly KHColor White = FromArgb(255, 255, 255, 255);

    public static readonly KHColor Gainsboro = FromArgb(255, 220, 220, 220);

    public static KHColor FromArgb(int red, int green, int blue)
        => FromArgb(255, red, green, blue);

    public static KHColor FromArgb(int alpha, int red, int green, int blue)
        => new(
            (byte)Math.Clamp(red, 0, 255),
            (byte)Math.Clamp(green, 0, 255),
            (byte)Math.Clamp(blue, 0, 255),
            (byte)Math.Clamp(alpha, 0, 255));

    public static KHColor FromArgb(int alpha, KHColor baseColor)
        => FromArgb(alpha, baseColor.R, baseColor.G, baseColor.B);

    public int ToArgb()
    {
        uint argb = ((uint)A << 24) | ((uint)R << 16) | ((uint)G << 8) | B;
        return unchecked((int)argb);
    }

    public bool Equals(KHColor other)
    {
        return A == other.A && R == other.R && G == other.G && B == other.B;
    }

    public override bool Equals(object? obj) => obj is KHColor other && Equals(other);

    public override int GetHashCode()
    {
        return HashCode.Combine(A, R, G, B);
    }

    public static bool operator ==(KHColor left, KHColor right) => left.Equals(right);

    public static bool operator !=(KHColor left, KHColor right) => !left.Equals(right);

    public override string ToString()
        => $"KHColor [A={A}, R={R}, G={G}, B={B}]";
}

