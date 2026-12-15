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

using Khameleon.LibCore.Input;
using Khameleon.LibCore.UI;
using Khameleon.LibCore.Configuration;

namespace Khameleon.Common.Misc;

public sealed record FrontendSnapshot(
    ApplicationState AppState,
    string SkinFile,
    string? CurrentEmulator,
    string? CurrentCategory,
    string? SelectedRom,
    string? SelectedGameDescription,
    string? SelectedCloneOf,
    IReadOnlyList<string> SelectedCloneNames,
    FrontendPane ActivePane,
    bool ShowGrid,
    bool ModelWireframeOnly,
    int ModelFirstSegmentDiagnostic,
    Skin? Skin,
    Skin? SecondarySkin,
    EventCode ActiveAnimationEventCode,
    long ActiveAnimationStartedTicks,
    long FrameTicks,
    long LastInputTicks);
