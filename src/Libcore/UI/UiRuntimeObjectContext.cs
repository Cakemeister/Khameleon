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
using Khameleon.LibCore.Games;
using Khameleon.LibCore.Input;

namespace Khameleon.LibCore.UI;

public sealed class UiRuntimeObjectContext
{
    public UiObjectContext ObjectContext = new UiObjectContext();
    public UiAssetResolutionContext AssetResolutionContext = new UiAssetResolutionContext();
    public UiTextRuntimeContext TextContext = new UiTextRuntimeContext();
    public TimeSpan TimeSinceLastInput;
    public TimeSpan MediaDelay;
    public string CurrentEmulator = string.Empty;
    public string CurrentCategory = string.Empty;
    public GameList Games = new GameList();
    public GameList Emulators = new GameList();
    public GameList Categories = new GameList();
    public Skin TemplateSkin = new Skin();
    public bool AllowGenericGameItemNavigation;
    public bool AllowGenericCategoryItemNavigation;
    public bool AllowGenericEmulatorItemNavigation;
    public EventCode ActiveAnimationEventCode = EventCode.Unknown;
    public long ActiveAnimationStartedTicks;
    public long FrameTicks;
    public TimeSpan TriggeredAnimationStepDurationOverride;
    public float ViewportWidth = 800.0f;
    public float ViewportHeight = 600.0f;
}

