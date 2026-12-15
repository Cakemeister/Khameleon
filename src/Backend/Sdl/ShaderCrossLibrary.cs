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

using System.Runtime.InteropServices;
using SDL3;

namespace Khameleon.Backend.Sdl;

// Calls SDL_shadercross's Init after making sure the SPIRV-Cross library it depends on can be found.
//
// The SDL3-CS.Native.Shadercross package (3.0.0) ships libspirv-cross-c-shared.so / .dylib, but
// libSDL3_shadercross asks the system loader for libspirv-cross-c-shared.so.0 (Linux) or
// @rpath/libspirv-cross-c-shared.0.dylib (macOS), and its only search path is a folder on the package's
// build machine. So on Linux and macOS the dependency is never found and the renderer cannot start. Loading
// the library from its own file first fixes that: both loaders reuse an already-loaded library whose internal
// name (SONAME / install name) matches, which is also how shadercross finds the SDL3 library this process has
// already loaded. Windows needs nothing: a DLL's dependencies are found in its own folder.
internal static class ShaderCrossLibrary
{
    private static readonly object SyncRoot = new();
    private static bool _dependenciesLoaded;

    public static bool Init()
    {
        EnsureDependenciesLoaded();
        return ShaderCross.Init();
    }

    private static void EnsureDependenciesLoaded()
    {
        lock (SyncRoot)
        {
            if (_dependenciesLoaded || OperatingSystem.IsWindows())
            {
                return;
            }

            _dependenciesLoaded = true;
            foreach (string candidate in EnumerateSpirvCrossCandidates())
            {
                // The handle is kept for the life of the process, like any library shadercross depends on.
                if (File.Exists(candidate) && NativeLibrary.TryLoad(candidate, out _))
                {
                    return;
                }
            }
        }
    }

    private static IEnumerable<string> EnumerateSpirvCrossCandidates()
    {
        string[] fileNames = OperatingSystem.IsMacOS()
            ? ["libspirv-cross-c-shared.dylib", "libspirv-cross-c-shared.0.dylib"]
            : ["libspirv-cross-c-shared.so", "libspirv-cross-c-shared.so.0"];
        string runtimeIdentifier = (OperatingSystem.IsMacOS() ? "osx" : "linux") + "-" +
            RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();
        string baseDirectory = AppContext.BaseDirectory;

        // A framework-dependent build keeps native libraries under runtimes/<rid>/native; a RID-specific
        // publish puts them beside the program.
        foreach (string fileName in fileNames)
        {
            yield return Path.Combine(baseDirectory, "runtimes", runtimeIdentifier, "native", fileName);
            yield return Path.Combine(baseDirectory, fileName);
        }
    }
}
