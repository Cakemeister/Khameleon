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

using System.Collections.Generic;
using System.IO;
using System.Xml.Linq;
using Khameleon.Common.Diagnostics;
using Khameleon.Common.Runtime.Interfaces;
using Khameleon.LibCore.Configuration;
using Khameleon.LibCore.Input;
using Khameleon.LibCore.Sound;
using Khameleon.Sdl;
using Khameleon.SdlMixer;
using SDL3;
using Khameleon.LibCore.IO;

namespace Khameleon.Backend.Sdl;

public sealed class SdlAudioBackend : IAudioBackend, IAudioEventSink
{
    private bool _started;
    private string _appRoot = Directory.GetCurrentDirectory();
    private SoundMap _soundMap = new();
    private readonly SdlWaveAudioBridge _outputBridge = new();
    private string? _selectedSoundMapPath;
    private readonly List<string> _playlistTracks = [];
    private readonly Dictionary<string, IntPtr> _backgroundAudioCache = new(StringComparer.OrdinalIgnoreCase);
    private IntPtr _mixer = IntPtr.Zero;
    private IntPtr _backgroundTrack = IntPtr.Zero;
    private int _backgroundTrackIndex = -1;
    private bool _muteAllSound;

    public string BackendName => "SDLAudio";

    public void Startup(Params libcoreParams, IKhameleonLogger logger)
    {
        if (_started)
        {
            return;
        }

        _muteAllSound = libcoreParams.MuteAllSound;
        if (_muteAllSound)
        {
            logger.Info("SDL audio backend muted by Mute All Sound.");
            _started = true;
            return;
        }

        logger.Info("SDL audio backend selected to match khameleon.mak and sound_sdl.cpp.");
        SdlSystem.InitSubSystem(SdlInitFlags.Audio);
        LogAudioOutput(logger);
        _appRoot = Directory.GetCurrentDirectory();

        if (!Mixer.Init())
        {
            logger.Warn($"SDL mixer initialization failed: {SDL.GetError()}");
        }
        else
        {
            _mixer = Mixer.CreateMixerDevice(SDL.AudioDeviceDefaultPlayback, IntPtr.Zero);
            if (_mixer == IntPtr.Zero)
            {
                logger.Warn($"SDL mixer could not open default playback device: {SDL.GetError()}");
            }
            else
            {
                _outputBridge.SetMixerHandle(_mixer);
                _ = Mixer.SetMixerGain(_mixer, 1.0f);

                int decoderCount = Mixer.GetNumAudioDecoders();
                logger.Info($"SDL mixer initialized with {decoderCount} audio decoder(s)");
                for (int i = 0; i < decoderCount; i++)
                {
                    string? decoderName = Mixer.GetAudioDecoder(i);
                    if (!string.IsNullOrWhiteSpace(decoderName))
                    {
                        logger.Info($"SDL mixer decoder: {decoderName}");
                    }
                }
            }
        }

        LoadSoundMap(libcoreParams, logger);
        LoadBackgroundPlaylist(logger);
        TryStartBackgroundMusic(logger);
        LogConfiguredMedia(libcoreParams, logger);
        _started = true;

        SoundMapEntry? startupEntry = _soundMap.FindEntry(EventCode.StartFrontend);
        if (startupEntry is not null && startupEntry.SoundFiles.Count > 0)
        {
            string startupFile = ResolvePath(startupEntry.SoundFiles[0]);
            _outputBridge.PlayTrackedWave(startupFile, logger.Info, logger.Warn);
        }
    }

    public void ReloadSkinAudio(Params libcoreParams, IKhameleonLogger logger)
    {
        if (!_started || _muteAllSound)
        {
            return;
        }

        _outputBridge.StopTrackedAudio();
        StopAndDisposeBackgroundMusic();
        DisposeBackgroundResources();
        LoadSoundMap(libcoreParams, logger);
        LoadBackgroundPlaylist(logger);
        TryStartBackgroundMusic(logger);
        PlaySkinIntroSound(logger);
    }

    public void Update(IKhameleonLogger logger)
    {
        if (!_started || _muteAllSound)
        {
            return;
        }

        if (_playlistTracks.Count > 0)
        {
            EnsureBackgroundMusicPlaying(logger);
        }
    }

    public void Pause(IKhameleonLogger logger)
    {
        if (_started && !_muteAllSound)
        {
            if (_mixer != IntPtr.Zero)
            {
                _ = Mixer.PauseAllTracks(_mixer);
            }

            logger.Info("SDL audio backend paused");
        }
    }

    public void Resume(IKhameleonLogger logger)
    {
        if (_started && !_muteAllSound)
        {
            if (_mixer != IntPtr.Zero)
            {
                _ = Mixer.ResumeAllTracks(_mixer);
            }

            logger.Info("SDL audio backend resumed");
        }
    }

    public void Shutdown(IKhameleonLogger logger)
    {
        if (_started)
        {
            if (_muteAllSound)
            {
                logger.Info("SDL audio backend stopped while muted");
                _started = false;
                return;
            }

            StopAndDisposeBackgroundMusic();
            DisposeBackgroundResources();
            _outputBridge.Dispose();
            if (_mixer != IntPtr.Zero)
            {
                Mixer.DestroyMixer(_mixer);
                _mixer = IntPtr.Zero;
            }

            Mixer.Quit();
            logger.Info("SDL audio backend stopped");
            _started = false;
        }
    }

    public void OnFrontendEvent(EventCode eventCode, IKhameleonLogger logger)
    {
        if (!_started || _muteAllSound || eventCode == EventCode.Unknown)
        {
            return;
        }

        if (eventCode == EventCode.NextSong)
        {
            StepBackgroundMusic(+1, logger);
        }
        else if (eventCode == EventCode.PrevSong)
        {
            StepBackgroundMusic(-1, logger);
        }

        SoundMapEntry? entry = _soundMap.FindEntry(eventCode);
        if (entry is null || entry.SoundFiles.Count == 0)
        {
            return;
        }

        string selectedFile = entry.SoundFiles[0];
        string resolvedPath = ResolvePath(selectedFile);
        if (eventCode == EventCode.StartFrontend)
        {
            _outputBridge.PlayTrackedWave(resolvedPath, logger.Info, logger.Warn);
            return;
        }

        _outputBridge.PlayWave(resolvedPath, logger.Info, logger.Warn);
    }

    private void PlaySkinIntroSound(IKhameleonLogger logger)
    {
        SoundMapEntry? startupEntry = _soundMap.FindEntry(EventCode.StartFrontend);
        if (startupEntry is null || startupEntry.SoundFiles.Count == 0)
        {
            return;
        }

        string startupFile = ResolvePath(startupEntry.SoundFiles[0]);
        _outputBridge.PlayTrackedWave(startupFile, logger.Info, logger.Warn);
    }

    private static void LogConfiguredMedia(Params libcoreParams, IKhameleonLogger logger)
    {
        LogMediaFile("Intro", libcoreParams.IntroVideoFilename, logger);
        LogMediaFile("Exit", libcoreParams.ExitVideoFilename, logger);
        LogMediaFile("Launch", libcoreParams.LaunchVideoFilename, logger);
    }

    private static void LogMediaFile(string label, string filePath, IKhameleonLogger logger)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return;
        }

        string resolvedPath = Path.IsPathRooted(filePath)
            ? filePath
            : Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), filePath));

        if (!File.Exists(resolvedPath))
        {
            logger.Warn($"{label} media file not found: {resolvedPath}");
            return;
        }

        MixMediaMetadata metadata = SdlMixer.SdlMixer.Inspect(resolvedPath);
        logger.Info(
            $"{label} media detected: kind={metadata.MediaKind}, codec={metadata.CodecName}, duration={(metadata.Duration?.ToString() ?? "<unknown>")}, file={resolvedPath}");

        logger.Info($"{label} media is available for the managed playback path.");
    }

    // Which audio system SDL picked (wasapi, coreaudio, pipewire, pulseaudio, alsa, ...) and the outputs it sees, so a
    // silent machine's log shows whether audio started and where it is playing.
    private static void LogAudioOutput(IKhameleonLogger logger)
    {
        string? driver = SDL.GetCurrentAudioDriver();
        if (string.IsNullOrWhiteSpace(driver))
        {
            logger.Warn($"SDL audio did not start: {SDL.GetError()}");
            return;
        }

        uint[]? devices = SDL.GetAudioPlaybackDevices(out int deviceCount);
        List<string> names = [];
        for (int i = 0; devices is not null && i < Math.Min(deviceCount, devices.Length); i++)
        {
            names.Add(SDL.GetAudioDeviceName(devices[i]) ?? $"device {devices[i]}");
        }

        logger.Info($"SDL audio driver={driver}, playback devices ({names.Count}): {(names.Count == 0 ? "none" : string.Join("; ", names))}");
    }

    private void LoadSoundMap(Params libcoreParams, IKhameleonLogger logger)
    {
        string? configuredSoundMapPath = ResolveConfiguredSoundMapPath(libcoreParams);
        if (string.IsNullOrWhiteSpace(configuredSoundMapPath) || !File.Exists(configuredSoundMapPath))
        {
            _soundMap = new SoundMap();
            _selectedSoundMapPath = null;
            logger.Info("No sound map was configured by the current skin, so foreground event sounds are disabled.");
            return;
        }

        _soundMap = SoundMapLoader.Load(configuredSoundMapPath);
        _selectedSoundMapPath = configuredSoundMapPath;
        logger.Info($"Loaded sound map {_selectedSoundMapPath} with {_soundMap.Entries.Count} event entries");
    }

    private void LoadBackgroundPlaylist(IKhameleonLogger logger)
    {
        _playlistTracks.Clear();
        _backgroundTrackIndex = -1;
        StopAndDisposeBackgroundMusic();

        if (!_soundMap.PlayBackgroundMusic)
        {
            logger.Info("Background music is disabled in sound map.");
            return;
        }

        if (string.IsNullOrWhiteSpace(_soundMap.PlaylistFileName))
        {
            logger.Warn("Background music is enabled, but no playlist file is configured.");
            return;
        }

        string playlistPath = ResolvePath(_soundMap.PlaylistFileName);
        if (!File.Exists(playlistPath))
        {
            logger.Warn($"Background music playlist file not found: {playlistPath}");
            return;
        }

        foreach (string playlistEntry in ReadPlaylistEntries(playlistPath))
        {
            string candidate = ResolvePath(playlistEntry);
            if (!File.Exists(candidate))
            {
                logger.Warn($"Background music track not found: {candidate}");
                continue;
            }

            _playlistTracks.Add(candidate);
        }

        if (_playlistTracks.Count == 0)
        {
            logger.Warn($"No playable background tracks were found in playlist {playlistPath}");
            return;
        }

        logger.Info($"Background playlist loaded with {_playlistTracks.Count} playable track(s): {playlistPath}");
    }

    private void TryStartBackgroundMusic(IKhameleonLogger logger)
    {
        if (!_soundMap.PlayBackgroundMusic || _playlistTracks.Count == 0)
        {
            return;
        }

        int startIndex = _soundMap.RandomizeMusic && _playlistTracks.Count > 1
            ? Random.Shared.Next(_playlistTracks.Count)
            : 0;

        PlayBackgroundTrack(startIndex, logger);
    }

    private void EnsureBackgroundMusicPlaying(IKhameleonLogger logger)
    {
        if (!_soundMap.PlayBackgroundMusic || _playlistTracks.Count == 0)
        {
            StopAndDisposeBackgroundMusic();
            return;
        }

        if (_backgroundTrack == IntPtr.Zero || !Mixer.TrackPlaying(_backgroundTrack))
        {
            int index = _backgroundTrackIndex >= 0 ? _backgroundTrackIndex : 0;
            PlayBackgroundTrack(index, logger);
        }
    }

    private void StepBackgroundMusic(int delta, IKhameleonLogger logger)
    {
        if (_playlistTracks.Count == 0)
        {
            return;
        }

        int baseIndex = _backgroundTrackIndex >= 0 ? _backgroundTrackIndex : 0;
        int nextIndex = WrapPlaylistIndex(baseIndex + delta);
        PlayBackgroundTrack(nextIndex, logger);
    }

    private void PlayBackgroundTrack(int index, IKhameleonLogger logger)
    {
        if (_playlistTracks.Count == 0)
        {
            StopAndDisposeBackgroundMusic();
            return;
        }

        if (_mixer == IntPtr.Zero)
        {
            logger.Warn("SDL mixer is not initialized, cannot start background music.");
            return;
        }

        int clampedIndex = WrapPlaylistIndex(index);
        string trackPath = _playlistTracks[clampedIndex];

        if (!File.Exists(trackPath))
        {
            logger.Warn($"Background music track not found: {trackPath}");
            StopAndDisposeBackgroundMusic();
            return;
        }

        if (_backgroundTrack == IntPtr.Zero)
        {
            _backgroundTrack = Mixer.CreateTrack(_mixer);
            if (_backgroundTrack == IntPtr.Zero)
            {
                logger.Warn($"SDL mixer failed to create background track: {SDL.GetError()}");
                return;
            }
        }

        IntPtr audioHandle = LoadBackgroundAudio(trackPath, logger);
        if (audioHandle == IntPtr.Zero)
        {
            return;
        }

        if (!Mixer.SetTrackAudio(_backgroundTrack, audioHandle))
        {
            logger.Warn($"SDL mixer failed to assign background track audio {trackPath}: {SDL.GetError()}");
            return;
        }

        if (!Mixer.PlayTrack(_backgroundTrack, 0))
        {
            logger.Warn($"SDL mixer failed to play background track {trackPath}: {SDL.GetError()}");
            return;
        }

        if (!Mixer.SetTrackLoops(_backgroundTrack, -1))
        {
            logger.Warn($"SDL mixer could not set looping on background track {trackPath}: {SDL.GetError()}");
        }

        _backgroundTrackIndex = clampedIndex;
        logger.Info($"Playing background music via SDL mixer {trackPath}");
    }

    private void StopAndDisposeBackgroundMusic()
    {
        if (_backgroundTrack != IntPtr.Zero)
        {
            _ = Mixer.StopTrack(_backgroundTrack, 0);
        }
    }

    private IntPtr LoadBackgroundAudio(string trackPath, IKhameleonLogger logger)
    {
        if (_backgroundAudioCache.TryGetValue(trackPath, out IntPtr cachedAudio) && cachedAudio != IntPtr.Zero)
        {
            return cachedAudio;
        }

        IntPtr audioHandle = Mixer.LoadAudio(_mixer, trackPath, predecode: false);
        if (audioHandle == IntPtr.Zero)
        {
            logger.Warn($"SDL mixer failed to load background music {trackPath}: {SDL.GetError()}");
            return IntPtr.Zero;
        }

        _backgroundAudioCache[trackPath] = audioHandle;
        return audioHandle;
    }

    private void DisposeBackgroundResources()
    {
        if (_backgroundTrack != IntPtr.Zero)
        {
            _ = Mixer.StopTrack(_backgroundTrack, 0);
            Mixer.DestroyTrack(_backgroundTrack);
            _backgroundTrack = IntPtr.Zero;
        }

        if (_backgroundAudioCache.Count > 0)
        {
            foreach (IntPtr audioHandle in _backgroundAudioCache.Values)
            {
                if (audioHandle != IntPtr.Zero)
                {
                    Mixer.DestroyAudio(audioHandle);
                }
            }

            _backgroundAudioCache.Clear();
        }
    }

    private int WrapPlaylistIndex(int index)
    {
        int count = _playlistTracks.Count;
        if (count == 0)
        {
            return -1;
        }

        int wrapped = index % count;
        return wrapped < 0 ? wrapped + count : wrapped;
    }

    private static IEnumerable<string> ReadPlaylistEntries(string playlistPath)
    {
        if (!File.Exists(playlistPath))
        {
            yield break;
        }

        foreach (string rawLine in File.ReadLines(playlistPath))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#') || line.StartsWith(';'))
            {
                continue;
            }

            yield return line;
        }
    }

    private string? ResolveConfiguredSoundMapPath(Params libcoreParams)
    {
        if (!CaseInsensitivePath.TryResolveFile(Path.Combine(_appRoot, "skins", libcoreParams.SkinFile), out string skinPath))
        {
            return null;
        }

        try
        {
            XDocument document = XDocument.Load(skinPath, LoadOptions.PreserveWhitespace);
            string? soundMapFile = document.Root?.Element("SoundMapFile")?.Value?.Trim();
            if (string.IsNullOrWhiteSpace(soundMapFile))
            {
                return null;
            }

            return ResolvePath(Path.Combine("soundmaps", soundMapFile));
        }
        catch
        {
            return null;
        }
    }

    // A path from a sound map or playlist, as it exists on disk: '\' separators and letter case that differs
    // from the file's are accepted on Linux/macOS too. Unchanged (but separator-normalized) if missing.
    private string ResolvePath(string path)
    {
        string normalized = CaseInsensitivePath.NormalizeSeparators(path.Trim());
        string combined = Path.IsPathRooted(normalized)
            ? normalized
            : Path.GetFullPath(Path.Combine(_appRoot, normalized));
        return CaseInsensitivePath.ResolveFileOrOriginal(combined);
    }
}
