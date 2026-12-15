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

using Khameleon.LibCore.Primitives;
using Khameleon.LibCore.UI;

namespace Khameleon.Backend;

internal interface IShaderEffectManager : IDisposable
{
    bool Initialize(IntPtr renderer);

    bool Apply(
        IntPtr renderer,
        IntPtr sourceTexture,
        string? shaderName,
        KHRect? shaderRegion,
        Skin? skin,
        long frameTicks,
        long lastInputTicks,
        int frameWidth,
        int frameHeight,
        bool uniformsAlreadyUpdated = false);

    bool Prepare(
        IntPtr renderer,
        string? shaderName,
        KHRect? shaderRegion,
        Skin? skin,
        long frameTicks,
        long lastInputTicks,
        int frameWidth,
        int frameHeight);

    void ClearActiveState(IntPtr renderer);

    void Dispose(IntPtr renderer);
}
