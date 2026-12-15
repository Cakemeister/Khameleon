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
using FFmpeg.AutoGen;

namespace Khameleon.Ffmpeg;
internal unsafe sealed class FFmpegAutoGenMovieFrameSource : IMovieFrameSource
{
    private const double FrameSelectionSlackSeconds = 0.001d;
    private const double MaxPlaybackCatchupSeconds = 0.35d;
    private const int MaxDecodeFramesPerCall = 18;
    private const int MaxDecodeMillisecondsPerCall = 12;
    private const int MaxInitialDecodeMillisecondsPerCall = 45;
    private const int ScaledBufferAlignment = 16;
    private const int ScaledBufferSupportedPaddingBytes = 64;
    private const int ScaledBufferGuardBytes = 256;
    private const byte ScaledBufferGuardValue = 0xA5;
    private const AVPixelFormat OutputPixelFormat = AVPixelFormat.AV_PIX_FMT_BGRA;

    private readonly AVFormatContext* _formatContext;
    private readonly AVCodecContext* _codecContext;
    private readonly AVFrame* _decodedFrame;
    private readonly AVPacket* _packet;
    private readonly SwsContext* _scaleContext;
    private readonly int _videoStreamIndex;
    private readonly int _width;
    private readonly int _height;
    private readonly AVRational _timeBase;
    private readonly double _nominalFramesPerSecond;
    private readonly double _durationSeconds;
    private readonly string _decoderName;
    private byte_ptrArray4 _scaledData;
    private int_array4 _scaledLineSizes;
    private byte* _scaledBuffer;
    private readonly int _scaledBufferSize;
    private MoviePixelFrame? _currentPixelFrame;
    private long _frameZeroTick;
    private double _lastRequestedSeconds;
    private double _currentFrameSeconds;
    private long _fallbackFrameIndex;
    private long _decodeCalls;
    private long _decodedFramesTotal;
    private long _nextNoFrameWarnTick;
    private long _nextDecodeHeartbeatTick;
    private long _nextRestartInfoTick;
    private bool _flushPacketSent;
    private bool _disposed;

    private FFmpegAutoGenMovieFrameSource(
        string filePath,
        AVFormatContext* formatContext,
        AVCodecContext* codecContext,
        AVFrame* decodedFrame,
        AVPacket* packet,
        SwsContext* scaleContext,
        int videoStreamIndex,
        int width,
        int height,
        AVRational timeBase,
        double nominalFramesPerSecond,
        double durationSeconds,
        string decoderName,
        byte_ptrArray4 scaledData,
        int_array4 scaledLineSizes,
        byte* scaledBuffer,
        int scaledBufferSize)
    {
        FilePath = filePath;
        _formatContext = formatContext;
        _codecContext = codecContext;
        _decodedFrame = decodedFrame;
        _packet = packet;
        _scaleContext = scaleContext;
        _videoStreamIndex = videoStreamIndex;
        _width = width;
        _height = height;
        _timeBase = timeBase;
        _nominalFramesPerSecond = nominalFramesPerSecond;
        _durationSeconds = durationSeconds;
        _decoderName = decoderName;
        _scaledData = scaledData;
        _scaledLineSizes = scaledLineSizes;
        _scaledBuffer = scaledBuffer;
        _scaledBufferSize = scaledBufferSize;
        _currentFrameSeconds = -1d;
        _lastRequestedSeconds = -1d;
        _fallbackFrameIndex = 0L;
        StatusText = $"FFmpeg {_decoderName} {_width}x{_height}";
    }

    public string FilePath { get; }

    public bool CanDecode
    {
        get
        {
            return !_disposed;
        }
    }

    public string StatusText { get; }

    public static IMovieFrameSource Open(string filePath)
    {
        if (!FFmpegAutoGenIntegration.TryInitialize(out string initializationStatus))
        {
            return new UnsupportedMovieFrameSource(filePath, initializationStatus);
        }

        AVFormatContext* formatContext = null;
        AVCodecContext* codecContext = null;
        AVFrame* decodedFrame = null;
        AVPacket* packet = null;
        SwsContext* scaleContext = null;
        byte_ptrArray4 scaledData = default;
        int_array4 scaledLineSizes = default;
        byte* scaledBuffer = null;
        int scaledBufferSize = 0;

        try
        {
            int openResult = ffmpeg.avformat_open_input(&formatContext, filePath, null, null);
            ThrowOnError(openResult, $"Failed to open movie file {filePath}.");

            int streamInfoResult = ffmpeg.avformat_find_stream_info(formatContext, null);
            ThrowOnError(streamInfoResult, $"Failed to read stream info for {filePath}.");

            AVCodec* decoder = null;
            int videoStreamIndex = ffmpeg.av_find_best_stream(formatContext, AVMediaType.AVMEDIA_TYPE_VIDEO, -1, -1, &decoder, 0);
            ThrowOnError(videoStreamIndex, $"No video stream was found in {filePath}.");

            if (decoder == null)
            {
                return new UnsupportedMovieFrameSource(filePath, $"No FFmpeg video decoder is available for {filePath}.");
            }

            codecContext = ffmpeg.avcodec_alloc_context3(decoder);
            if (codecContext == null)
            {
                return new UnsupportedMovieFrameSource(filePath, $"Failed to allocate a decoder context for {filePath}.");
            }

            AVStream* stream = formatContext->streams[videoStreamIndex];
            int codecParametersResult = ffmpeg.avcodec_parameters_to_context(codecContext, stream->codecpar);
            ThrowOnError(codecParametersResult, $"Failed to copy codec parameters for {filePath}.");

            int openDecoderResult = ffmpeg.avcodec_open2(codecContext, decoder, null);
            ThrowOnError(openDecoderResult, $"Failed to open the FFmpeg decoder for {filePath}.");

            int width = codecContext->width;
            int height = codecContext->height;
            if (width <= 0 || height <= 0)
            {
                return new UnsupportedMovieFrameSource(filePath, $"Movie stream {filePath} did not expose a valid frame size.");
            }

            decodedFrame = ffmpeg.av_frame_alloc();
            if (decodedFrame == null)
            {
                return new UnsupportedMovieFrameSource(filePath, $"Failed to allocate a decode frame for {filePath}.");
            }

            packet = ffmpeg.av_packet_alloc();
            if (packet == null)
            {
                return new UnsupportedMovieFrameSource(filePath, $"Failed to allocate a decode packet for {filePath}.");
            }

            scaleContext = ffmpeg.sws_getContext(
                width,
                height,
                codecContext->pix_fmt,
                width,
                height,
                OutputPixelFormat,
                (int)SwsFlags.SWS_BILINEAR,
                null,
                null,
                null);

            if (scaleContext == null)
            {
                return new UnsupportedMovieFrameSource(filePath, $"Failed to create the FFmpeg scaler for {filePath}.");
            }

            scaledBuffer = AllocateScaledBuffer(filePath, width, height, ref scaledData, ref scaledLineSizes, out scaledBufferSize);

            double nominalFramesPerSecond = GetNominalFramesPerSecond(stream);
            double durationSeconds = GetDurationSeconds(formatContext, stream, videoStreamIndex);
            string decoderName = GetDecoderName(decoder);

            return new FFmpegAutoGenMovieFrameSource(
                filePath,
                formatContext,
                codecContext,
                decodedFrame,
                packet,
                scaleContext,
                videoStreamIndex,
                width,
                height,
                stream->time_base,
                nominalFramesPerSecond,
                durationSeconds,
                decoderName,
                scaledData,
                scaledLineSizes,
                scaledBuffer,
                scaledBufferSize);
        }
        catch (Exception ex)
        {
            MovieFrameSourceDiagnostics.Warn($"FFmpeg decoder open failed for {filePath}: {ex}");
            FreeResources(ref formatContext, ref codecContext, ref decodedFrame, ref packet, ref scaleContext, ref scaledBuffer);
            return new UnsupportedMovieFrameSource(filePath, ex.Message);
        }
    }

    public MoviePixelFrame? GetPixelFrame(long nowTicks)
    {
        if (_disposed)
        {
            return null;
        }

        if (_frameZeroTick == 0L)
        {
            _frameZeroTick = nowTicks;
        }

        double requestedSeconds = Math.Max(0d, (nowTicks - _frameZeroTick) / 1000d);
        if (_durationSeconds > 0d)
        {
            requestedSeconds %= _durationSeconds;
        }

        if (_currentFrameSeconds >= 0d)
        {
            double maximumAllowedSeconds = _currentFrameSeconds + MaxPlaybackCatchupSeconds;
            if (requestedSeconds > maximumAllowedSeconds)
            {
                requestedSeconds = maximumAllowedSeconds;
                _frameZeroTick = nowTicks - (long)Math.Round(requestedSeconds * 1000d, MidpointRounding.AwayFromZero);
            }
        }

        if (_lastRequestedSeconds >= 0d && requestedSeconds + FrameSelectionSlackSeconds < _lastRequestedSeconds)
        {
            Restart();
        }

        _lastRequestedSeconds = requestedSeconds;

        if (_currentPixelFrame is not null && _currentFrameSeconds >= 0d && _currentFrameSeconds + FrameSelectionSlackSeconds >= requestedSeconds)
        {
            return _currentPixelFrame;
        }

        if (TryDecodePixelsUntil(requestedSeconds, out MoviePixelFrame? decodedFrame))
        {
            return decodedFrame;
        }

        WarnIfNoFrameAvailable(requestedSeconds, "decode budget exhausted without pixel frame");
        return _currentPixelFrame;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        AVFormatContext* formatContext = _formatContext;
        AVCodecContext* codecContext = _codecContext;
        AVFrame* decodedFrame = _decodedFrame;
        AVPacket* packet = _packet;
        SwsContext* scaleContext = _scaleContext;
        byte* scaledBuffer = _scaledBuffer;
        FreeResources(ref formatContext, ref codecContext, ref decodedFrame, ref packet, ref scaleContext, ref scaledBuffer);
        MovieFrameSourceDiagnostics.Info($"FFmpeg decoder disposed: {BuildDiagnostics(_lastRequestedSeconds)}");
    }

    private bool TryDecodePixelsUntil(double requestedSeconds, out MoviePixelFrame? decodedFrame)
    {
        decodedFrame = null;
        long decodeStartTick = Environment.TickCount64;
        int decodedFrames = 0;
        int loopGuard = 0;
        _decodeCalls++;
        int maxDecodeMilliseconds = _currentPixelFrame is null ? MaxInitialDecodeMillisecondsPerCall : MaxDecodeMillisecondsPerCall;

        while (true)
        {
            loopGuard++;
            if (loopGuard > 4096)
            {
                WarnIfNoFrameAvailable(requestedSeconds, $"loop guard hit after {loopGuard} iterations");
                return _currentPixelFrame is not null;
            }

            long elapsedMilliseconds = Environment.TickCount64 - decodeStartTick;
            if (decodedFrames >= MaxDecodeFramesPerCall || elapsedMilliseconds >= maxDecodeMilliseconds)
            {
                decodedFrame = _currentPixelFrame;
                LogDecodeHeartbeat(requestedSeconds, decodedFrames, elapsedMilliseconds, false);
                return _currentPixelFrame is not null;
            }

            int receiveResult = ffmpeg.avcodec_receive_frame(_codecContext, _decodedFrame);
            if (receiveResult == 0)
            {
                double frameSeconds = GetFrameSeconds(_decodedFrame);
                MoviePixelFrame pixelFrame;
                try
                {
                    pixelFrame = ConvertDecodedFrameToPixelFrame();
                }
                catch (Exception ex)
                {
                    MovieFrameSourceDiagnostics.Warn($"FFmpeg pixel frame conversion failed for {FilePath}: {ex.Message}. {BuildDiagnostics(requestedSeconds)}");
                    throw;
                }

                _currentPixelFrame = pixelFrame;
                _currentFrameSeconds = frameSeconds;
                decodedFrames++;
                _decodedFramesTotal++;

                ffmpeg.av_frame_unref(_decodedFrame);
                if (frameSeconds + FrameSelectionSlackSeconds >= requestedSeconds)
                {
                    decodedFrame = _currentPixelFrame;
                    LogDecodeHeartbeat(requestedSeconds, decodedFrames, Environment.TickCount64 - decodeStartTick, true);
                    return true;
                }

                continue;
            }

            if (receiveResult == ffmpeg.AVERROR_EOF)
            {
                return TryCompleteAtEndOfStream(requestedSeconds, decodedFrames, decodeStartTick, out decodedFrame);
            }

            if (receiveResult != FFmpegAutoGenIntegration.AvErrorAgain)
            {
                ThrowOnError(receiveResult, $"FFmpeg frame receive failed for {FilePath}.");
            }

            int readResult = ffmpeg.av_read_frame(_formatContext, _packet);
            if (readResult < 0)
            {
                if (_flushPacketSent)
                {
                    return TryCompleteAtEndOfStream(requestedSeconds, decodedFrames, decodeStartTick, out decodedFrame);
                }

                int flushResult = ffmpeg.avcodec_send_packet(_codecContext, null);
                ThrowOnError(flushResult, $"FFmpeg flush failed for {FilePath}.");
                _flushPacketSent = true;
                continue;
            }

            try
            {
                if (_packet->stream_index != _videoStreamIndex)
                {
                    continue;
                }

                int sendResult = ffmpeg.avcodec_send_packet(_codecContext, _packet);
                ThrowOnError(sendResult, $"FFmpeg packet send failed for {FilePath}.");
            }
            finally
            {
                ffmpeg.av_packet_unref(_packet);
            }
        }
    }

    private bool TryCompleteAtEndOfStream(
        double requestedSeconds,
        int decodedFrames,
        long decodeStartTick,
        out MoviePixelFrame? decodedFrame)
    {
        decodedFrame = _currentPixelFrame;
        if (_currentPixelFrame is null)
        {
            WarnIfNoFrameAvailable(requestedSeconds, "end of stream before pixel frame");
            return false;
        }

        if (_durationSeconds > 0d)
        {
            _currentFrameSeconds = Math.Max(_currentFrameSeconds, _durationSeconds);
        }
        else if (requestedSeconds > _currentFrameSeconds)
        {
            _currentFrameSeconds = requestedSeconds;
        }

        LogDecodeHeartbeat(requestedSeconds, decodedFrames, Environment.TickCount64 - decodeStartTick, true);
        return true;
    }

    private void Restart()
    {
        long nowTicks = Environment.TickCount64;
        if (nowTicks >= _nextRestartInfoTick)
        {
            _nextRestartInfoTick = nowTicks + 30000L;
            MovieFrameSourceDiagnostics.Info($"FFmpeg restart requested: {BuildDiagnostics(_lastRequestedSeconds)}");
        }

        int seekResult = ffmpeg.av_seek_frame(_formatContext, _videoStreamIndex, 0L, ffmpeg.AVSEEK_FLAG_BACKWARD);
        ThrowOnError(seekResult, $"FFmpeg movie restart failed for {FilePath}.");
        ffmpeg.avcodec_flush_buffers(_codecContext);
        ffmpeg.av_packet_unref(_packet);
        ffmpeg.av_frame_unref(_decodedFrame);
        _flushPacketSent = false;
        _currentFrameSeconds = -1d;
        _currentPixelFrame = null;
        _fallbackFrameIndex = 0L;
    }

    private double GetFrameSeconds(AVFrame* frame)
    {
        long bestTimestamp = frame->best_effort_timestamp;
        if (bestTimestamp != ffmpeg.AV_NOPTS_VALUE)
        {
            return bestTimestamp * ffmpeg.av_q2d(_timeBase);
        }

        long presentationTimestamp = frame->pts;
        if (presentationTimestamp != ffmpeg.AV_NOPTS_VALUE)
        {
            return presentationTimestamp * ffmpeg.av_q2d(_timeBase);
        }

        double frameSeconds = _fallbackFrameIndex / _nominalFramesPerSecond;
        _fallbackFrameIndex++;
        return frameSeconds;
    }

    private MoviePixelFrame ConvertDecodedFrameToPixelFrame()
    {
        int scaledHeight = ffmpeg.sws_scale(
            _scaleContext,
            _decodedFrame->data,
            _decodedFrame->linesize,
            0,
            _codecContext->height,
            _scaledData,
            _scaledLineSizes);
        ValidateScaledBufferGuard();

        if (scaledHeight <= 0)
        {
            throw new InvalidOperationException($"FFmpeg failed to scale a movie frame for {FilePath}.");
        }

        int sourceStride = _scaledLineSizes[0];
        int absoluteSourceStride = Math.Abs(sourceStride);
        int rowBytes = _width * 4;
        if (absoluteSourceStride < rowBytes)
        {
            throw new InvalidOperationException($"FFmpeg returned an unexpected movie frame stride for {FilePath}.");
        }

        int destinationStride = rowBytes;
        MoviePixelFrame frame = _currentPixelFrame is { Width: var width, Height: var height, Stride: var stride } &&
            width == _width &&
            height == _height &&
            stride == destinationStride
                ? _currentPixelFrame
                : new MoviePixelFrame(new byte[destinationStride * _height], _width, _height, destinationStride);

        fixed (byte* destinationFixed = frame.Pixels)
        {
            byte* sourceBase = _scaledData[0];
            if (sourceStride < 0)
            {
                sourceBase += (_height - 1) * absoluteSourceStride;
            }

            for (int row = 0; row < _height; row++)
            {
                byte* sourceRow = sourceStride >= 0
                    ? sourceBase + row * absoluteSourceStride
                    : sourceBase - row * absoluteSourceStride;
                byte* destinationRow = destinationFixed + row * destinationStride;
                Buffer.MemoryCopy(sourceRow, destinationRow, destinationStride, rowBytes);
            }
        }

        return frame;
    }

    private void WarnIfNoFrameAvailable(double requestedSeconds, string reason)
    {
        if (_currentPixelFrame is not null)
        {
            return;
        }

        long now = Environment.TickCount64;
        if (now < _nextNoFrameWarnTick)
        {
            return;
        }

        _nextNoFrameWarnTick = now + 5000L;
        MovieFrameSourceDiagnostics.Warn($"FFmpeg has no frame available ({reason}) for {FilePath}. {BuildDiagnostics(requestedSeconds)}");
    }

    private void LogDecodeHeartbeat(double requestedSeconds, int decodedFramesInCall, long elapsedMilliseconds, bool reachedTargetFrame)
    {
        long now = Environment.TickCount64;
        if (now < _nextDecodeHeartbeatTick)
        {
            return;
        }

        _nextDecodeHeartbeatTick = now + 30000L;
        MovieFrameSourceDiagnostics.Info(
            $"FFmpeg decode heartbeat: {(reachedTargetFrame ? "ready" : "budget")} " +
            $"callFrames={decodedFramesInCall} elapsed={elapsedMilliseconds}ms {BuildDiagnostics(requestedSeconds)}");
    }

    private string BuildDiagnostics(double requestedSeconds)
    {
        return
            $"path={FilePath}, requested={requestedSeconds:0.000}s, current={_currentFrameSeconds:0.000}s, " +
            $"duration={_durationSeconds:0.000}s, decoder={_decoderName}, size={_width}x{_height}, " +
            $"decodeCalls={_decodeCalls}, decodedFrames={_decodedFramesTotal}, fallbackFrames={_fallbackFrameIndex}, " +
            $"gc0={GC.CollectionCount(0)} gc1={GC.CollectionCount(1)} gc2={GC.CollectionCount(2)}";
    }

    private static double GetNominalFramesPerSecond(AVStream* stream)
    {
        AVRational averageFrameRate = stream->avg_frame_rate;
        if (averageFrameRate.num > 0 && averageFrameRate.den > 0)
        {
            return ffmpeg.av_q2d(averageFrameRate);
        }

        AVRational realFrameRate = stream->r_frame_rate;
        if (realFrameRate.num > 0 && realFrameRate.den > 0)
        {
            return ffmpeg.av_q2d(realFrameRate);
        }

        return 30d;
    }

    private static double GetDurationSeconds(AVFormatContext* formatContext, AVStream* stream, int streamIndex)
    {
        if (stream->duration > 0L)
        {
            return stream->duration * ffmpeg.av_q2d(stream->time_base);
        }

        if (stream->nb_frames > 0L)
        {
            double nominalFramesPerSecond = GetNominalFramesPerSecond(stream);
            if (nominalFramesPerSecond > 0d)
            {
                return stream->nb_frames / nominalFramesPerSecond;
            }
        }

        if (formatContext->duration > 0L)
        {
            return formatContext->duration / (double)ffmpeg.AV_TIME_BASE;
        }

        MovieFrameSourceDiagnostics.Warn($"FFmpeg movie duration is unknown for stream {streamIndex}; loop timing will rely on seek-to-zero.");
        return 0d;
    }

    private static string GetDecoderName(AVCodec* decoder)
    {
        if (decoder == null || decoder->name == null)
        {
            return "decoder";
        }

        string? decoderName = Marshal.PtrToStringAnsi((IntPtr)decoder->name);
        if (string.IsNullOrWhiteSpace(decoderName))
        {
            return "decoder";
        }

        return decoderName;
    }

    private static void ThrowOnError(int errorCode, string context)
    {
        if (errorCode >= 0)
        {
            return;
        }

        string detail = GetErrorString(errorCode);
        throw new InvalidOperationException($"{context} {detail}");
    }

    private static byte* AllocateScaledBuffer(
        string filePath,
        int width,
        int height,
        ref byte_ptrArray4 scaledData,
        ref int_array4 scaledLineSizes,
        out int scaledBufferSize)
    {
        scaledBufferSize = ffmpeg.av_image_get_buffer_size(OutputPixelFormat, width, height, ScaledBufferAlignment);
        ThrowOnError(scaledBufferSize, $"Failed to measure the converted movie frame buffer for {filePath}.");

        byte* scaledBuffer = (byte*)ffmpeg.av_mallocz(
            checked((ulong)scaledBufferSize + ScaledBufferSupportedPaddingBytes + ScaledBufferGuardBytes));
        if (scaledBuffer == null)
        {
            throw new InvalidOperationException($"Failed to allocate the converted movie frame buffer for {filePath}.");
        }

        try
        {
            InitializeScaledBufferGuard(scaledBuffer, scaledBufferSize);
            int fillResult = ffmpeg.av_image_fill_arrays(
                ref scaledData,
                ref scaledLineSizes,
                scaledBuffer,
                OutputPixelFormat,
                width,
                height,
                ScaledBufferAlignment);
            ThrowOnError(fillResult, $"Failed to initialize the converted movie frame buffer for {filePath}.");
            return scaledBuffer;
        }
        catch
        {
            ffmpeg.av_free(scaledBuffer);
            throw;
        }
    }

    private static void InitializeScaledBufferGuard(byte* scaledBuffer, int scaledBufferSize)
    {
        byte* guardStart = scaledBuffer + scaledBufferSize + ScaledBufferSupportedPaddingBytes;
        for (int index = 0; index < ScaledBufferGuardBytes; index++)
        {
            guardStart[index] = ScaledBufferGuardValue;
        }
    }

    private void ValidateScaledBufferGuard()
    {
        byte* guardStart = _scaledBuffer + _scaledBufferSize + ScaledBufferSupportedPaddingBytes;
        int firstModifiedIndex = -1;
        int lastModifiedIndex = -1;
        for (int index = 0; index < ScaledBufferGuardBytes; index++)
        {
            if (guardStart[index] != ScaledBufferGuardValue)
            {
                if (firstModifiedIndex < 0)
                {
                    firstModifiedIndex = index;
                }

                lastModifiedIndex = index;
            }
        }

        if (firstModifiedIndex >= 0)
        {
            throw new InvalidOperationException(
                $"FFmpeg scaler wrote beyond the supported output padding for {FilePath} " +
                $"(modified guard span +{ScaledBufferSupportedPaddingBytes + firstModifiedIndex} " +
                $"through +{ScaledBufferSupportedPaddingBytes + lastModifiedIndex} bytes).");
        }
    }

    private static string GetErrorString(int errorCode)
    {
        const int BufferLength = 1024;
        byte* buffer = stackalloc byte[BufferLength];
        int strerrorResult = ffmpeg.av_strerror(errorCode, buffer, BufferLength);
        if (strerrorResult < 0)
        {
            return $"FFmpeg error {errorCode}.";
        }

        string? message = Marshal.PtrToStringAnsi((IntPtr)buffer);
        if (string.IsNullOrWhiteSpace(message))
        {
            return $"FFmpeg error {errorCode}.";
        }

        return message.Trim();
    }

    private static void FreeResources(
        ref AVFormatContext* formatContext,
        ref AVCodecContext* codecContext,
        ref AVFrame* decodedFrame,
        ref AVPacket* packet,
        ref SwsContext* scaleContext,
        ref byte* scaledBuffer)
    {
        if (scaledBuffer != null)
        {
            ffmpeg.av_free(scaledBuffer);
            scaledBuffer = null;
        }

        if (scaleContext != null)
        {
            ffmpeg.sws_freeContext(scaleContext);
            scaleContext = null;
        }

        if (packet != null)
        {
            AVPacket* packetPointer = packet;
            AVPacket** packetPointerAddress = &packetPointer;
            ffmpeg.av_packet_free(packetPointerAddress);
            packet = null;
        }

        if (decodedFrame != null)
        {
            AVFrame* decodedFramePointer = decodedFrame;
            AVFrame** decodedFramePointerAddress = &decodedFramePointer;
            ffmpeg.av_frame_free(decodedFramePointerAddress);
            decodedFrame = null;
        }

        if (codecContext != null)
        {
            AVCodecContext* codecContextPointer = codecContext;
            AVCodecContext** codecContextPointerAddress = &codecContextPointer;
            ffmpeg.avcodec_free_context(codecContextPointerAddress);
            codecContext = null;
        }

        if (formatContext != null)
        {
            AVFormatContext* formatContextPointer = formatContext;
            AVFormatContext** formatContextPointerAddress = &formatContextPointer;
            ffmpeg.avformat_close_input(formatContextPointerAddress);
            formatContext = null;
        }
    }
}
