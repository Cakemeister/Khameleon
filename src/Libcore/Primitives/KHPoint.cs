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

public struct KHPoint : IEquatable<KHPoint>
{
    public KHPoint(float x, float y)
    {
        X = x;
        Y = y;
    }

    public float X;
    public float Y;
    public void Set(float x, float y)
    {
        X = x;
        Y = y;
    }

    public bool IsEmpty()
    {
        return X == 0f && Y == 0f;
    }

    public static readonly KHPoint Empty = default;

    public bool Equals(KHPoint other) => X.Equals(other.X) && Y.Equals(other.Y);

    public override bool Equals(object? obj) => obj is KHPoint other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(X, Y);

    public static bool operator ==(KHPoint left, KHPoint right) => left.Equals(right);

    public static bool operator !=(KHPoint left, KHPoint right) => !left.Equals(right);

    public static KHPoint operator +(KHPoint left, KHPoint right)
        => new(left.X + right.X, left.Y + right.Y);

    public override string ToString()
        => $"{{X={X}, Y={Y}}}";
}


