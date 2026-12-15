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

using System.Text;

namespace Khameleon.Common.Diagnostics;

public sealed class KhameleonLogger : IKhameleonLogger
{
    private readonly string _logFilePath;
    private readonly object _sync = new();
    private long _lastFlushTick;
    private long _lastInfoMessageTick;
    private string _lastInfoMessage = string.Empty;
    private int _suppressedDuplicateInfoCount;
    private const int InfoFlushIntervalMs = 250;
    private const int DuplicateInfoSuppressionWindowMs = 750;
    private const int MaxPendingLines = 1000;

    // Null until SetLevel runs: the Log level lives in the config file, which is read after the logger is
    // created, so startup lines are held until the level is known. Never set means never written.
    private int? _level;
    private readonly List<string> _pendingLines = new();

    public KhameleonLogger(string logFilePath)
    {
        _logFilePath = Path.GetFullPath(logFilePath);
        _lastFlushTick = Environment.TickCount64;
    }

    public void SetLevel(int level)
    {
        lock (_sync)
        {
            _level = Math.Max(0, level);
            if (_level > 0)
            {
                foreach (string line in _pendingLines)
                {
                    AppendLineUnsafe(line);
                }
            }

            _pendingLines.Clear();
        }
    }

    public void Info(string message) => Write("INFO", message);

    public void Warn(string message) => Write("WARN", message);

    public void Error(string message) => Write("ERROR", message);

    public void LogException(string message) => Write("EXCEPTION", message);

    public void Fatal(string message)
    {
        string line = $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss} [FATAL] {message}";
        lock (_sync)
        {
            int? configuredLevel = _level;
            _level = Math.Max(1, configuredLevel ?? 0);
            try
            {
                if (configuredLevel is null)
                {
                    // The config was never read, so write what startup logged so far for context.
                    foreach (string pending in _pendingLines)
                    {
                        AppendLineUnsafe(pending);
                    }

                    _pendingLines.Clear();
                }

                AppendLineUnsafe(line);
            }
            catch (Exception)
            {
                // Nowhere left to report a failure to write the log; the caller still shows the error.
            }
            finally
            {
                _level = configuredLevel;
            }
        }
    }

    private void Write(string level, string message)
    {
        string line = $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss} [{level}] {message}";
        lock (_sync)
        {
            long nowTick = Environment.TickCount64;
            bool isInfo = string.Equals(level, "INFO", StringComparison.Ordinal);
            if (isInfo &&
                string.Equals(message, _lastInfoMessage, StringComparison.Ordinal) &&
                nowTick - _lastInfoMessageTick <= DuplicateInfoSuppressionWindowMs)
            {
                _suppressedDuplicateInfoCount++;
                return;
            }

            FlushSuppressedDuplicateInfoMessagesUnsafe();
            AppendLineUnsafe(line);
            if (isInfo)
            {
                _lastInfoMessage = message;
                _lastInfoMessageTick = nowTick;
            }

            bool flushImmediately = !isInfo;
            if (flushImmediately || nowTick - _lastFlushTick >= InfoFlushIntervalMs)
            {
                _lastFlushTick = nowTick;
            }
        }
    }

    private void FlushSuppressedDuplicateInfoMessagesUnsafe()
    {
        if (_suppressedDuplicateInfoCount <= 0 || string.IsNullOrWhiteSpace(_lastInfoMessage))
        {
            return;
        }

        string summary = $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss} [INFO] Suppressed {_suppressedDuplicateInfoCount} duplicate INFO messages: {_lastInfoMessage}";
        AppendLineUnsafe(summary);
        _suppressedDuplicateInfoCount = 0;
    }

    private void AppendLineUnsafe(string line)
    {
        if (_level is null)
        {
            if (_pendingLines.Count < MaxPendingLines)
            {
                _pendingLines.Add(line);
            }

            return;
        }

        if (_level == 0)
        {
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(_logFilePath) ?? ".");
        byte[] bytes = Encoding.UTF8.GetBytes(line + Environment.NewLine);
        const int maxAttempts = 4;
        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                using FileStream stream = new(
                    _logFilePath,
                    FileMode.Append,
                    FileAccess.Write,
                    FileShare.ReadWrite,
                    bufferSize: bytes.Length,
                    FileOptions.SequentialScan);
                stream.Write(bytes, 0, bytes.Length);
                return;
            }
            catch (IOException) when (attempt < maxAttempts)
            {
                Thread.Sleep(10 * attempt);
            }
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            FlushSuppressedDuplicateInfoMessagesUnsafe();
        }
    }
}
