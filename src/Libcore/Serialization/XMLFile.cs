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
using System.Globalization;
using System.Xml.Linq;
using Khameleon.LibCore.IO;

namespace Khameleon.LibCore.Serialization;

public sealed class XMLFile
{
    private readonly Stack<XElement?> _elementStack = new();
    private XElement? _activeElement;
    private XElement? _currentElement;
    private IEnumerator<XAttribute>? _attributeEnumerator;

    public XDocument Document = new();

    public XElement? GetRoot()
    {
        return Document.Root;
    }

    public string GetCurrentValue()
    {
        return _currentElement?.Value.Trim() ?? string.Empty;
    }

    public bool Load(string fileName)
    {
        if (!CaseInsensitivePath.TryResolveFile(fileName, out fileName))
        {
            return false;
        }

        Document = XDocument.Load(fileName, LoadOptions.PreserveWhitespace);
        _activeElement = null;
        _currentElement = null;
        _attributeEnumerator = null;
        return Document.Root is not null;
    }

    public bool Save(string fileName)
    {
        if (Document.Root is null)
        {
            return false;
        }

        string? directory = Path.GetDirectoryName(Path.GetFullPath(fileName));
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        Document.Save(fileName);
        return true;
    }

    public bool AddElem(string name) => AddElem(name, string.Empty);

    public bool AddElem(string name, string value)
    {
        XElement element = string.IsNullOrEmpty(value)
            ? new XElement(name)
            : new XElement(name, value);

        if (Document.Root is null)
        {
            Document = new XDocument(element);
        }
        else if (_activeElement is not null)
        {
            _activeElement.Add(element);
        }
        else
        {
            Document.Root.Add(element);
        }

        _currentElement = element;
        _attributeEnumerator = null;
        return true;
    }

    public void IntoElem()
    {
        if (_currentElement is not null)
        {
            _activeElement = _currentElement;
        }
    }

    public void OutOfElem()
    {
        _activeElement = _activeElement?.Parent;
        _attributeEnumerator = null;
    }

    public void PushElem() => _elementStack.Push(_currentElement);

    public void PopElem()
    {
        _currentElement = _elementStack.Count > 0 ? _elementStack.Pop() : null;
        _attributeEnumerator = null;
    }

    public bool FindElem(string name)
    {
        _currentElement = SearchScope()
            .FirstOrDefault(element => string.Equals(element.Name.LocalName, name, StringComparison.OrdinalIgnoreCase));
        _attributeEnumerator = null;
        return _currentElement is not null;
    }

    public bool NextElem(string name)
    {
        if (_currentElement is null)
        {
            return false;
        }

        _currentElement = _currentElement
            .ElementsAfterSelf()
            .FirstOrDefault(element => string.Equals(element.Name.LocalName, name, StringComparison.OrdinalIgnoreCase));
        _attributeEnumerator = null;
        return _currentElement is not null;
    }

    public string GetAttribute(string name)
        => _activeElement?.Attribute(name)?.Value ?? string.Empty;

    public void AddAttribute(string name, string value)
    {
        if (_activeElement is not null)
        {
            _activeElement.SetAttributeValue(name, value);
        }
    }

    public bool FirstAttribute(out string attributeName, out string value)
    {
        attributeName = string.Empty;
        value = string.Empty;

        if (_activeElement is null)
        {
            return false;
        }

        _attributeEnumerator = _activeElement.Attributes().GetEnumerator();
        return NextAttribute(out attributeName, out value);
    }

    public bool NextAttribute(out string attributeName, out string value)
    {
        attributeName = string.Empty;
        value = string.Empty;

        if (_attributeEnumerator is null || !_attributeEnumerator.MoveNext())
        {
            return false;
        }

        attributeName = _attributeEnumerator.Current.Name.LocalName;
        value = _attributeEnumerator.Current.Value;
        return true;
    }

    public bool SaveXMLString(string variableName, string value) => AddElem(variableName, value);

    public bool SaveXMLVar(string variableName, int value)
        => AddElem(variableName, value.ToString(CultureInfo.InvariantCulture));

    public bool SaveXMLLongVar(string variableName, long value)
        => AddElem(variableName, value.ToString(CultureInfo.InvariantCulture));

    public bool SaveXMLBool(string variableName, bool value)
        => AddElem(variableName, value ? "True" : "False");

    public bool SaveXMLChar(string variableName, byte value)
        => AddElem(variableName, value.ToString(CultureInfo.InvariantCulture));

    public bool SaveXMLStringList(string listName, string itemName, IEnumerable<string> items)
    {
        AddElem(listName);
        IntoElem();
        foreach (string item in items)
        {
            SaveXMLString(itemName, item);
        }
        OutOfElem();
        return true;
    }

    public bool SaveXMLVector(string variableName, float x, float y, float z)
        => SaveXmlElementWithAttributes(variableName, ("x", x), ("y", y), ("z", z));

    public bool SaveXMLVector(string variableName, float x, float y, float z, float r)
        => SaveXmlElementWithAttributes(variableName, ("x", x), ("y", y), ("z", z), ("r", r));

    public bool SaveXMLColor(string variableName, float r, float g, float b)
        => SaveXmlElementWithAttributes(variableName, ("r", r), ("g", g), ("b", b));

    public bool SaveXMLColor(string variableName, float r, float g, float b, float a)
        => SaveXmlElementWithAttributes(variableName, ("r", r), ("g", g), ("b", b), ("a", a));

    public bool LoadXMLString(string variableName, out string value)
    {
        XElement? element = FindScopedElement(variableName);
        value = element?.Value.Trim() ?? string.Empty;
        return element is not null;
    }

    public bool LoadXMLVar(string variableName, out int value)
    {
        value = 0;
        return LoadXMLString(variableName, out string? raw)
               && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    public bool LoadXMLLongVar(string variableName, out long value)
    {
        value = 0;
        return LoadXMLString(variableName, out string? raw)
               && long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    public bool LoadXMLBool(string variableName, out bool value)
    {
        value = false;
        if (!LoadXMLString(variableName, out string? raw))
        {
            return false;
        }

        if (bool.TryParse(raw, out value))
        {
            return true;
        }

        if (raw == "1")
        {
            value = true;
            return true;
        }

        if (raw == "0")
        {
            value = false;
            return true;
        }

        return false;
    }

    public bool LoadXMLChar(string variableName, out byte value)
    {
        value = 0;
        return LoadXMLString(variableName, out string? raw)
               && byte.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    public bool LoadXMLStringList(string listName, string itemName, List<string> items)
    {
        items.Clear();
        XElement? listElement = FindScopedElement(listName);
        if (listElement is null)
        {
            return false;
        }

        items.AddRange(
            listElement.Elements(itemName)
                .Select(static element => element.Value.Trim())
                .Where(static value => !string.IsNullOrWhiteSpace(value)));
        return true;
    }

    public bool LoadXMLVector(string variableName, out float x, out float y, out float z)
    {
        bool ok = LoadXMLVector(variableName, out x, out y, out z, out _);
        return ok;
    }

    public bool LoadXMLVector(string variableName, out float x, out float y, out float z, out float r)
    {
        x = y = z = r = 0;
        XElement? element = FindScopedElement(variableName);
        if (element is null)
        {
            return false;
        }

        return TryReadFloatAttribute(element, "x", out x)
               && TryReadFloatAttribute(element, "y", out y)
               && TryReadFloatAttribute(element, "z", out z)
               && TryReadOptionalFloatAttribute(element, "r", out r);
    }

    public bool LoadXMLColor(string variableName, out float r, out float g, out float b)
    {
        bool ok = LoadXMLColor(variableName, out r, out g, out b, out _);
        return ok;
    }

    public bool LoadXMLColor(string variableName, out float r, out float g, out float b, out float a)
    {
        r = g = b = a = 0;
        XElement? element = FindScopedElement(variableName);
        if (element is null)
        {
            return false;
        }

        if (!element.HasAttributes)
        {
            string scalar = element.Value;
            if (long.TryParse(scalar, NumberStyles.Integer, CultureInfo.InvariantCulture, out long packed))
            {
                r = packed & 0xFF;
                g = (packed >> 8) & 0xFF;
                b = (packed >> 16) & 0xFF;
                return true;
            }

            return false;
        }

        return TryReadFloatAttribute(element, "r", "red", out r)
               && TryReadFloatAttribute(element, "g", "green", out g)
               && TryReadFloatAttribute(element, "b", "blue", out b)
               && TryReadOptionalFloatAttribute(element, "a", "alpha", out a);
    }

    private IEnumerable<XElement> SearchScope()
    {
        if (_activeElement is not null)
        {
            return _activeElement.Elements();
        }

        if (Document.Root is null)
        {
            return Enumerable.Empty<XElement>();
        }

        return [Document.Root, .. Document.Root.Elements()];
    }

    private XElement? FindScopedElement(string name)
    {
        IEnumerable<XElement> search = _activeElement is not null
            ? _activeElement.Elements()
            : Document.Root?.Elements() ?? Enumerable.Empty<XElement>();

        return search.FirstOrDefault(element => string.Equals(element.Name.LocalName, name, StringComparison.OrdinalIgnoreCase));
    }

    private bool SaveXmlElementWithAttributes(string variableName, params (string Name, float Value)[] attributes)
    {
        if (!AddElem(variableName))
        {
            return false;
        }

        IntoElem();
        foreach ((string name, float value) in attributes)
        {
            AddAttribute(name, value.ToString(CultureInfo.InvariantCulture));
        }
        OutOfElem();
        return true;
    }

    private static bool TryReadFloatAttribute(XElement element, string attributeName, out float value)
        => TryReadFloatAttribute(element, attributeName, null, out value);

    private static bool TryReadFloatAttribute(XElement element, string attributeName, string? alternateAttributeName, out float value)
    {
        value = 0;
        string? raw = element.Attribute(attributeName)?.Value
                  ?? (alternateAttributeName is null ? null : element.Attribute(alternateAttributeName)?.Value);
        return raw is not null
               && float.TryParse(raw, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out value);
    }

    private static bool TryReadOptionalFloatAttribute(XElement element, string attributeName, out float value)
        => TryReadOptionalFloatAttribute(element, attributeName, null, out value);

    private static bool TryReadOptionalFloatAttribute(XElement element, string attributeName, string? alternateAttributeName, out float value)
    {
        value = 0;
        string? raw = element.Attribute(attributeName)?.Value
                  ?? (alternateAttributeName is null ? null : element.Attribute(alternateAttributeName)?.Value);
        return raw is null
               || float.TryParse(raw, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out value);
    }
}

