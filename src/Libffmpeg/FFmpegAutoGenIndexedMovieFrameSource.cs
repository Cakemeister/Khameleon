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

internal unsafe sealed class FFmpegAutoGenIndexedMovieFrameSource : IIndexedMovieFrameSource
{
    private const int MaxIndexedFrames = 512;
    private const long MaxIndexedFrameBytes = 512L * 1024L * 1024L;
    private const int ScaledBufferAlignment = 16;
    private const int ScaledBufferPaddingBytes = 64;
    private const int ScaledBufferGuardBytes = 256;
    private const byte ScaledBufferGuardValue = 0xA5;
    private const AVPixelFormat OutputPixelFormat = AVPixelFormat.AV_PIX_FMT_BGRA;

    private readonly MoviePixelFrame[] _pixelFrames;
    private readonly double[] _frameStartSeconds;
    private readonly double _durationSeconds;
    private long _frameZeroTick;
    private bool _disposed;

    private FFmpegAutoGenIndexedMovieFrameSource(
        string filePath,
        MoviePixelFrame[] pixelFrames,
        double[] frameStartSeconds,
        double durationSeconds,
        string decoderName,
        int width,
        int height)
    {
        FilePath = filePath;
        _pixelFrames = pixelFrames;
        _frameStartSeconds = frameStartSeconds;
        _durationSeconds = durationSeconds;
        StatusText = $"FFmpeg {decoderName} {width}x{height}, {pixelFrames.Length} frames";
    }

    public string FilePath { get; }

    public bool CanDecode => !_disposed && _pixelFrames.Length > 0;

    public string StatusText { get; }

    public int FrameCount => _pixelFrames.Length;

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
        List<MoviePixelFrame> decodedPixelFrames = new();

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
            List<double> frameStartSeconds = new();
            DecodeAllFrames(
                filePath,
                formatContext,
                codecContext,
                decodedFrame,
                packet,
                scaleContext,
                scaledData,
                scaledLineSizes,
                scaledBuffer,
                scaledBufferSize,
                videoStreamIndex,
                width,
                height,
                stream->time_base,
                nominalFramesPerSecond,
                decodedPixelFrames,
                frameStartSeconds);

            if (decodedPixelFrames.Count == 0)
            {
                return new UnsupportedMovieFrameSource(filePath, $"FFmpeg did not decode any frames from {filePath}.");
            }

            double[] normalizedStartSeconds = NormalizeFrameStartSeconds(frameStartSeconds, nominalFramesPerSecond);
            double normalizedDurationSeconds = NormalizeDurationSeconds(durationSeconds, normalizedStartSeconds, nominalFramesPerSecond);
            MoviePixelFrame[] pixelFrames = decodedPixelFrames.ToArray();
            decodedPixelFrames.Clear();
            MovieFrameSourceDiagnostics.Info(
                $"FFmpeg indexed movie decoded: path={filePath}, frames={pixelFrames.Length}, duration={normalizedDurationSeconds:0.000}s, decoder={decoderName}, size={width}x{height}");

            return new FFmpegAutoGenIndexedMovieFrameSource(
                filePath,
                pixelFrames,
                normalizedStartSeconds,
                normalizedDurationSeconds,
                decoderName,
                width,
                height);
        }
        catch (Exception ex)
        {
            MovieFrameSourceDiagnostics.Warn($"FFmpeg indexed decoder open failed for {filePath}: {ex}");
            return new UnsupportedMovieFrameSource(filePath, ex.Message);
        }
        finally
        {
            FreeResources(ref formatContext, ref codecContext, ref decodedFrame, ref packet, ref scaleContext, ref scaledBuffer);
        }
    }

    public int GetFrameIndex(long nowTicks)
    {
        if (_disposed || _pixelFrames.Length == 0)
        {
            return 0;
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

        int frameIndex = Array.BinarySearch(_frameStartSeconds, requestedSeconds);
        if (frameIndex < 0)
        {
            frameIndex = ~frameIndex - 1;
        }

        return Math.Clamp(frameIndex, 0, _pixelFrames.Length - 1);
    }

    public MoviePixelFrame? GetPixelFrame(long nowTicks)
    {
        if (_disposed || _pixelFrames.Length == 0)
        {
            return null;
        }

        return _pixelFrames[GetFrameIndex(nowTicks)];
    }

    public MoviePixelFrame? GetPixelFrame(int frameIndex)
    {
        if (_disposed || frameIndex < 0 || frameIndex >= _pixelFrames.Length)
        {
            return null;
        }

        return _pixelFrames[frameIndex];
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
    }

    private static void DecodeAllFrames(
        string filePath,
        AVFormatContext* formatContext,
        AVCodecContext* codecContext,
        AVFrame* decodedFrame,
        AVPacket* packet,
        SwsContext* scaleContext,
        byte_ptrArray4 scaledData,
        int_array4 scaledLineSizes,
        byte* scaledBuffer,
        int scaledBufferSize,
        int videoStreamIndex,
        int width,
        int height,
        AVRational timeBase,
        double nominalFramesPerSecond,
        List<MoviePixelFrame> decodedPixelFrames,
        List<double> frameStartSeconds)
    {
        bool flushPacketSent = false;
        long fallbackFrameIndex = 0L;
        long decodedBytes = 0L;

        while (true)
        {
            int receiveResult = ffmpeg.avcodec_receive_frame(codecContext, decodedFrame);
            if (receiveResult == 0)
            {
                double frameSeconds = GetFrameSeconds(decodedFrame, timeBase, nominalFramesPerSecond, ref fallbackFrameIndex);
                MoviePixelFrame pixelFrame = ConvertDecodedFrameToPixelFrame(
                    filePath,
                    codecContext,
                    decodedFrame,
                    scaleContext,
                    scaledData,
                    scaledLineSizes,
                    scaledBuffer,
                    scaledBufferSize,
                    width,
                    height);
                decodedPixelFrames.Add(pixelFrame);
                frameStartSeconds.Add(frameSeconds);
                decodedBytes += (long)width * height * 4L;
                ffmpeg.av_frame_unref(decodedFrame);

                if (decodedPixelFrames.Count > MaxIndexedFrames || decodedBytes > MaxIndexedFrameBytes)
                {
                    throw new InvalidOperationException(
                        $"Animated image {filePath} is too large to cache as indexed FFmpeg frames ({decodedPixelFrames.Count} frames, {decodedBytes / (1024L * 1024L)} MB).");
                }

                continue;
            }

            if (receiveResult == ffmpeg.AVERROR_EOF)
            {
                return;
            }

            if (receiveResult != FFmpegAutoGenIntegration.AvErrorAgain)
            {
                ThrowOnError(receiveResult, $"FFmpeg frame receive failed for {filePath}.");
            }

            int readResult = ffmpeg.av_read_frame(formatContext, packet);
            if (readResult < 0)
            {
                if (flushPacketSent)
                {
                    return;
                }

                int flushResult = ffmpeg.avcodec_send_packet(codecContext, null);
                ThrowOnError(flushResult, $"FFmpeg flush failed for {filePath}.");
                flushPacketSent = true;
                continue;
            }

            try
            {
                if (packet->stream_index != videoStreamIndex)
                {
                    continue;
                }

                int sendResult = ffmpeg.avcodec_send_packet(codecContext, packet);
                ThrowOnError(sendResult, $"FFmpeg packet send failed for {filePath}.");
            }
            finally
            {
                ffmpeg.av_packet_unref(packet);
            }
        }
    }

    private static MoviePixelFrame ConvertDecodedFrameToPixelFrame(
        string filePath,
        AVCodecContext* codecContext,
        AVFrame* decodedFrame,
        SwsContext* scaleContext,
        byte_ptrArray4 scaledData,
        int_array4 scaledLineSizes,
        byte* scaledBuffer,
        int scaledBufferSize,
        int width,
        int height)
    {
        int scaledHeight = ffmpeg.sws_scale(
            scaleContext,
            decodedFrame->data,
            decodedFrame->linesize,
            0,
            codecContext->height,
            scaledData,
            scaledLineSizes);
        ValidateScaledBufferGuard(filePath, scaledBuffer, scaledBufferSize);

        if (scaledHeight <= 0)
        {
            throw new InvalidOperationException($"FFmpeg failed to scale a movie frame for {filePath}.");
        }

        int sourceStride = scaledLineSizes[0];
        int absoluteSourceStride = Math.Abs(sourceStride);
        int rowBytes = width * 4;
        if (absoluteSourceStride < rowBytes)
        {
            throw new InvalidOperationException($"FFmpeg returned an unexpected movie frame stride for {filePath}.");
        }

        int destinationStride = rowBytes;
        MoviePixelFrame frame = new MoviePixelFrame(new byte[destinationStride * height], width, height, destinationStride);
        fixed (byte* destinationFixed = frame.Pixels)
        {
            byte* sourceBase = scaledData[0];
            if (sourceStride < 0)
            {
                sourceBase += (height - 1) * absoluteSourceStride;
            }

            for (int row = 0; row < height; row++)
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

    private static double[] NormalizeFrameStartSeconds(List<double> frameStartSeconds, double nominalFramesPerSecond)
    {
        double frameStepSeconds = GetFrameStepSeconds(nominalFramesPerSecond);
        double firstFrameSeconds = frameStartSeconds.Count > 0 ? Math.Max(0d, frameStartSeconds[0]) : 0d;
        double[] normalized = new double[frameStartSeconds.Count];
        for (int i = 0; i < frameStartSeconds.Count; i++)
        {
            double frameSeconds = Math.Max(0d, frameStartSeconds[i] - firstFrameSeconds);
            if (i > 0 && frameSeconds <= normalized[i - 1])
            {
                frameSeconds = normalized[i - 1] + frameStepSeconds;
            }

            normalized[i] = frameSeconds;
        }

        return normalized;
    }

    private static double NormalizeDurationSeconds(double durationSeconds, double[] frameStartSeconds, double nominalFramesPerSecond)
    {
        if (frameStartSeconds.Length == 0)
        {
            return 0d;
        }

        double frameStepSeconds = GetFrameStepSeconds(nominalFramesPerSecond);
        if (frameStartSeconds.Length > 1)
        {
            frameStepSeconds = Math.Max(frameStepSeconds, frameStartSeconds[^1] - frameStartSeconds[^2]);
        }

        double inferredDurationSeconds = frameStartSeconds[^1] + frameStepSeconds;
        if (durationSeconds > frameStartSeconds[^1])
        {
            return Math.Max(durationSeconds, inferredDurationSeconds);
        }

        return inferredDurationSeconds;
    }

    private static double GetFrameStepSeconds(double nominalFramesPerSecond)
    {
        if (nominalFramesPerSecond > 0d && double.IsFinite(nominalFramesPerSecond))
        {
            return 1d / nominalFramesPerSecond;
        }

        return 1d / 30d;
    }

    private static double GetFrameSeconds(
        AVFrame* frame,
        AVRational timeBase,
        double nominalFramesPerSecond,
        ref long fallbackFrameIndex)
    {
        long bestTimestamp = frame->best_effort_timestamp;
        if (bestTimestamp != ffmpeg.AV_NOPTS_VALUE)
        {
            return bestTimestamp * ffmpeg.av_q2d(timeBase);
        }

        long presentationTimestamp = frame->pts;
        if (presentationTimestamp != ffmpeg.AV_NOPTS_VALUE)
        {
            return presentationTimestamp * ffmpeg.av_q2d(timeBase);
        }

        double frameSeconds = fallbackFrameIndex / nominalFramesPerSecond;
        fallbackFrameIndex++;
        return frameSeconds;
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

        MovieFrameSourceDiagnostics.Warn($"FFmpeg movie duration is unknown for indexed stream {streamIndex}; using decoded frame timing.");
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
            checked((ulong)scaledBufferSize + ScaledBufferPaddingBytes + ScaledBufferGuardBytes));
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
        byte* guardStart = scaledBuffer + scaledBufferSize + ScaledBufferPaddingBytes;
        for (int index = 0; index < ScaledBufferGuardBytes; index++)
        {
            guardStart[index] = ScaledBufferGuardValue;
        }
    }

    private static void ValidateScaledBufferGuard(string filePath, byte* scaledBuffer, int scaledBufferSize)
    {
        byte* guardStart = scaledBuffer + scaledBufferSize + ScaledBufferPaddingBytes;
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
                $"FFmpeg indexed scaler wrote beyond the supported output padding for {filePath} " +
                $"(modified guard span +{ScaledBufferPaddingBytes + firstModifiedIndex} " +
                $"through +{ScaledBufferPaddingBytes + lastModifiedIndex} bytes).");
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
