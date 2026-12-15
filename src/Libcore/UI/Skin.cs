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
using Khameleon.LibCore.Animation;

namespace Khameleon.LibCore.UI;

public sealed class Skin
{
    public string SkinFileName = string.Empty;
    public string SoundMapFile = string.Empty;
    public int Version;
    public UiAnimationLibrary AnimationLibrary = new();
    public List<SkinShaderFile> ShaderFiles = [];
    public List<string> Emulators = [];
    public List<string> GameCategories = [];
    public List<SkinScreen> Screens = [];
    public int CurrentScreenIndex;
    public bool CurrentScreenIndexExplicitlySet;

    // AnimationClock time at which this skin was loaded and started; 0 when unknown. Shaders measure
    // their elapsed time from here so time-scripted effects restart with the skin.
    public long StartedTicks;

    public SkinScreen? CurrentScreen
        => CurrentScreenIndex >= 0 && CurrentScreenIndex < Screens.Count
            ? Screens[CurrentScreenIndex]
            : Screens.FirstOrDefault();
}

