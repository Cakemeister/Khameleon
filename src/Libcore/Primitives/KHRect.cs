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

public struct KHRect : IEquatable<KHRect>
{
    public KHRect(float x, float y, float width, float height)
    {
        X = x;
        Y = y;
        Width = width;
        Height = height;
    }

    public float X;
    public float Y;
    public float Width;
    public float Height;

    public float W
    {
        get => Width;
        set => Width = value;
    }

    public float H
    {
        get => Height;
        set => Height = value;
    }

    public float Right
    {
        get => GetRight();
        set => SetRight(value);
    }

    public float Bottom
    {
        get => GetBottom();
        set => SetBottom(value);
    }

    public float GetLeft()
    {
        return X;
    }

    public void SetLeft(float value)
    {
        float right = GetRight();
        X = value;
        Width = right - value;
    }

    public float GetTop()
    {
        return Y;
    }

    public void SetTop(float value)
    {
        float bottom = GetBottom();
        Y = value;
        Height = bottom - value;
    }

    public float GetRight()
    {
        return X + Width;
    }

    public void SetRight(float value)
    {
        Width = value - X;
    }

    public float GetBottom()
    {
        return Y + Height;
    }

    public void SetBottom(float value)
    {
        Height = value - Y;
    }

    public bool IsEmpty()
    {
        return Width == 0f && Height == 0f && X == 0f && Y == 0f;
    }

    public static readonly KHRect Empty = default;

    public static KHRect FromLTRB(float left, float top, float right, float bottom)
        => new(left, top, right - left, bottom - top);

    public void SetRect(float left, float top, float right, float bottom)
    {
        X = left;
        Y = top;
        Width = right - left;
        Height = bottom - top;
    }

    public void OffsetRect(float x, float y)
    {
        X += x;
        Y += y;
    }

    public void SetSize(float width, float height)
    {
        Width = width;
        Height = height;
    }

    public bool InRect(float x, float y)
        => x > GetLeft() && x < GetRight() && y > GetTop() && y < GetBottom();

    public bool Contains(float x, float y)
        => x >= GetLeft() && x <= GetRight() && y >= GetTop() && y <= GetBottom();

    public void Scale(float percentBigger)
    {
        float centerX = X + (Width / 2f);
        float centerY = Y + (Height / 2f);
        float scaledWidth = Width * percentBigger;
        float scaledHeight = Height * percentBigger;

        X = centerX - (scaledWidth / 2f);
        Y = centerY - (scaledHeight / 2f);
        Width = scaledWidth;
        Height = scaledHeight;
    }

    public bool Equals(KHRect other)
        => X.Equals(other.X) && Y.Equals(other.Y) && Width.Equals(other.Width) && Height.Equals(other.Height);

    public override bool Equals(object? obj) => obj is KHRect other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(X, Y, Width, Height);

    public static bool operator ==(KHRect left, KHRect right) => left.Equals(right);

    public static bool operator !=(KHRect left, KHRect right) => !left.Equals(right);

    public override string ToString()
        => $"{{X={X}, Y={Y}, Width={Width}, Height={Height}}}";
}


