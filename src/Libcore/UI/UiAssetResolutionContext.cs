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

public sealed class UiAssetResolutionContext
{
    public string AppRoot = Directory.GetCurrentDirectory();
    public string CurrentEmulatorFileName = string.Empty;
    public string CurrentCategoryFileName = string.Empty;
    public string SkinFileName = string.Empty;
    public string SelectedRomName = string.Empty;
    public GameList Games = new GameList();
    public GameEntry? CurrentGame;
    // The other ROMs in the current game's parent/clone family, in list order: the clones of its parent, or
    // of the game itself when it is the parent. Lets a parent use a model named after one of its clones.
    public IReadOnlyList<string> CurrentGameCloneNames = Array.Empty<string>();
    public UiAnimationLibrary AnimationLibrary = new UiAnimationLibrary();
    public EventCode ActiveAnimationEventCode = EventCode.Unknown;
    public long ActiveAnimationStartedTicks;
    public long FrameTicks;
    public TimeSpan TriggeredAnimationStepDurationOverride;
    public string DefaultSnapsPath = string.Empty;
    public string DefaultMoviesPath = string.Empty;
    public string DefaultTitlesPath = string.Empty;
    public string DefaultMarqueesPath = string.Empty;
    public string DefaultCabinetsPath = string.Empty;
    public string DefaultFlyersPath = string.Empty;
    public string DefaultCpanelsPath = string.Empty;
    public string DefaultBezelsPath = string.Empty;
    public string DefaultBoxartsPath = string.Empty;
    public string DefaultCoversPath = string.Empty;
    public string DefaultControlsPath = string.Empty;
    public string DefaultModelsPath = string.Empty;
    public string MiscImagesPath = string.Empty;
    public string MiscMoviesPath = string.Empty;
    public string EmulatorLogoPath = string.Empty;
    public string EmulatorImageOther1Path = string.Empty;
    public string EmulatorImageOther2Path = string.Empty;
    public string EmulatorMovieOther1Path = string.Empty;
    public string EmulatorMovieOther2Path = string.Empty;
    public string EmulatorDemoMoviesPath = string.Empty;
    public string CategoryLogoPath = string.Empty;
    public string CategoryImageOther1Path = string.Empty;
    public string CategoryImageOther2Path = string.Empty;
    public string CategoryMovieOther1Path = string.Empty;
    public string CategoryMovieOther2Path = string.Empty;
    public string CategoryDemoMoviesPath = string.Empty;
    public bool UseSnapForMovie;
    public bool UseMovieForSnap;
    public IReadOnlyList<string> ImageExtensions = Array.Empty<string>();
    public IReadOnlyList<string> MovieExtensions = Array.Empty<string>();
    public IReadOnlyList<string> ModelExtensions = Array.Empty<string>();
    public string ModelExtensionOrder = string.Empty;
}

