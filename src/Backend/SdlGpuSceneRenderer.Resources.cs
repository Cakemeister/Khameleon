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

using System.Numerics;
using System.Runtime.InteropServices;
using Color = Khameleon.LibCore.Primitives.KHColor;
using PointF = Khameleon.LibCore.Primitives.KHPoint;
using RectangleF = Khameleon.LibCore.Primitives.KHRect;
using Khameleon.Backend.Sdl;
using Khameleon.Common.Misc;
using Khameleon.Ffmpeg;
using Khameleon.LibCore.Input;
using Khameleon.LibCore.Scene;
using Khameleon.LibCore.UI;
using Khameleon.LibCore.Images;
using SDL3;
using SDL = Khameleon.Backend.Sdl.Sdl3GpuDraw;
using Khameleon.LibCore.IO;

namespace Khameleon.Backend;

internal sealed partial class SdlGpuSceneRenderer
{
    private bool TryGetImageTexture(IntPtr renderer, string? imagePath, out TextureEntry? entry)
        => TryGetImageTexture(renderer, imagePath, UiBlendMode.SourceAlpha, pixelAlphaPosition: 0, keyAlphaColor: null, out entry);

    private bool TryGetImageTexture(
        IntPtr renderer,
        string? imagePath,
        UiBlendMode blendMode,
        int pixelAlphaPosition,
        out TextureEntry? entry)
        => TryGetImageTexture(renderer, imagePath, blendMode, pixelAlphaPosition, keyAlphaColor: null, out entry);

    private bool TryGetImageTexture(
        IntPtr renderer,
        string? imagePath,
        UiBlendMode blendMode,
        int pixelAlphaPosition,
        Color? keyAlphaColor,
        out TextureEntry? entry)
    {
        entry = null;
        if (string.IsNullOrWhiteSpace(imagePath))
        {
            return false;
        }

        Color? explicitColorKey = ResolveExplicitColorKey(blendMode, keyAlphaColor);
        bool usePixelAlphaColorKey = ShouldApplySampledPixelAlphaColorKey(blendMode, explicitColorKey);
        int normalizedPixelAlphaPosition = Math.Max(0, pixelAlphaPosition);
        string cacheKey = BuildImageCacheKey(
            imagePath,
            usePixelAlphaColorKey ? normalizedPixelAlphaPosition : null,
            explicitColorKey);

        if (_failedImagePaths.Contains(cacheKey))
        {
            return false;
        }

        if (_imageTextureCache.TryGetValue(cacheKey, out TextureEntry? cached))
        {
            cached.LastUsedTicks = Environment.TickCount64;
            entry = cached;
            return true;
        }

        if (TryLoadSdlImageTexture(
                renderer,
                imagePath,
                usePixelAlphaColorKey,
                explicitColorKey,
                out TextureEntry? sdlImageEntry) &&
            sdlImageEntry is not null)
        {
            _imageTextureCache[cacheKey] = sdlImageEntry;
            entry = sdlImageEntry;
            return true;
        }

        if (TryLoadSwfTexture(
                renderer,
                imagePath,
                usePixelAlphaColorKey,
                normalizedPixelAlphaPosition,
                explicitColorKey,
                out TextureEntry? swfEntry) &&
            swfEntry is not null)
        {
            _imageTextureCache[cacheKey] = swfEntry;
            entry = swfEntry;
            return true;
        }

        if (TryLoadRasterTexturePixels(
                imagePath,
                usePixelAlphaColorKey,
                normalizedPixelAlphaPosition,
                explicitColorKey,
                out RasterImageLoader.TexturePixels? pixels) &&
            pixels is not null)
        {
            IntPtr skiaTexture = CreateTextureFromPixels(renderer, pixels);
            if (skiaTexture == IntPtr.Zero)
            {
                _failedImagePaths.Add(cacheKey);
                return false;
            }

            TextureEntry skiaEntry = new TextureEntry(skiaTexture, pixels.Width, pixels.Height, Environment.TickCount64);
            _imageTextureCache[cacheKey] = skiaEntry;
            entry = skiaEntry;
            return true;
        }

        _failedImagePaths.Add(cacheKey);
        return false;
    }

    private static bool TryLoadSdlImageTexture(
        IntPtr renderer,
        string imagePath,
        bool usePixelAlphaColorKey,
        Color? explicitColorKey,
        out TextureEntry? entry)
    {
        entry = null;
        if (renderer == IntPtr.Zero ||
            Sdl3GpuDraw.IsCanvasHandle(renderer) ||
            usePixelAlphaColorKey ||
            explicitColorKey.HasValue)
        {
            return false;
        }
        string extension = Path.GetExtension(imagePath);
        if (extension.Equals(".swf", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        IntPtr texture = Image.LoadTexture(renderer, imagePath);
        if (texture == IntPtr.Zero)
        {
            return false;
        }

        if (!SDL.GetTextureSize(texture, out float width, out float height) ||
            width <= 0.0f ||
            height <= 0.0f)
        {
            SDL.DestroyTexture(texture);
            return false;
        }

        SDL.SetTextureBlendMode(texture, SDL.BlendMode.Blend);
        SDL.SetTextureScaleMode(texture, SDL.ScaleMode.Linear);
        entry = new TextureEntry(
            texture,
            Math.Max(1, (int)Math.Round(width, MidpointRounding.AwayFromZero)),
            Math.Max(1, (int)Math.Round(height, MidpointRounding.AwayFromZero)),
            Environment.TickCount64);
        return true;
    }

    private bool TryGetTiledModelTexture(
        IntPtr renderer,
        string imagePath,
        int repeatColumns,
        int repeatRows,
        out TextureEntry? entry)
    {
        entry = null;
        repeatColumns = Math.Clamp(repeatColumns, 1, ModelTiledTextureMaxRepeatsPerAxis);
        repeatRows = Math.Clamp(repeatRows, 1, ModelTiledTextureMaxRepeatsPerAxis);
        if (repeatColumns <= 1 && repeatRows <= 1)
        {
            return TryGetImageTexture(renderer, imagePath, out entry);
        }

        string cacheKey = string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{imagePath}|modeltile:{repeatColumns}x{repeatRows}");
        if (_failedImagePaths.Contains(cacheKey))
        {
            return false;
        }

        if (_imageTextureCache.TryGetValue(cacheKey, out TextureEntry? cached))
        {
            cached.LastUsedTicks = Environment.TickCount64;
            entry = cached;
            return true;
        }

        if (TryLoadRasterTexturePixels(
                imagePath,
                usePixelAlphaColorKey: false,
                pixelAlphaPosition: 0,
                explicitColorKey: null,
                out RasterImageLoader.TexturePixels? sourcePixels) &&
            sourcePixels is not null)
        {
            RasterImageLoader.TexturePixels? tiledPixels = RasterImageLoader.CreateTiledTexturePixels(
                sourcePixels,
                repeatColumns,
                repeatRows,
                ModelTiledTextureMaxDimension);
            if (tiledPixels is not null)
            {
                IntPtr pixelTexture = CreateTextureFromPixels(renderer, tiledPixels);
                if (pixelTexture != IntPtr.Zero)
                {
                    TextureEntry pixelEntry = new TextureEntry(pixelTexture, tiledPixels.Width, tiledPixels.Height, Environment.TickCount64);
                    _imageTextureCache[cacheKey] = pixelEntry;
                    entry = pixelEntry;
                    _logInfo($"Model texture tiling: {Path.GetFileName(imagePath)} repeated {repeatColumns}x{repeatRows} into {tiledPixels.Width}x{tiledPixels.Height}.");
                    return true;
                }
            }
        }

        _failedImagePaths.Add(cacheKey);
        return false;
    }

    // Marks a movie as unplayable and says why, once per movie.
    private void MarkMovieFailed(string path, string reason)
    {
        if (_failedMoviePaths.Add(path))
        {
            _logInfo($"Movie cannot play: {path}: {reason}");
        }
    }

    // The exception's type, message and where it was thrown: exception logging is off by default, so this line
    // is the only record of why a movie stopped.
    private static string DescribeMovieException(Exception exception)
    {
        Exception innermost = exception;
        while (innermost.InnerException is not null)
        {
            innermost = innermost.InnerException;
        }

        string? thrownAt = innermost.StackTrace?
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault();
        return $"decoding failed: {innermost.GetType().Name}: {innermost.Message}{(thrownAt is null ? string.Empty : " " + thrownAt)}";
    }

    // Logs the first frame of each movie that reaches a texture, so a log shows which movies played.
    private void ReportMoviePlaying(string path, int width, int height)
    {
        if (_reportedMoviePaths.Add(path))
        {
            string decoder = _movieFrameSources.TryGetValue(path, out IMovieFrameSource? source) ? source.StatusText : string.Empty;
            _logInfo($"Movie playing: {path} ({width}x{height}{(decoder.Length > 0 ? ", " + decoder : string.Empty)})");
        }
    }

    private bool TryGetMovieTexture(IntPtr renderer, string path, out TextureEntry? entry)
    {
        entry = null;
        if (_failedMoviePaths.Contains(path))
        {
            return TryUseCachedMovieTexture(path, out entry);
        }

        IMovieFrameSource? frameSource = GetMovieFrameSource(path);
        if (frameSource is null || !frameSource.CanDecode)
        {
            MarkMovieFailed(path, File.Exists(path) ? "it could not be opened (see the message above)" : "the file does not exist");
            return TryUseCachedMovieTexture(path, out entry);
        }

        if (frameSource is IIndexedMovieFrameSource indexedFrameSource)
        {
            return TryGetIndexedMovieTexture(renderer, path, indexedFrameSource, out entry);
        }

        if (_useMultipleCores)
        {
            return TryGetAsyncMovieTexture(renderer, path, frameSource, out entry);
        }

        MoviePixelFrame? frame = TryDecodeMoviePixelFrame(path, frameSource, Environment.TickCount64);
        return frame is not null
            ? TryUpdateMovieTextureFromPixelFrame(renderer, path, frame, out entry)
            : TryUseCachedMovieTexture(path, out entry);
    }

    private bool TryUpdateMovieTextureFromPixelFrame(
        IntPtr renderer,
        string path,
        MoviePixelFrame frame,
        out TextureEntry? entry)
    {
        entry = null;
        int frameWidth = frame.Width;
        int frameHeight = frame.Height;
        if (frameWidth <= 0 || frameHeight <= 0 || frame.Pixels.Length == 0)
        {
            MarkMovieFailed(path, $"a decoded frame was empty ({frameWidth}x{frameHeight})");
            return TryUseCachedMovieTexture(path, out entry);
        }

        _movieLastUsedTicks[path] = Environment.TickCount64;
        if (_movieTextureCache.TryGetValue(path, out TextureEntry? cached) &&
            cached.Width == frameWidth &&
            cached.Height == frameHeight)
        {
            if (!UpdateTextureFromMoviePixelFrame(cached.Texture, frame))
            {
                MarkMovieFailed(path, $"updating its {frameWidth}x{frameHeight} texture failed: {SDL.GetError()}");
                return TryUseCachedMovieTexture(path, out entry);
            }

            cached.LastUsedTicks = Environment.TickCount64;
            cached.SourceFrameIdentity = null;
            entry = cached;
            return true;
        }

        if (_movieTextureCache.TryGetValue(path, out TextureEntry? stale))
        {
            SDL.DestroyTexture(stale.Texture);
            _movieTextureCache.Remove(path);
        }

        IntPtr newTexture = CreateTextureFromMoviePixelFrame(renderer, frame);
        if (newTexture == IntPtr.Zero)
        {
            MarkMovieFailed(path, $"creating its {frameWidth}x{frameHeight} texture failed: {SDL.GetError()}");
            return TryUseCachedMovieTexture(path, out entry);
        }

        TextureEntry created = new TextureEntry(newTexture, frameWidth, frameHeight, Environment.TickCount64);
        _movieTextureCache[path] = created;
        _failedMoviePaths.Remove(path);
        ReportMoviePlaying(path, frameWidth, frameHeight);
        entry = created;
        return true;
    }

    private bool TryGetAsyncMovieTexture(
        IntPtr renderer,
        string path,
        IMovieFrameSource frameSource,
        out TextureEntry? entry)
    {
        entry = null;
        AsyncMovieFrameState state = GetAsyncMovieFrameState(path);
        MoviePixelFrame? completedFrame = TryTakeAsyncMovieFrame(path, state);
        if (completedFrame is not null)
        {
            bool updated = TryUpdateMovieTextureFromPixelFrame(renderer, path, completedFrame, out entry);
            StartAsyncMovieDecodeIfNeeded(path, frameSource, state);
            return updated || TryUseCachedMovieTexture(path, out entry);
        }

        StartAsyncMovieDecodeIfNeeded(path, frameSource, state);
        return TryUseCachedMovieTexture(path, out entry);
    }

    private AsyncMovieFrameState GetAsyncMovieFrameState(string path)
    {
        if (_asyncMovieFrameStates.TryGetValue(path, out AsyncMovieFrameState? state))
        {
            return state;
        }

        state = new AsyncMovieFrameState();
        _asyncMovieFrameStates[path] = state;
        return state;
    }

    private MoviePixelFrame? TryTakeAsyncMovieFrame(string path, AsyncMovieFrameState state)
    {
        lock (state.Gate)
        {
            if (state.DecodeTask is { IsCompleted: true } completedTask)
            {
                try
                {
                    state.CompletedFrame = completedTask.GetAwaiter().GetResult();
                }
                catch (Exception ex)
                {
                    state.Error = ex;
                }

                state.DecodeTask = null;
            }

            if (state.Error is not null)
            {
                _logManagedException($"Async movie decode failed for {path}", state.Error);
                MarkMovieFailed(path, DescribeMovieException(state.Error));
                state.Error = null;
                return null;
            }

            MoviePixelFrame? completedFrame = state.CompletedFrame;
            state.CompletedFrame = null;
            return completedFrame;
        }
    }

    private void StartAsyncMovieDecodeIfNeeded(
        string path,
        IMovieFrameSource frameSource,
        AsyncMovieFrameState state)
    {
        lock (state.Gate)
        {
            if (state.DecodeTask is not null || state.CompletedFrame is not null)
            {
                return;
            }

            long requestTicks = Environment.TickCount64;
            state.DecodeTask = Task.Run(() => frameSource.GetPixelFrame(requestTicks));
            _movieLastUsedTicks[path] = requestTicks;
        }
    }

    private MoviePixelFrame? TryDecodeMoviePixelFrame(string path, IMovieFrameSource frameSource, long requestTicks)
    {
        try
        {
            return frameSource.GetPixelFrame(requestTicks);
        }
        catch (Exception ex)
        {
            _logManagedException($"Inline movie pixel decode failed for {path}", ex);
            ResetMovieFrameSource(path);
            MarkMovieFailed(path, DescribeMovieException(ex));
            return null;
        }
    }

    private bool TryGetIndexedMovieTexture(
        IntPtr renderer,
        string path,
        IIndexedMovieFrameSource frameSource,
        out TextureEntry? entry)
    {
        entry = null;
        long nowTicks = Environment.TickCount64;
        int frameIndex = Math.Clamp(frameSource.GetFrameIndex(nowTicks), 0, Math.Max(0, frameSource.FrameCount - 1));
        string frameCacheKey = BuildMovieFrameCacheKey(path, frameIndex);
        _movieLastUsedTicks[path] = nowTicks;

        if (_movieTextureCache.TryGetValue(frameCacheKey, out TextureEntry? cached))
        {
            cached.LastUsedTicks = nowTicks;
            entry = cached;
            return true;
        }

        MoviePixelFrame? frame = frameSource.GetPixelFrame(frameIndex);
        if (frame is null)
        {
            return TryUseCachedIndexedMovieTexture(path, out entry);
        }

        int frameWidth = frame.Width;
        int frameHeight = frame.Height;
        IntPtr texture = CreateTextureFromMoviePixelFrame(renderer, frame);
        if (texture == IntPtr.Zero)
        {
            MarkMovieFailed(path, $"creating its {frameWidth}x{frameHeight} texture failed: {SDL.GetError()}");
            return TryUseCachedIndexedMovieTexture(path, out entry);
        }

        TextureEntry created = new TextureEntry(texture, frameWidth, frameHeight, nowTicks);
        _movieTextureCache[frameCacheKey] = created;
        _failedMoviePaths.Remove(path);
        ReportMoviePlaying(path, frameWidth, frameHeight);
        entry = created;
        return true;
    }

    private bool TryUseCachedIndexedMovieTexture(string path, out TextureEntry? entry)
    {
        entry = null;
        string prefix = BuildMovieFrameCacheKeyPrefix(path);
        foreach (KeyValuePair<string, TextureEntry> pair in _movieTextureCache)
        {
            if (!pair.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            pair.Value.LastUsedTicks = Environment.TickCount64;
            _movieLastUsedTicks[path] = Environment.TickCount64;
            entry = pair.Value;
            return true;
        }

        return TryUseCachedMovieTexture(path, out entry);
    }

    private bool TryUseCachedMovieTexture(string path, out TextureEntry? entry)
    {
        entry = null;
        if (_movieTextureCache.TryGetValue(path, out TextureEntry? cachedTexture))
        {
            cachedTexture.LastUsedTicks = Environment.TickCount64;
            _movieLastUsedTicks[path] = Environment.TickCount64;
            entry = cachedTexture;
            return true;
        }

        return false;
    }

    private IMovieFrameSource? GetMovieFrameSource(string path)
    {
        if (_movieFrameSources.TryGetValue(path, out IMovieFrameSource? cached))
        {
            return cached;
        }

        IMovieFrameSource? source;
        try
        {
            source = MovieFrameSourceFactory.Open(path);
        }
        catch (Exception ex)
        {
            _logManagedException($"Failed to open movie source {path}", ex);
            return null;
        }

        if (source is null)
        {
            return null;
        }

        if (!source.CanDecode)
        {
            if (!string.IsNullOrWhiteSpace(source.StatusText))
            {
                _logInfo($"Movie source unavailable for {path}: {source.StatusText}");
            }

            source.Dispose();
            return null;
        }

        _movieFrameSources[path] = source;
        _movieLastUsedTicks[path] = Environment.TickCount64;
        return source;
    }

    private void RemoveMovieFrameSource(IntPtr renderer, string path)
    {
        WaitForAsyncMovieFrameState(path, Timeout.InfiniteTimeSpan);
        if (_movieFrameSources.TryGetValue(path, out IMovieFrameSource? source))
        {
            source.Dispose();
            _movieFrameSources.Remove(path);
        }

        _movieLastUsedTicks.Remove(path);
        FlushRendererBeforeDestroyingMovieTextures(renderer, path);
        if (_movieTextureCache.TryGetValue(path, out TextureEntry? texture))
        {
            SDL.DestroyTexture(texture.Texture);
            _movieTextureCache.Remove(path);
        }

        string frameCacheKeyPrefix = BuildMovieFrameCacheKeyPrefix(path);
        List<string> frameCacheKeys = new List<string>();
        foreach (string cacheKey in _movieTextureCache.Keys)
        {
            if (cacheKey.StartsWith(frameCacheKeyPrefix, StringComparison.OrdinalIgnoreCase))
            {
                frameCacheKeys.Add(cacheKey);
            }
        }

        foreach (string cacheKey in frameCacheKeys)
        {
            SDL.DestroyTexture(_movieTextureCache[cacheKey].Texture);
            _movieTextureCache.Remove(cacheKey);
        }
    }

    private void FlushRendererBeforeDestroyingMovieTextures(IntPtr renderer, string path)
    {
        if (renderer != IntPtr.Zero && !SDL.FlushRenderer(renderer))
        {
            _logInfo($"SDL FlushRenderer failed before retiring movie textures for {path}: {SDL.GetError()}");
        }
    }

    private void ResetMovieFrameSource(string path)
    {
        WaitForAsyncMovieFrameState(path, Timeout.InfiniteTimeSpan);
        if (_movieFrameSources.TryGetValue(path, out IMovieFrameSource? source))
        {
            source.Dispose();
            _movieFrameSources.Remove(path);
        }
    }

    private void PruneMovieSources(IntPtr renderer)
    {
        long now = Environment.TickCount64;
        if (now < _nextMoviePruneTicks)
        {
            return;
        }

        _nextMoviePruneTicks = now + MovieSourcePruneIntervalMilliseconds;
        if (_movieLastUsedTicks.Count == 0)
        {
            return;
        }

        List<string> stale = new List<string>();
        foreach (KeyValuePair<string, long> pair in _movieLastUsedTicks)
        {
            if (now - pair.Value > MovieSourceIdleMilliseconds)
            {
                if (IsAsyncMovieFrameDecodeRunning(pair.Key))
                {
                    continue;
                }

                stale.Add(pair.Key);
            }
        }

        int remainingPruneCount = MaxMovieSourcesPrunedPerPass;
        foreach (string path in stale)
        {
            RemoveMovieFrameSource(renderer, path);
            if (--remainingPruneCount <= 0)
            {
                break;
            }
        }
    }

    private bool IsAsyncMovieFrameDecodeRunning(string path)
    {
        if (!_asyncMovieFrameStates.TryGetValue(path, out AsyncMovieFrameState? state))
        {
            return false;
        }

        lock (state.Gate)
        {
            return state.DecodeTask is { IsCompleted: false };
        }
    }

    private void WaitForAllAsyncMovieFrameStates()
    {
        foreach (string path in _asyncMovieFrameStates.Keys.ToList())
        {
            WaitForAsyncMovieFrameState(path, Timeout.InfiniteTimeSpan);
        }
    }

    private void WaitForAsyncMovieFrameState(string path, TimeSpan timeout)
    {
        if (!_asyncMovieFrameStates.TryGetValue(path, out AsyncMovieFrameState? state))
        {
            return;
        }

        Task<MoviePixelFrame?>? task;
        lock (state.Gate)
        {
            task = state.DecodeTask;
        }

        if (task is not null && !task.IsCompleted)
        {
            try
            {
                task.Wait(timeout);
            }
            catch (Exception ex)
            {
                _logManagedException($"Async movie decode cleanup failed for {path}", ex);
            }
        }

        MoviePixelFrame? completedFrame = null;
        lock (state.Gate)
        {
            if (state.DecodeTask is { IsCompleted: true } completedTask)
            {
                try
                {
                    completedFrame = completedTask.GetAwaiter().GetResult();
                }
                catch (Exception ex)
                {
                    _logManagedException($"Async movie decode cleanup failed for {path}", ex);
                }
            }

            completedFrame ??= state.CompletedFrame;
            state.DecodeTask = null;
            state.CompletedFrame = null;
            state.Error = null;
        }
        _asyncMovieFrameStates.Remove(path);
    }
    private static IntPtr CreateTextureFromPixels(IntPtr renderer, RasterImageLoader.TexturePixels pixels)
    {
        IntPtr texture = SDL.CreateTexture(
            renderer,
            SDL.PixelFormat.ARGB8888,
            SDL.TextureAccess.Static,
            pixels.Width,
            pixels.Height);
        if (texture == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        SDL.SetTextureBlendMode(texture, SDL.BlendMode.Blend);
        SDL.SetTextureScaleMode(texture, SDL.ScaleMode.Linear);
        GCHandle handle = GCHandle.Alloc(pixels.Pixels, GCHandleType.Pinned);
        try
        {
            if (!SDL.UpdateTexture(texture, IntPtr.Zero, handle.AddrOfPinnedObject(), pixels.Stride))
            {
                SDL.DestroyTexture(texture);
                return IntPtr.Zero;
            }
        }
        finally
        {
            handle.Free();
        }

        return texture;
    }

    private static IntPtr CreateTextureFromMoviePixelFrame(IntPtr renderer, MoviePixelFrame frame)
    {
        IntPtr texture = SDL.CreateTexture(
            renderer,
            SDL.PixelFormat.ARGB8888,
            SDL.TextureAccess.Static,
            frame.Width,
            frame.Height);
        if (texture == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        SDL.SetTextureBlendMode(texture, SDL.BlendMode.Blend);
        SDL.SetTextureScaleMode(texture, SDL.ScaleMode.Linear);
        if (!UpdateTextureFromMoviePixelFrame(texture, frame))
        {
            SDL.DestroyTexture(texture);
            return IntPtr.Zero;
        }

        return texture;
    }

    private static string BuildMovieFrameCacheKey(string path, int frameIndex)
        => $"{BuildMovieFrameCacheKeyPrefix(path)}{frameIndex}";

    private static string BuildMovieFrameCacheKeyPrefix(string path)
        => $"{path}|gif-frame:";

    private static bool UpdateTextureFromMoviePixelFrame(IntPtr texture, MoviePixelFrame frame)
    {
        if (frame.Width <= 0 || frame.Height <= 0 || frame.Stride < frame.Width * 4 || frame.Pixels.Length < frame.Stride * frame.Height)
        {
            return false;
        }

        GCHandle handle = GCHandle.Alloc(frame.Pixels, GCHandleType.Pinned);
        try
        {
            return SDL.UpdateTexture(texture, IntPtr.Zero, handle.AddrOfPinnedObject(), frame.Stride);
        }
        finally
        {
            handle.Free();
        }
    }

    private static bool TryLoadRasterTexturePixels(
        string path,
        bool usePixelAlphaColorKey,
        int pixelAlphaPosition,
        Color? explicitColorKey,
        out RasterImageLoader.TexturePixels? pixels)
    {
        pixels = null;
        string extension = Path.GetExtension(path);
        if (extension.Equals(".svg", StringComparison.OrdinalIgnoreCase))
        {
            pixels = SvgRasterImageLoader.LoadTexturePixels(path);
            if (pixels is null)
            {
                return false;
            }

            ApplyLegacyColorKey(pixels, usePixelAlphaColorKey, pixelAlphaPosition, explicitColorKey);
            return true;
        }

        if (extension.Equals(".swf", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        pixels = RasterImageLoader.LoadTexturePixels(path);
        if (pixels is null)
        {
            return false;
        }

        ApplyLegacyColorKey(pixels, usePixelAlphaColorKey, pixelAlphaPosition, explicitColorKey);
        return true;
    }

    private bool TryLoadSwfTexture(
        IntPtr renderer,
        string imagePath,
        bool usePixelAlphaColorKey,
        int pixelAlphaPosition,
        Color? explicitColorKey,
        out TextureEntry? entry)
    {
        entry = null;
        if (!Path.GetExtension(imagePath).Equals(".swf", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        IMovieFrameSource? source = null;
        try
        {
            source = MovieFrameSourceFactory.Open(imagePath);
            if (source is not null && source.CanDecode)
            {
                MoviePixelFrame? frame = source.GetPixelFrame(Environment.TickCount64);
                if (frame is not null)
                {
                    ApplyLegacyColorKey(frame, usePixelAlphaColorKey, pixelAlphaPosition, explicitColorKey);
                    IntPtr texture = CreateTextureFromMoviePixelFrame(renderer, frame);
                    if (texture != IntPtr.Zero)
                    {
                        entry = new TextureEntry(texture, frame.Width, frame.Height, Environment.TickCount64);
                        return true;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logManagedException($"Failed to decode SWF image {imagePath}", ex);
        }
        finally
        {
            source?.Dispose();
        }

        if (TryResolveSwfRasterFallbackPixels(imagePath, out RasterImageLoader.TexturePixels? fallbackPixels) &&
            fallbackPixels is not null)
        {
            ApplyLegacyColorKey(fallbackPixels, usePixelAlphaColorKey, pixelAlphaPosition, explicitColorKey);
            IntPtr texture = CreateTextureFromPixels(renderer, fallbackPixels);
            if (texture != IntPtr.Zero)
            {
                entry = new TextureEntry(texture, fallbackPixels.Width, fallbackPixels.Height, Environment.TickCount64);
                return true;
            }
        }

        return false;
    }

    private static bool TryResolveSwfRasterFallbackPixels(string swfPath, out RasterImageLoader.TexturePixels? pixels)
    {
        pixels = null;
        string directory = Path.GetDirectoryName(swfPath) ?? string.Empty;
        string baseName = Path.GetFileNameWithoutExtension(swfPath);
        if (string.IsNullOrWhiteSpace(directory) || string.IsNullOrWhiteSpace(baseName))
        {
            return false;
        }

        string[] fallbackExtensions = [".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp"];
        foreach (string extension in fallbackExtensions)
        {
            string candidate = Path.Combine(directory, baseName + extension);
            if (!CaseInsensitivePath.TryResolveFile(candidate, out candidate))
            {
                continue;
            }

            try
            {
                pixels = RasterImageLoader.LoadTexturePixels(candidate);
                if (pixels is not null)
                {
                    return true;
                }
            }
            catch
            {
            }
        }

        pixels = SwfEmbeddedImageExtractor.TryExtractFirstTexturePixels(swfPath);
        if (pixels is not null)
        {
            return true;
        }

        return false;
    }

    private static Color? ResolveLegacyColorKey(UIObject obj)
    {
        if (obj.BlendMode != UiBlendMode.KeyAlpha)
        {
            return null;
        }

        if (obj.TransparentColorSet)
        {
            return obj.TransparentColor;
        }

        return obj.ColorSet ? obj.Color : null;
    }

    private static Color? ResolveExplicitColorKey(UiBlendMode blendMode, Color? keyAlphaColor)
    {
        return blendMode == UiBlendMode.KeyAlpha ? keyAlphaColor : null;
    }

    private static bool ShouldApplySampledPixelAlphaColorKey(UiBlendMode blendMode, Color? explicitColorKey)
    {
        return blendMode == UiBlendMode.PixelAlpha ||
               (blendMode == UiBlendMode.KeyAlpha && !explicitColorKey.HasValue);
    }

    private static string BuildImageCacheKey(string imagePath, int? pixelAlphaPosition, Color? explicitColorKey)
    {
        if (!pixelAlphaPosition.HasValue && !explicitColorKey.HasValue)
        {
            return imagePath;
        }

        if (explicitColorKey.HasValue)
        {
            Color color = explicitColorKey.Value;
            return string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"{imagePath}|keyalpha:{color.R:X2}{color.G:X2}{color.B:X2}");
        }

        return string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{imagePath}|pixelalpha:{pixelAlphaPosition!.Value}");
    }
    private static void ApplyLegacyColorKey(
        RasterImageLoader.TexturePixels pixels,
        bool usePixelAlphaColorKey,
        int pixelAlphaPosition,
        Color? explicitColorKey)
    {
        if (explicitColorKey.HasValue)
        {
            ApplyColorKey(pixels, explicitColorKey.Value.B, explicitColorKey.Value.G, explicitColorKey.Value.R);
            return;
        }

        if (usePixelAlphaColorKey)
        {
            ApplyPixelAlphaColorKey(pixels, pixelAlphaPosition);
        }
    }

    private static void ApplyLegacyColorKey(
        MoviePixelFrame frame,
        bool usePixelAlphaColorKey,
        int pixelAlphaPosition,
        Color? explicitColorKey)
    {
        if (explicitColorKey.HasValue)
        {
            ApplyColorKey(frame, explicitColorKey.Value.B, explicitColorKey.Value.G, explicitColorKey.Value.R);
            return;
        }

        if (usePixelAlphaColorKey)
        {
            ApplyPixelAlphaColorKey(frame, pixelAlphaPosition);
        }
    }

    private static void ApplyPixelAlphaColorKey(RasterImageLoader.TexturePixels pixels, int pixelAlphaPosition)
    {
        if (!TryResolvePixelAlphaKeyColor(pixels, pixelAlphaPosition, out byte keyBlue, out byte keyGreen, out byte keyRed))
        {
            return;
        }

        ApplyColorKey(pixels, keyBlue, keyGreen, keyRed);
    }

    private static bool TryResolvePixelAlphaKeyColor(
        RasterImageLoader.TexturePixels pixels,
        int pixelAlphaPosition,
        out byte keyBlue,
        out byte keyGreen,
        out byte keyRed)
    {
        keyBlue = 0;
        keyGreen = 0;
        keyRed = 0;
        int pixelCount = pixels.Width * pixels.Height;
        if (pixelCount <= 0)
        {
            return false;
        }

        int normalizedPosition = Math.Clamp(pixelAlphaPosition, 0, pixelCount - 1);
        int x = normalizedPosition % pixels.Width;
        int y = normalizedPosition / pixels.Width;
        int offset = (y * pixels.Stride) + (x * 4);
        if (offset < 0 || offset + 2 >= pixels.Pixels.Length)
        {
            return false;
        }

        keyBlue = pixels.Pixels[offset];
        keyGreen = pixels.Pixels[offset + 1];
        keyRed = pixels.Pixels[offset + 2];
        return true;
    }

    private static void ApplyColorKey(RasterImageLoader.TexturePixels pixels, byte keyBlue, byte keyGreen, byte keyRed)
    {
        const int colorKeyTolerance = 1;
        byte[] data = pixels.Pixels;
        for (int y = 0; y < pixels.Height; y++)
        {
            int rowOffset = y * pixels.Stride;
            for (int x = 0; x < pixels.Width; x++)
            {
                int offset = rowOffset + (x * 4);
                if (offset + 3 >= data.Length)
                {
                    return;
                }

                if (Math.Abs(data[offset] - keyBlue) <= colorKeyTolerance &&
                    Math.Abs(data[offset + 1] - keyGreen) <= colorKeyTolerance &&
                    Math.Abs(data[offset + 2] - keyRed) <= colorKeyTolerance)
                {
                    data[offset + 3] = 0;
                }
            }
        }
    }

    private static void ApplyPixelAlphaColorKey(MoviePixelFrame frame, int pixelAlphaPosition)
    {
        if (!TryResolvePixelAlphaKeyColor(frame, pixelAlphaPosition, out byte keyBlue, out byte keyGreen, out byte keyRed))
        {
            return;
        }

        ApplyColorKey(frame, keyBlue, keyGreen, keyRed);
    }

    private static bool TryResolvePixelAlphaKeyColor(
        MoviePixelFrame frame,
        int pixelAlphaPosition,
        out byte keyBlue,
        out byte keyGreen,
        out byte keyRed)
    {
        keyBlue = 0;
        keyGreen = 0;
        keyRed = 0;
        int pixelCount = frame.Width * frame.Height;
        if (pixelCount <= 0)
        {
            return false;
        }

        int normalizedPosition = Math.Clamp(pixelAlphaPosition, 0, pixelCount - 1);
        int x = normalizedPosition % frame.Width;
        int y = normalizedPosition / frame.Width;
        int offset = (y * frame.Stride) + (x * 4);
        if (offset < 0 || offset + 2 >= frame.Pixels.Length)
        {
            return false;
        }

        keyBlue = frame.Pixels[offset];
        keyGreen = frame.Pixels[offset + 1];
        keyRed = frame.Pixels[offset + 2];
        return true;
    }

    private static void ApplyColorKey(MoviePixelFrame frame, byte keyBlue, byte keyGreen, byte keyRed)
    {
        const int colorKeyTolerance = 1;
        byte[] data = frame.Pixels;
        for (int y = 0; y < frame.Height; y++)
        {
            int rowOffset = y * frame.Stride;
            for (int x = 0; x < frame.Width; x++)
            {
                int offset = rowOffset + (x * 4);
                if (offset + 3 >= data.Length)
                {
                    return;
                }

                if (Math.Abs(data[offset] - keyBlue) <= colorKeyTolerance &&
                    Math.Abs(data[offset + 1] - keyGreen) <= colorKeyTolerance &&
                    Math.Abs(data[offset + 2] - keyRed) <= colorKeyTolerance)
                {
                    data[offset + 3] = 0;
                }
            }
        }
    }

    private string? ResolveAssetPath(string? resolvedPath, params string?[] fallbackPaths)
    {
        if (!string.IsNullOrWhiteSpace(resolvedPath) && CaseInsensitivePath.TryResolveFile(resolvedPath, out string existingResolved))
        {
            return existingResolved;
        }

        string appRoot = _assetResolutionContext?.AppRoot ?? Directory.GetCurrentDirectory();
        foreach (string? fallbackPath in fallbackPaths)
        {
            if (string.IsNullOrWhiteSpace(fallbackPath))
            {
                continue;
            }

            if (Path.IsPathRooted(fallbackPath) && CaseInsensitivePath.TryResolveFile(fallbackPath, out string existingFallback))
            {
                return existingFallback;
            }

            string combinedPath = Path.Combine(appRoot, fallbackPath.Replace('/', Path.DirectorySeparatorChar));
            if (CaseInsensitivePath.TryResolveFile(combinedPath, out string existingCombined))
            {
                return existingCombined;
            }
        }

        return null;
    }

    private static bool IsKnownImageExtension(string extension)
    {
        return extension.Equals(".png", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".bmp", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".gif", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".webp", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".svg", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsKnownMovieExtension(string extension)
    {
        return extension.Equals(".avi", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".mpg", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".mpeg", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".mp4", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".wmv", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".mov", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".mkv", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".flv", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".gif", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".m4v", StringComparison.OrdinalIgnoreCase);
    }

}
