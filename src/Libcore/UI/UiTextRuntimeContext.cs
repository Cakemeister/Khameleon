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
using Khameleon.LibCore.Games;
using Khameleon.LibCore.Input;

namespace Khameleon.LibCore.UI;

public sealed class UiTextRuntimeContext
{
    public UiAssetResolutionContext? AssetResolutionContext;
    public string CurrentEmulator = string.Empty;
    public string CurrentCategory = string.Empty;
    public GameList Games = new GameList();
    public GameList Emulators = new GameList();
    public GameList Categories = new GameList();
    public GameEntry? CurrentGame;
    public UiAnimationLibrary AnimationLibrary = new UiAnimationLibrary();
    public EventCode ActiveAnimationEventCode = EventCode.Unknown;
    public long ActiveAnimationStartedTicks;
    public long FrameTicks;
    public TimeSpan TriggeredAnimationStepDurationOverride;
    public TimeSpan TimeSinceLastInput;
    public TimeSpan MediaDelay;
    public DateTime Now = DateTime.Now;
    public int TotalGameCount;
    public string SearchText = string.Empty;
    public string ActiveFilter = string.Empty;
    public string ActiveImageTab = string.Empty;
}

