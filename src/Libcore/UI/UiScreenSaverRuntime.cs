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

namespace Khameleon.LibCore.UI;

/// <summary>
/// Owns the inactivity-driven transition between a skin's normal screen and
/// its optional screen named "ScreenSaver". This is UI state and deliberately
/// has no dependency on a windowing or input library.
/// </summary>
public sealed class UiScreenSaverRuntime
{
    public const string ScreenName = "ScreenSaver";

    private int _returnScreenIndex = -1;

    public bool IsActive
    {
        get; private set;
    }

    public bool Update(Skin? skin, bool enabled, int delaySeconds, long nowTicks, long lastInputTicks)
    {
        if (skin is null || !enabled || delaySeconds <= 0)
        {
            return IsActive && Deactivate(skin);
        }

        int screenSaverIndex = FindScreenSaverIndex(skin);
        if (screenSaverIndex < 0)
        {
            return IsActive && Deactivate(skin);
        }

        if (IsActive)
        {
            skin.CurrentScreenIndex = screenSaverIndex;
            return false;
        }

        if (!HasTimedOut(delaySeconds, nowTicks, lastInputTicks))
        {
            return false;
        }

        _returnScreenIndex = ResolveReturnScreenIndex(skin, screenSaverIndex);
        skin.CurrentScreenIndex = screenSaverIndex;
        IsActive = true;
        return true;
    }

    public bool Deactivate(Skin? skin)
    {
        if (!IsActive)
        {
            return false;
        }

        if (skin is not null && skin.Screens.Count > 0)
        {
            int screenSaverIndex = FindScreenSaverIndex(skin);
            int returnIndex = _returnScreenIndex;
            if (returnIndex < 0 || returnIndex >= skin.Screens.Count || returnIndex == screenSaverIndex)
            {
                returnIndex = ResolveReturnScreenIndex(skin, screenSaverIndex);
            }

            skin.CurrentScreenIndex = returnIndex;
        }

        _returnScreenIndex = -1;
        IsActive = false;
        return true;
    }

    // The screen saver timeout: true once there has been no input for delaySeconds (ScreenSaverDelay). Zero or less
    // turns the screen saver off. The skin's ScreenSaver screen and the OS screen saver both use it.
    public static bool HasTimedOut(int delaySeconds, long nowTicks, long lastInputTicks)
    {
        if (delaySeconds <= 0)
        {
            return false;
        }

        long delayMilliseconds = Math.Min(int.MaxValue, (long)delaySeconds * 1000L);
        return Math.Max(0L, nowTicks - lastInputTicks) >= delayMilliseconds;
    }

    public static bool IsScreenSaverScreen(SkinScreen? screen)
        => screen is not null &&
           screen.Name.Trim().Equals(ScreenName, StringComparison.OrdinalIgnoreCase);

    private static int FindScreenSaverIndex(Skin skin)
    {
        for (int index = 0; index < skin.Screens.Count; index++)
        {
            if (IsScreenSaverScreen(skin.Screens[index]))
            {
                return index;
            }
        }

        return -1;
    }

    private static int ResolveReturnScreenIndex(Skin skin, int screenSaverIndex)
    {
        if (skin.CurrentScreenIndex >= 0 &&
            skin.CurrentScreenIndex < skin.Screens.Count &&
            skin.CurrentScreenIndex != screenSaverIndex)
        {
            return skin.CurrentScreenIndex;
        }

        for (int index = 0; index < skin.Screens.Count; index++)
        {
            if (index != screenSaverIndex)
            {
                return index;
            }
        }

        return 0;
    }
}
