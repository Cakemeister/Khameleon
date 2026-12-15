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
using Khameleon.Sdl;

namespace Khameleon.SdlMixer;

public static class SdlMixer
{
    private static MixAudioSpec? _currentSpec;
    private static readonly List<MixMusic> ActiveMusic = [];
    private static readonly List<MixChunk> ActiveChunks = [];

    public static int MusicVolume { get; private set; } = 128;

    public static string? MusicCommand
    {
        get; private set;
    }

    public static bool IsOpen => _currentSpec is not null;

    public static MixAudioSpec? QuerySpec() => _currentSpec;

    public static bool OpenAudio(MixAudioSpec spec)
    {
        SdlSystem.InitSubSystem(SdlInitFlags.Audio);
        _currentSpec = spec;
        return true;
    }

    public static void CloseAudio()
    {
        _currentSpec = null;
        SdlSystem.QuitSubSystem(SdlInitFlags.Audio);
    }

    public static void VolumeMusic(int volume)
    {
        MusicVolume = Math.Clamp(volume, 0, 128);
    }

    public static void SetMusicCommand(string? command)
    {
        MusicCommand = command;
    }

    public static MixMusic? LoadMusic(string filePath)
    {
        PruneDisposedHandles();

        if (!File.Exists(filePath))
        {
            return null;
        }

        MixMusic music = new MixMusic(filePath);
        ActiveMusic.Add(music);
        return music;
    }

    public static MixChunk? LoadWave(string filePath)
    {
        PruneDisposedHandles();

        if (!File.Exists(filePath))
        {
            return null;
        }

        MixChunk chunk = new MixChunk(filePath);
        ActiveChunks.Add(chunk);
        return chunk;
    }

    public static bool SupportsMusicFile(string filePath)
        => MixMediaInspector.Inspect(filePath).MediaKind is MixMediaKind.Wave or MixMediaKind.Mp3 or MixMediaKind.Mp4;

    public static MixMediaMetadata Inspect(string filePath)
        => MixMediaInspector.Inspect(filePath);

    public static void HaltMusic()
    {
        PruneDisposedHandles();

        foreach (MixMusic music in ActiveMusic)
        {
            music.Stop();
        }
    }

    public static void HaltChannel(int channel)
    {
        PruneDisposedHandles();

        foreach (MixChunk chunk in ActiveChunks.Where(chunk => chunk.LastChannel == channel))
        {
            chunk.Stop();
        }
    }

    public static byte[] MixNextMusicSamples(int maxBytes)
    {
        PruneDisposedHandles();

        foreach (MixMusic music in ActiveMusic.Where(static music => music.IsPlaying && !music.IsDisposed))
        {
            byte[] bytes = music.GetSamples(maxBytes);
            if (bytes.Length > 0)
            {
                return bytes;
            }
        }

        return [];
    }

    private static void PruneDisposedHandles()
    {
        ActiveMusic.RemoveAll(static music => music.IsDisposed);
        ActiveChunks.RemoveAll(static chunk => chunk.IsDisposed);
    }
}
