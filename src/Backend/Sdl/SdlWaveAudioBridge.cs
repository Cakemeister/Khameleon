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

using Khameleon.Common.Runtime.Interfaces;
using SDL3;


namespace Khameleon.Backend.Sdl;


internal sealed class SdlWaveAudioBridge : IAudioOutputBridge
{
    private readonly Dictionary<string, IntPtr> _audioCache = new(StringComparer.OrdinalIgnoreCase);
    private IntPtr _mixer;
    private IntPtr _foregroundAudioTrack;
    private IntPtr _trackedAudioTrack;

    public void SetMixerHandle(IntPtr mixer)
    {
        _mixer = mixer;
    }

    public void PlayWave(string filePath, Action<string> logInfo, Action<string> logWarn)
    {
        if (!File.Exists(filePath))
        {
            logWarn($"Foreground sound file not found: {filePath}");
            return;
        }

        if (!string.Equals(Path.GetExtension(filePath), ".wav", StringComparison.OrdinalIgnoreCase))
        {
            logWarn($"SDL foreground sound playback supports WAV files only: {filePath}");
            return;
        }

        if (_mixer == IntPtr.Zero)
        {
            logWarn($"SDL mixer is not ready, cannot play foreground sound: {filePath}");
            return;
        }

        try
        {
            if (!_audioCache.TryGetValue(filePath, out IntPtr audioHandle) || audioHandle == IntPtr.Zero)
            {
                audioHandle = Mixer.LoadAudio(_mixer, filePath, predecode: true);
                if (audioHandle == IntPtr.Zero)
                {
                    logWarn($"SDL mixer failed to load foreground sound {filePath}: {SDL.GetError()}");
                    return;
                }

                _audioCache[filePath] = audioHandle;
            }

            if (_foregroundAudioTrack == IntPtr.Zero)
            {
                _foregroundAudioTrack = Mixer.CreateTrack(_mixer);
                if (_foregroundAudioTrack == IntPtr.Zero)
                {
                    logWarn($"SDL mixer failed to create foreground sound track: {SDL.GetError()}");
                    return;
                }
            }

            _ = Mixer.StopTrack(_foregroundAudioTrack, 0);
            if (!Mixer.SetTrackAudio(_foregroundAudioTrack, audioHandle))
            {
                logWarn($"SDL mixer failed to assign foreground sound {filePath}: {SDL.GetError()}");
                return;
            }

            if (!Mixer.PlayTrack(_foregroundAudioTrack, 0))
            {
                logWarn($"SDL mixer failed to play foreground sound {filePath}: {SDL.GetError()}");
                return;
            }
            logInfo($"Playing foreground sound via SDL mixer {filePath}");
        }
        catch (Exception ex)
        {
            logWarn($"Failed to play foreground sound {filePath}: {ex.Message}");
        }
    }

    public void PlayTrackedWave(string filePath, Action<string> logInfo, Action<string> logWarn)
    {
        StopTrackedAudio();
        if (!File.Exists(filePath))
        {
            logWarn($"Foreground sound file not found: {filePath}");
            return;
        }

        if (!string.Equals(Path.GetExtension(filePath), ".wav", StringComparison.OrdinalIgnoreCase))
        {
            logWarn($"SDL tracked foreground sound playback supports WAV files only: {filePath}");
            return;
        }

        if (_mixer == IntPtr.Zero)
        {
            logWarn($"SDL mixer is not ready, cannot play foreground sound: {filePath}");
            return;
        }

        try
        {
            if (_trackedAudioTrack == IntPtr.Zero)
            {
                _trackedAudioTrack = Mixer.CreateTrack(_mixer);
                if (_trackedAudioTrack == IntPtr.Zero)
                {
                    logWarn($"SDL mixer failed to create foreground sound track: {SDL.GetError()}");
                    return;
                }
            }

            if (!_audioCache.TryGetValue(filePath, out IntPtr audioHandle) || audioHandle == IntPtr.Zero)
            {
                audioHandle = Mixer.LoadAudio(_mixer, filePath, predecode: true);
                if (audioHandle == IntPtr.Zero)
                {
                    logWarn($"SDL mixer failed to load foreground sound {filePath}: {SDL.GetError()}");
                    return;
                }

                _audioCache[filePath] = audioHandle;
            }

            if (!Mixer.SetTrackAudio(_trackedAudioTrack, audioHandle))
            {
                logWarn($"SDL mixer failed to assign foreground sound {filePath}: {SDL.GetError()}");
                return;
            }

            if (!Mixer.PlayTrack(_trackedAudioTrack, 0))
            {
                logWarn($"SDL mixer failed to play foreground sound {filePath}: {SDL.GetError()}");
                return;
            }

            logInfo($"Playing tracked foreground sound via SDL mixer {filePath}");
        }
        catch (Exception ex)
        {
            logWarn($"Failed to play foreground sound {filePath}: {ex.Message}");
        }
    }

    public void StopTrackedAudio()
    {
        if (_trackedAudioTrack != IntPtr.Zero)
        {
            _ = Mixer.StopTrack(_trackedAudioTrack, 0);
        }
    }

    public void Dispose()
    {
        if (_foregroundAudioTrack != IntPtr.Zero)
        {
            _ = Mixer.StopTrack(_foregroundAudioTrack, 0);
            Mixer.DestroyTrack(_foregroundAudioTrack);
            _foregroundAudioTrack = IntPtr.Zero;
        }

        if (_trackedAudioTrack != IntPtr.Zero)
        {
            _ = Mixer.StopTrack(_trackedAudioTrack, 0);
            Mixer.DestroyTrack(_trackedAudioTrack);
            _trackedAudioTrack = IntPtr.Zero;
        }

        if (_audioCache.Count > 0)
        {
            foreach (IntPtr audioHandle in _audioCache.Values)
            {
                if (audioHandle != IntPtr.Zero)
                {
                    Mixer.DestroyAudio(audioHandle);
                }
            }
        }

        _audioCache.Clear();
        _mixer = IntPtr.Zero;
    }
}
