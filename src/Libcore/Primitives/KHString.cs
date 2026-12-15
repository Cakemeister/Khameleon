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

namespace Libcore.Primitives;

public sealed class KHString : IEquatable<KHString>, IEquatable<string>
{
    private readonly string _value;

    public KHString()
        : this(string.Empty)
    {
    }

    public KHString(string? value)
    {
        _value = value ?? string.Empty;
    }

    public int GetLength()
    {
        return _value.Length;
    }

    public bool IsEmptyString()
    {
        return _value.Length == 0;
    }

    public KHString ToLower() => new(_value.ToLowerInvariant());

    public KHString ToUpper() => new(_value.ToUpperInvariant());

    public KHString Trimmed() => new(_value.Trim());

    public KHString Left(int count) => new(count <= 0 ? string.Empty : _value[..Math.Min(count, _value.Length)]);

    public KHString Right(int count) => new(count <= 0 ? string.Empty : _value[Math.Max(0, _value.Length - count)..]);

    public KHString Mid(int index)
        => index < 0 || index >= _value.Length ? new KHString() : new(_value[index..]);

    public KHString Mid(int index, int count)
    {
        if (index < 0 || index >= _value.Length || count <= 0)
        {
            return new KHString();
        }

        return new KHString(_value.Substring(index, Math.Min(count, _value.Length - index)));
    }

    public bool StartsWith(string value, StringComparison comparison = StringComparison.Ordinal)
        => _value.StartsWith(value, comparison);

    public bool EndsWith(string value, StringComparison comparison = StringComparison.Ordinal)
        => _value.EndsWith(value, comparison);

    public bool Contains(string value, StringComparison comparison = StringComparison.Ordinal)
        => _value.Contains(value, comparison);

    public int IndexOf(string value, StringComparison comparison = StringComparison.Ordinal)
        => _value.IndexOf(value, comparison);

    public int LastIndexOf(string value, StringComparison comparison = StringComparison.Ordinal)
        => _value.LastIndexOf(value, comparison);

    public byte[] ToUtf8() => System.Text.Encoding.UTF8.GetBytes(_value);

    public string ToLatin1() => _value;

    public override string ToString() => _value;

    public bool Equals(KHString? other) => other is not null && _value == other._value;

    public bool Equals(string? other) => string.Equals(_value, other ?? string.Empty, StringComparison.Ordinal);

    public override bool Equals(object? obj)
        => obj switch
        {
            KHString khString => Equals(khString),
            string text => Equals(text),
            _ => false
        };

    public override int GetHashCode() => _value.GetHashCode(StringComparison.Ordinal);

    public static KHString FromLatin1(string? value) => new(value);

    public static KHString Number(int value) => new(value.ToString(System.Globalization.CultureInfo.InvariantCulture));

    public static implicit operator KHString(string value) => new(value);

    public static implicit operator string(KHString value) => value._value;

    public static KHString operator +(KHString left, KHString right) => new(left._value + right._value);
}
