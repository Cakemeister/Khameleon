/* -------------------------------------------------------------------------
*    __  __     _                                   _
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

namespace Khameleon.LibCore.UI;

public sealed class UIShapeTypeList
{
    private readonly List<string> _shapeTypes = [];

    public IReadOnlyList<string> ShapeTypes => _shapeTypes;

    public int Count => _shapeTypes.Count;

    public bool HasItems => _shapeTypes.Count > 0;

    public void Add(string shapeType)
    {
        string normalized = shapeType.Trim();
        if (normalized.Length == 0)
        {
            return;
        }

        _shapeTypes.Add(normalized);
    }

    public void Clear()
    {
        _shapeTypes.Clear();
    }

    public void Set(IEnumerable<string> shapeTypes)
    {
        _shapeTypes.Clear();
        foreach (string shapeType in shapeTypes)
        {
            Add(shapeType);
        }
    }

    public void SetFromText(string value)
    {
        Set(Split(value));
    }

    public string Pick(Random random)
    {
        return _shapeTypes.Count == 0
            ? string.Empty
            : _shapeTypes[random.Next(_shapeTypes.Count)];
    }

    public UIShapeTypeList Clone()
    {
        UIShapeTypeList clone = new UIShapeTypeList();
        clone.Set(_shapeTypes);
        return clone;
    }

    public string ToMultilineText()
    {
        return string.Join(Environment.NewLine, _shapeTypes);
    }

    public static IEnumerable<string> Split(string value)
    {
        return value
            .Split([',', ';', '|', '\r', '\n', '\t', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}
