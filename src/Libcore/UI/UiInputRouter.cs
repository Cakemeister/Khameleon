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

namespace Khameleon.LibCore.UI;

public static class UiInputRouter
{
    public static bool IsAction(string action, string command)
    {
        string normalizedAction = action?.Trim() ?? string.Empty;
        string normalizedCommand = command?.Trim().Trim(':') ?? string.Empty;
        return !string.IsNullOrWhiteSpace(normalizedCommand)
            && (string.Equals(normalizedAction, normalizedCommand, StringComparison.OrdinalIgnoreCase)
                || normalizedAction.EndsWith(":" + normalizedCommand, StringComparison.OrdinalIgnoreCase));
    }

    public static bool TryGetActionValue(string action, string command, out string value)
    {
        value = string.Empty;
        string normalizedAction = action?.Trim() ?? string.Empty;
        string normalizedCommand = command?.Trim().Trim(':') ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedAction) || string.IsNullOrWhiteSpace(normalizedCommand))
        {
            return false;
        }

        string directPrefix = normalizedCommand + ":";
        if (normalizedAction.StartsWith(directPrefix, StringComparison.OrdinalIgnoreCase))
        {
            value = normalizedAction[directPrefix.Length..].Trim();
            return true;
        }

        string scopedMarker = ":" + normalizedCommand + ":";
        int markerIndex = normalizedAction.IndexOf(scopedMarker, StringComparison.OrdinalIgnoreCase);
        if (markerIndex < 0)
        {
            return false;
        }

        value = normalizedAction[(markerIndex + scopedMarker.Length)..].Trim();
        return true;
    }

    public static bool TryParseClickCoordinates(string parameter, out float x, out float y)
    {
        x = 0;
        y = 0;
        string[] parts = parameter.Split(',', StringSplitOptions.TrimEntries);
        return parts.Length == 2
            && float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x)
            && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y);
    }

    public static UIButton? HitTestButton(Skin? skin, float x, float y)
    {
        SkinScreen? screen = skin?.CurrentScreen;
        if (screen is null)
        {
            return null;
        }

        for (int index = screen.Objects.Count - 1; index >= 0; index--)
        {
            if (HitTestButton(screen.Objects[index], x, y) is { } button)
            {
                return button;
            }
        }

        return null;
    }

    public static UIObject? FindObject(Skin? skin, Func<UIObject, bool> predicate)
    {
        SkinScreen? screen = skin?.CurrentScreen;
        return screen is null ? null : FindObject(screen.Objects, predicate);
    }

    public static UIObject? FindObject(IEnumerable<UIObject> objects, Func<UIObject, bool> predicate)
    {
        foreach (UIObject obj in objects)
        {
            if (predicate(obj))
            {
                return obj;
            }

            if (GetChildren(obj) is { } children
                && FindObject(children, predicate) is { } child)
            {
                return child;
            }
        }

        return null;
    }

    public static UIPanel? FindModalPanel(Skin? skin, bool visibleOnly = true)
        => FindObject(
            skin,
            obj => obj is UIPanel
                && obj.IsModal
                && (!visibleOnly || obj.Visible)) as UIPanel;

    public static UIObject? FindTextInput(Skin? skin, string inputRole)
        => FindObject(
            skin,
            obj => obj.AcceptsTextInput
                && string.Equals(obj.InputRole, inputRole, StringComparison.OrdinalIgnoreCase));

    public static bool HasFocusedTextInput(Skin? skin, string? inputRole = null)
        => FindObject(
            skin,
            obj => obj.Visible
                && obj.AcceptsTextInput
                && obj.HasTextInputFocus
                && (string.IsNullOrWhiteSpace(inputRole)
                    || string.Equals(obj.InputRole, inputRole, StringComparison.OrdinalIgnoreCase))) is not null;

    public static bool FocusTextInput(Skin? skin, string inputRole)
    {
        ClearTextInputFocus(skin);
        UIObject? target = FindTextInput(skin, inputRole);
        if (target is null || !target.Visible)
        {
            return false;
        }

        target.HasTextInputFocus = true;
        return true;
    }

    public static void ClearTextInputFocus(Skin? skin)
    {
        SkinScreen? screen = skin?.CurrentScreen;
        if (screen is null)
        {
            return;
        }

        foreach (UIObject obj in EnumerateObjects(screen.Objects))
        {
            obj.HasTextInputFocus = false;
        }
    }

    public static bool HandleUITextInput(Skin? skin, string text, out UIObject? target)
    {
        target = FindModalPanel(skin, visibleOnly: true);
        if (target is null || !target.AcceptsTextInput || !target.HasTextInputFocus)
        {
            target = FindObject(
                skin,
                obj => obj.Visible && obj.AcceptsTextInput && obj.HasTextInputFocus);
        }

        return target?.HandleUITextInput(text) == true;
    }

    public static IEnumerable<UIObject> EnumerateObjects(IEnumerable<UIObject> objects)
    {
        foreach (UIObject obj in objects)
        {
            yield return obj;
            if (GetChildren(obj) is not { } children)
            {
                continue;
            }

            foreach (UIObject child in EnumerateObjects(children))
            {
                yield return child;
            }
        }
    }

    private static UIButton? HitTestButton(UIObject obj, float x, float y)
    {
        if (!obj.Visible || !obj.Rect.Contains(x, y))
        {
            return null;
        }

        if (GetChildren(obj) is { } children)
        {
            for (int index = children.Count - 1; index >= 0; index--)
            {
                if (HitTestButton(children[index], x, y) is { } childButton)
                {
                    return childButton;
                }
            }
        }

        return obj as UIButton;
    }

    private static List<UIObject>? GetChildren(UIObject obj)
        => obj switch
        {
            UIPanel panel => panel.Children,
            UIWindow window => window.Children,
            _ => null
        };
}
