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

using SDL3;

namespace Khameleon.Backend.Sdl;

/// <summary>
/// Owns the direct SDL_GPU window/device/swapchain relationship. This is the
/// frame foundation for the 3D renderer; it deliberately does not create an
/// SDL_Renderer, and draws straight into the swapchain except while frames are
/// being captured (see TryAcquireFrame).
/// </summary>
internal sealed class Sdl3GpuDeviceContext : IDisposable
{
    private readonly IntPtr _window;
    private readonly Action<string> _logInfo;
    private IntPtr _device;
    private IntPtr _depthTexture;
    private uint _depthWidth;
    private uint _depthHeight;
    private IntPtr _captureTexture;
    private uint _captureWidth;
    private uint _captureHeight;
    private SDL.GPUTextureFormat _captureFormat;
    private bool _loggedCaptureTargetFailure;
    private bool _windowClaimed;

    private Sdl3GpuDeviceContext(IntPtr window, IntPtr device, Action<string> logInfo)
    {
        _window = window;
        _device = device;
        _logInfo = logInfo;
    }

    public IntPtr Device => _device;

    public SDL.GPUTextureFormat ColorFormat => SDL.GetGPUSwapchainTextureFormat(_device, _window);

    public SDL.GPUTextureFormat DepthFormat { get; private set; } = SDL.GPUTextureFormat.D16Unorm;

    // D16Unorm gives one quantization step of roughly 0.15 raw units at this renderer's fixed ~900-unit
    // camera distance (see the depth-bias comments in SdlGpuSceneRenderer.Models.cs) -- coarse enough that
    // two genuinely-close-but-different real surfaces (Star Trek's bezel/inbez, GTG's coinsides, Zoo
    // Keeper's bezel -- all real, if small, gaps) round to the same raw depth
    // and the GPU's exact-equality tie-break (effectively draw order) decides, producing flicker during
    // rotation as the true depth ordering crosses that tie boundary. This is a buffer PRECISION problem,
    // not a case that needs an artist-intent guess about which surface "should" win -- so the general,
    // non-model-specific fix is a finer depth buffer, not a per-pair bias. Negotiated (not hardcoded) via
    // SDL_GPUTextureSupportsFormat since not every backend/GPU is guaranteed to support every depth format;
    // D16Unorm remains the final fallback (the previously-shipped, known-working baseline) if nothing finer
    // is available.
    private static SDL.GPUTextureFormat NegotiateDepthFormat(IntPtr device, Action<string> logInfo)
    {
        SDL.GPUTextureFormat[] preference =
        [
            SDL.GPUTextureFormat.D32Float,
            SDL.GPUTextureFormat.D24UnormS8Uint,
            SDL.GPUTextureFormat.D16Unorm,
        ];
        foreach (SDL.GPUTextureFormat candidate in preference)
        {
            if (SDL.GPUTextureSupportsFormat(device, candidate, SDL.GPUTextureType.TextureType2D, SDL.GPUTextureUsageFlags.DepthStencilTarget))
            {
                logInfo($"Negotiated GPU depth-stencil format: {candidate}.");
                return candidate;
            }
        }
        logInfo("No preferred GPU depth format reported as supported; falling back to D16Unorm.");
        return SDL.GPUTextureFormat.D16Unorm;
    }

    public static bool TryCreate(
        IntPtr window,
        Action<string> logInfo,
        Action<string> logWarning,
        out Sdl3GpuDeviceContext? context)
    {
        context = null;
        SDL.GPUShaderFormat formats =
            SDL.GPUShaderFormat.SPIRV |
            SDL.GPUShaderFormat.DXIL |
            SDL.GPUShaderFormat.MSL |
            SDL.GPUShaderFormat.MetalLib;
        IntPtr device = SDL.CreateGPUDevice(formats, debugMode: false, name: null);
        if (device == IntPtr.Zero)
        {
            logWarning($"SDL_CreateGPUDevice failed: {SDL.GetError()}");
            return false;
        }

        Sdl3GpuDeviceContext candidate = new(window, device, logInfo)
        {
            DepthFormat = NegotiateDepthFormat(device, logInfo),
        };
        if (!SDL.ClaimWindowForGPUDevice(device, window))
        {
            logWarning($"SDL_ClaimWindowForGPUDevice failed: {SDL.GetError()}");
            SDL.DestroyGPUDevice(device);
            return false;
        }

        candidate._windowClaimed = true;
        context = candidate;
        // The GPU backend (direct3d12, vulkan or metal) names which platform path is in use; CI smoke tests read it.
        logInfo($"Direct SDL_GPU device claimed the window; driver={SDL.GetGPUDeviceDriver(device)}, swapchain format={candidate.ColorFormat}, depth format={candidate.DepthFormat}.");
        return true;
    }

    // forCapture: the frame's pixels will be read back (MNG capture). A swapchain texture may not be read
    // from -- SDL's Vulkan backend creates swapchain images without transfer-source usage, and reading one
    // crashed Mesa's lavapipe driver -- so a captured frame is drawn into an offscreen texture of the
    // swapchain's size and format instead, read from there, and blitted to the swapchain (EndFrame).
    public bool TryAcquireFrame(out Frame frame, bool forCapture = false)
    {
        frame = default;
        if (_device == IntPtr.Zero)
        {
            return false;
        }

        IntPtr commandBuffer = SDL.AcquireGPUCommandBuffer(_device);
        if (commandBuffer == IntPtr.Zero)
        {
            return false;
        }

        if (!SDL.WaitAndAcquireGPUSwapchainTexture(
                commandBuffer,
                _window,
                out IntPtr swapchainTexture,
                out uint width,
                out uint height) ||
            swapchainTexture == IntPtr.Zero)
        {
            SDL.CancelGPUCommandBuffer(commandBuffer);
            return false;
        }

        if (!EnsureDepthTexture(width, height))
        {
            SDL.CancelGPUCommandBuffer(commandBuffer);
            return false;
        }

        IntPtr renderTarget = swapchainTexture;
        if (forCapture)
        {
            if (EnsureCaptureTexture(width, height))
            {
                renderTarget = _captureTexture;
            }
            else if (!_loggedCaptureTargetFailure)
            {
                _loggedCaptureTargetFailure = true;
                _logInfo($"Frame capture disabled: could not create the offscreen capture texture ({SDL.GetError()}).");
            }
        }

        frame = new Frame(commandBuffer, swapchainTexture, renderTarget, width, height);
        return true;
    }

    public IntPtr BeginRenderPass(Frame frame, SDL.FColor clearColor)
    {
        SDL.GPUColorTargetInfo[] colorTargets =
        [
            new()
            {
                Texture = frame.RenderTarget,
                ClearColor = clearColor,
                LoadOp = SDL.GPULoadOp.Clear,
                StoreOp = SDL.GPUStoreOp.Store
            }
        ];
        SDL.GPUDepthStencilTargetInfo depthTarget = new()
        {
            Texture = _depthTexture,
            ClearDepth = 1.0f,
            LoadOp = SDL.GPULoadOp.Clear,
            StoreOp = SDL.GPUStoreOp.DontCare,
            StencilLoadOp = SDL.GPULoadOp.DontCare,
            StencilStoreOp = SDL.GPUStoreOp.DontCare
        };
        return SDL.BeginGPURenderPass(frame.CommandBuffer, in colorTargets, 1, in depthTarget);
    }

    public bool EndFrame(Frame frame, IntPtr renderPass, Action<uint, uint, SDL.GPUTextureFormat, IntPtr, int>? capture = null)
    {
        if (renderPass == IntPtr.Zero || frame.CommandBuffer == IntPtr.Zero)
        {
            return false;
        }

        SDL.EndGPURenderPass(renderPass);
        bool drawnOffscreen = frame.RenderTarget != frame.SwapchainTexture;
        if (capture is null || !drawnOffscreen)
        {
            // Without an offscreen copy there is nothing that may be read back; just show the frame.
            if (drawnOffscreen)
            {
                BlitToSwapchain(frame);
            }

            return SDL.SubmitGPUCommandBuffer(frame.CommandBuffer);
        }

        uint rowBytes = checked(frame.Width * 4);
        uint bufferSize = checked(rowBytes * frame.Height);
        SDL.GPUTransferBufferCreateInfo createInfo = new()
        {
            Usage = SDL.GPUTransferBufferUsage.Download,
            Size = bufferSize
        };
        IntPtr transferBuffer = SDL.CreateGPUTransferBuffer(_device, in createInfo);
        if (transferBuffer == IntPtr.Zero)
        {
            SDL.CancelGPUCommandBuffer(frame.CommandBuffer);
            return false;
        }

        try
        {
            IntPtr copyPass = SDL.BeginGPUCopyPass(frame.CommandBuffer);
            if (copyPass == IntPtr.Zero)
            {
                SDL.CancelGPUCommandBuffer(frame.CommandBuffer);
                return false;
            }

            SDL.GPUTextureRegion source = new()
            {
                Texture = frame.RenderTarget,
                MipLevel = 0,
                Layer = 0,
                X = 0,
                Y = 0,
                Z = 0,
                W = frame.Width,
                H = frame.Height,
                D = 1
            };
            SDL.GPUTextureTransferInfo destination = new()
            {
                TransferBuffer = transferBuffer,
                Offset = 0,
                PixelsPerRow = frame.Width,
                RowsPerLayer = frame.Height
            };
            SDL.DownloadFromGPUTexture(copyPass, in source, in destination);
            SDL.EndGPUCopyPass(copyPass);
            BlitToSwapchain(frame);

            if (!SDL.SubmitGPUCommandBuffer(frame.CommandBuffer))
            {
                return false;
            }

            // MNG capture is a diagnostic option. Synchronous readback keeps
            // ownership simple and is only paid while that option is active.
            if (!SDL.WaitForGPUIdle(_device))
            {
                return false;
            }

            IntPtr pixels = SDL.MapGPUTransferBuffer(_device, transferBuffer, cycle: false);
            if (pixels == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                capture(frame.Width, frame.Height, ColorFormat, pixels, checked((int)rowBytes));
            }
            finally
            {
                SDL.UnmapGPUTransferBuffer(_device, transferBuffer);
            }

            return true;
        }
        finally
        {
            SDL.ReleaseGPUTransferBuffer(_device, transferBuffer);
        }
    }

    public void Dispose()
    {
        if (_device == IntPtr.Zero)
        {
            return;
        }

        SDL.WaitForGPUIdle(_device);
        DestroyDepthTexture();
        DestroyCaptureTexture();
        if (_windowClaimed)
        {
            SDL.ReleaseWindowFromGPUDevice(_device, _window);
            _windowClaimed = false;
        }

        SDL.DestroyGPUDevice(_device);
        _device = IntPtr.Zero;
        _logInfo("Direct SDL_GPU device released.");
    }

    private bool EnsureDepthTexture(uint width, uint height)
    {
        if (_depthTexture != IntPtr.Zero && _depthWidth == width && _depthHeight == height)
        {
            return true;
        }

        DestroyDepthTexture();
        SDL.GPUTextureCreateInfo createInfo = new()
        {
            Type = SDL.GPUTextureType.TextureType2D,
            Format = DepthFormat,
            Usage = SDL.GPUTextureUsageFlags.DepthStencilTarget,
            Width = width,
            Height = height,
            LayerCountOrDepth = 1,
            NumLevels = 1,
            SampleCount = SDL.GPUSampleCount.SampleCount1
        };
        _depthTexture = SDL.CreateGPUTexture(_device, in createInfo);
        if (_depthTexture == IntPtr.Zero)
        {
            return false;
        }

        _depthWidth = width;
        _depthHeight = height;
        return true;
    }

    // Copies an offscreen-drawn frame to the swapchain texture so it is shown. Blitting into a swapchain
    // texture is supported on every backend; it must happen outside any pass.
    private static void BlitToSwapchain(Frame frame)
    {
        SDL.GPUBlitInfo blit = new()
        {
            Source = new SDL.GPUBlitRegion
            {
                Texture = frame.RenderTarget,
                W = frame.Width,
                H = frame.Height
            },
            Destination = new SDL.GPUBlitRegion
            {
                Texture = frame.SwapchainTexture,
                W = frame.Width,
                H = frame.Height
            },
            LoadOp = SDL.GPULoadOp.DontCare,
            Filter = SDL.GPUFilter.Nearest
        };
        SDL.BlitGPUTexture(frame.CommandBuffer, in blit);
    }

    // The offscreen texture captured frames are drawn into: the swapchain's format, so every pipeline built
    // for the swapchain can draw into it, and sampler usage, which a blit source needs.
    private bool EnsureCaptureTexture(uint width, uint height)
    {
        SDL.GPUTextureFormat format = ColorFormat;
        if (_captureTexture != IntPtr.Zero && _captureWidth == width && _captureHeight == height && _captureFormat == format)
        {
            return true;
        }

        DestroyCaptureTexture();
        SDL.GPUTextureCreateInfo createInfo = new()
        {
            Type = SDL.GPUTextureType.TextureType2D,
            Format = format,
            Usage = SDL.GPUTextureUsageFlags.ColorTarget | SDL.GPUTextureUsageFlags.Sampler,
            Width = width,
            Height = height,
            LayerCountOrDepth = 1,
            NumLevels = 1,
            SampleCount = SDL.GPUSampleCount.SampleCount1
        };
        _captureTexture = SDL.CreateGPUTexture(_device, in createInfo);
        if (_captureTexture == IntPtr.Zero)
        {
            return false;
        }

        _captureWidth = width;
        _captureHeight = height;
        _captureFormat = format;
        return true;
    }

    private void DestroyCaptureTexture()
    {
        if (_captureTexture != IntPtr.Zero)
        {
            SDL.ReleaseGPUTexture(_device, _captureTexture);
            _captureTexture = IntPtr.Zero;
        }

        _captureWidth = 0;
        _captureHeight = 0;
    }

    private void DestroyDepthTexture()
    {
        if (_depthTexture != IntPtr.Zero)
        {
            SDL.ReleaseGPUTexture(_device, _depthTexture);
            _depthTexture = IntPtr.Zero;
        }

        _depthWidth = 0;
        _depthHeight = 0;
    }

    // RenderTarget is what the frame is drawn into: the swapchain texture, or the offscreen capture texture.
    internal readonly record struct Frame(IntPtr CommandBuffer, IntPtr SwapchainTexture, IntPtr RenderTarget, uint Width, uint Height);
}
