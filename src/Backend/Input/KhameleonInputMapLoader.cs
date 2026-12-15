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
using System.IO;
using Khameleon.Common.Diagnostics;
using Khameleon.LibCore.Input;
using Khameleon.LibCore.IO;

namespace Khameleon.Backend.Input;

internal static class KhameleonInputMapLoader
{
    public static InputEventMap LoadEventMap(string filePath, IKhameleonLogger logger)
    {
        if (!CaseInsensitivePath.TryResolveFile(filePath, out string resolvedFilePath))
        {
            logger.Warn($"No input event map found at {filePath}. Falling back to built-in keyboard defaults.");
            return BuildFallbackEventMap();
        }

        InputEventMap eventMap = InputEventMapLoader.Load(resolvedFilePath);
        if (eventMap.Events.Count == 0)
        {
            logger.Warn($"Unable to parse input event map at {filePath}. Falling back to built-in keyboard defaults.");
            return BuildFallbackEventMap();
        }

        if (eventMap.Events.Count == 0)
        {
            return BuildFallbackEventMap();
        }

        int boundKeys = eventMap.Events
            .SelectMany(static definition => definition.InputCodes)
            .Count(static block => block.IoType == InputIoType.Keyboard);
        logger.Info($"Loaded input event map from {filePath} with {boundKeys} bound keys");
        return eventMap;
    }

    private static InputEventMap BuildFallbackEventMap()
    {
        InputEventMap map = new InputEventMap();
        AddFallback(map, EventCode.NextItem, "KEY_DOWN");
        AddFallback(map, EventCode.PrevItem, "KEY_UP");
        AddFallback(map, EventCode.PageDown, "KEY_RIGHT");
        AddFallback(map, EventCode.PageUp, "KEY_LEFT");
        AddFallback(map, EventCode.Select, "KEY_ENTER");
        AddFallback(map, EventCode.ExitFrontend, "KEY_ESC");
        AddFallback(map, EventCode.PrevCategory, "KEY_F7");
        AddFallback(map, EventCode.NextCategory, "KEY_F8");
        return map;
    }

    private static void AddFallback(InputEventMap map, EventCode eventCode, string token)
    {
        InputEventDefinition definition = new InputEventDefinition
        {
            Action = eventCode
        };
        definition.InputCodes.Add(new InputBlock
        {
            IoType = InputIoType.Keyboard,
            Code = token
        });
        map.Events.Add(definition);
    }
}
