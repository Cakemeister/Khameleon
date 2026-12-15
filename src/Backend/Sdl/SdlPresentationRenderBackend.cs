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

using Khameleon.Common.Diagnostics;
using Khameleon.Common.Misc;
using Khameleon.Common.Runtime.Interfaces;
using Khameleon.LibCore.Configuration;

namespace Khameleon.Backend.Sdl;

public sealed class SdlPresentationRenderBackend : IRenderBackend
{
    private bool _initialized;
    private string? _lastFrameSignature;
    private INativeWindowHost? _windowHost;

    public SdlPresentationRenderBackend()
    {
    }

    public string BackendName => "SdlPresentationRenderer";

    public bool Initialize(INativeWindowHost windowHost, Params libcoreParams, IKhameleonLogger logger)
    {
        _windowHost = windowHost;
        logger.Info($"SDL presentation renderer initialized for host={windowHost.BackendName}.");
        logger.Info($"Requested renderer vsync mode={libcoreParams.VsyncMode}, interval={(int)libcoreParams.VsyncMode}.");
        _initialized = true;
        return true;
    }

    public void Render(FrontendSnapshot snapshot, IKhameleonLogger logger)
    {
        if (!_initialized)
        {
            return;
        }

        _windowHost?.Present(snapshot, logger);

        string signature = $"{snapshot.AppState}|{snapshot.SkinFile}|{snapshot.CurrentEmulator}|{snapshot.CurrentCategory}|{snapshot.SelectedRom}";
        if (string.Equals(signature, _lastFrameSignature, StringComparison.Ordinal))
        {
            return;
        }

        _lastFrameSignature = signature;
        logger.Info(
            $"Frame: state={snapshot.AppState}, skin={snapshot.SkinFile}, emulator={snapshot.CurrentEmulator ?? "<none>"}, category={snapshot.CurrentCategory ?? "<none>"}");
    }

    public void Shutdown(IKhameleonLogger logger)
    {
        if (_initialized)
        {
            logger.Info("SDL presentation renderer shutdown complete");
        }
    }
}
