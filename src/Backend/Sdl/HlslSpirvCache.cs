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
using System.Security.Cryptography;
using System.Text;
using SDL3;

namespace Khameleon.Backend.Sdl;

// HLSL -> SPIR-V with a content-addressed on-disk cache (shaders/spirv/<sha256>.spv).
//
// Every shader Khameleon draws with is authored in HLSL and reaches the GPU as SPIR-V, which SDL_shadercross
// then translates for the device (Vulkan takes it directly, Metal gets MSL, D3D12 gets DXIL). The HLSL -> SPIR-V
// step needs Microsoft's DXC, and the SDL3-CS.Native.Shadercross package bundles DXC only for Windows -- its Linux
// and macOS builds have no HLSL compiler at all. So: wherever HLSL compiles (Windows), the resulting SPIR-V is
// written to the cache, and the cache is committed; everywhere else the SPIR-V is read back from it. The key is
// the source text (line endings normalized, since checkouts differ), the stage and the entry point, so an edited
// shader simply gets a new entry the next time it is compiled on Windows.
internal static class HlslSpirvCache
{
    private const string KeyVersion = "khameleon-hlsl-spirv-1";
    private const string EntryPoint = "main";
    private static string? _cacheDirectory;
    private static bool? _canCompileHlsl;

    public static string CacheDirectory
    {
        get => _cacheDirectory ??= Path.Combine(Directory.GetCurrentDirectory(), "shaders", "spirv");
        set => _cacheDirectory = value;
    }

    // Whether this platform's SDL_shadercross can turn HLSL into SPIR-V itself. Requires ShaderCross.Init().
    // KHAMELEON_SPIRV_CACHE_ONLY=1 makes Windows behave like Linux/macOS, to prove the committed cache is complete.
    public static bool CanCompileHlsl
        => _canCompileHlsl ??= Environment.GetEnvironmentVariable("KHAMELEON_SPIRV_CACHE_ONLY") != "1" &&
                               (ShaderCross.GetHLSLShaderFormats() & SDL.GPUShaderFormat.SPIRV) != 0;

    // Returns SDL-allocated SPIR-V (release with SDL.Free) or IntPtr.Zero; on failure see DescribeFailure().
    public static IntPtr GetSpirv(string source, ShaderCross.ShaderStage stage, out UIntPtr size)
    {
        size = UIntPtr.Zero;
        string cachePath = GetCachePath(source, stage);
        byte[]? cached = TryReadCache(cachePath);
        if (cached is not null && cached.Length > 0)
        {
            IntPtr copy = SDL.Malloc((UIntPtr)cached.Length);
            if (copy == IntPtr.Zero)
            {
                return IntPtr.Zero;
            }

            Marshal.Copy(cached, 0, copy, cached.Length);
            size = (UIntPtr)cached.Length;
            return copy;
        }

        if (!CanCompileHlsl)
        {
            return IntPtr.Zero;
        }

        ShaderCross.HLSLInfo hlslInfo = new ShaderCross.HLSLInfo
        {
            ManagedSource = source,
            ManagedEntrypoint = EntryPoint,
            ShaderStage = stage,
            Props = 0
        };

        IntPtr spirv = ShaderCross.CompileSPIRVFromHLSL(ref hlslInfo, out size);
        if (spirv != IntPtr.Zero && size != UIntPtr.Zero)
        {
            TryWriteCache(cachePath, spirv, size);
        }

        return spirv;
    }

    // Compiles and caches any of the given shaders that are not cached yet. Failures are expected and ignored:
    // callers offer every HLSL file for both stages, exactly as the effect loader may try them at runtime.
    public static int Precompile(IEnumerable<(string Source, ShaderCross.ShaderStage Stage)> shaders)
    {
        if (!CanCompileHlsl)
        {
            return 0;
        }

        int compiled = 0;
        foreach ((string source, ShaderCross.ShaderStage stage) in shaders)
        {
            if (string.IsNullOrWhiteSpace(source) || File.Exists(GetCachePath(source, stage)))
            {
                continue;
            }

            IntPtr spirv = GetSpirv(source, stage, out _);
            if (spirv != IntPtr.Zero)
            {
                SDL.Free(spirv);
                compiled++;
            }
        }

        return compiled;
    }

    public static string DescribeFailure()
    {
        return CanCompileHlsl
            ? SDL.GetError()
            : $"no precompiled SPIR-V for this shader in {CacheDirectory}, and SDL_shadercross on this platform has no HLSL compiler (DXC ships only for Windows). Run Khameleon once on Windows with this shader present to generate it.";
    }

    private static string GetCachePath(string source, ShaderCross.ShaderStage stage)
    {
        string normalizedSource = source.Replace("\r\n", "\n").Replace('\r', '\n');
        byte[] keyBytes = Encoding.UTF8.GetBytes($"{KeyVersion}\n{stage}\n{EntryPoint}\n{normalizedSource}");
        string key = Convert.ToHexString(SHA256.HashData(keyBytes)).ToLowerInvariant();
        return Path.Combine(CacheDirectory, key + ".spv");
    }

    private static byte[]? TryReadCache(string cachePath)
    {
        try
        {
            return File.Exists(cachePath) ? File.ReadAllBytes(cachePath) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static void TryWriteCache(string cachePath, IntPtr spirv, UIntPtr size)
    {
        try
        {
            byte[] bytes = new byte[checked((int)size)];
            Marshal.Copy(spirv, bytes, 0, bytes.Length);
            Directory.CreateDirectory(Path.GetDirectoryName(cachePath)!);
            string temporaryPath = cachePath + ".tmp";
            File.WriteAllBytes(temporaryPath, bytes);
            File.Move(temporaryPath, cachePath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A read-only install still renders; it just cannot share what it compiled.
        }
    }
}
