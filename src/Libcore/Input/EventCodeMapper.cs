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
namespace Khameleon.LibCore.Input;

public static class EventCodeMapper
{
    private static readonly Dictionary<string, EventCode> NameToCode = new(StringComparer.OrdinalIgnoreCase)
    {
        ["NEXT_ITEM"] = EventCode.NextItem,
        ["PREV_ITEM"] = EventCode.PrevItem,
        ["NEXT_GAME"] = EventCode.NextGame,
        ["PREV_GAME"] = EventCode.PrevGame,
        ["NEXT_CATEGORY"] = EventCode.NextCategory,
        ["PREV_CATEGORY"] = EventCode.PrevCategory,
        ["NEXT_SONG"] = EventCode.NextSong,
        ["PREV_SONG"] = EventCode.PrevSong,
        ["NEXT_SCREEN"] = EventCode.NextScreen,
        ["PREV_SCREEN"] = EventCode.PrevScreen,
        ["NEXT_EMULATOR"] = EventCode.NextEmulator,
        ["PREV_EMULATOR"] = EventCode.PrevEmulator,
        ["SELECT"] = EventCode.Select,
        ["EXIT_FRONTEND"] = EventCode.ExitFrontend,
        ["PAGEUP"] = EventCode.PageUp,
        ["PAGEDOWN"] = EventCode.PageDown,
        ["ADD_TO_FAVORITES"] = EventCode.AddToFavorites,
        ["EXIT_AND_SHUTDOWN"] = EventCode.ExitAndShutdown,
        ["TOGGLE_GRID"] = EventCode.ToggleGrid,
        ["TOGGLE_TEXT_BOX"] = EventCode.ToggleTextBox,
        ["TOGGLE_DRAW_FPS"] = EventCode.ToggleDrawFps,
        ["START_FRONTEND"] = EventCode.StartFrontend,
        ["TEST_EVENT_1"] = EventCode.TestEvent1,
        ["TEST_EVENT_2"] = EventCode.TestEvent2,
        ["START_THEME"] = EventCode.StartTheme,
        ["REST"] = EventCode.Rest,
        ["END_THEME"] = EventCode.EndTheme,
        ["IDLE"] = EventCode.Idle,
        ["EVENT_LOADSKIN"] = EventCode.LoadSkin,
        ["LOADSKIN"] = EventCode.LoadSkin,
        ["UI_CLICK"] = EventCode.UiClick,
        ["UI_TEXT_INPUT"] = EventCode.UiTextInput
    };

    private static readonly Dictionary<EventCode, string> CodeToName = NameToCode
        .GroupBy(static pair => pair.Value)
        .ToDictionary(static group => group.Key, static group => group.First().Key);

    public static EventCode FromName(string name)
        => NameToCode.TryGetValue(name, out EventCode code) ? code : EventCode.Unknown;

    public static string ToName(EventCode code)
        => CodeToName.TryGetValue(code, out string? name) ? name : "UNKNOWN";
}
