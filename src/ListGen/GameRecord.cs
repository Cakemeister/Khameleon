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

using System.Globalization;
using Khameleon.LibCore.Games;

namespace ListGen;

internal sealed class GameRecord(GameEntry entry)
{
    public GameEntry Entry { get; } = entry;

    public string FullDescription { get; set; } = string.Empty;
    public string StrippedDescription { get; set; } = string.Empty;
    public string VersionText { get; set; } = string.Empty;
    public int Priority
    {
        get; set;
    }
    public bool IsBios
    {
        get; set;
    }
    public bool IsDevice
    {
        get; set;
    }
    public bool IsMechanical
    {
        get; set;
    }
    public bool Runnable { get; set; } = true;
    public bool HasSoftwareList
    {
        get; set;
    }
    public bool Incomplete
    {
        get; set;
    }
    public bool NoSoundHardware
    {
        get; set;
    }
    public string Emulation { get; set; } = string.Empty;
    public bool IsClone
    {
        get; set;
    }
    public int AspectX
    {
        get; set;
    }
    public int AspectY
    {
        get; set;
    }
    public int Players
    {
        get; set;
    }
    public int Coins
    {
        get; set;
    }
    public string SourceFile { get; set; } = string.Empty;
    public string RomOf { get; set; } = string.Empty;
    public string CatverCategory { get; set; } = string.Empty;
    public string CatverVerAdded { get; set; } = string.Empty;
    public string NPlayersCategory { get; set; } = string.Empty;
    public string GameplayCategory { get; set; } = string.Empty;
    public string GameplayLayout { get; set; } = string.Empty;
    public int GameplayMnop
    {
        get; set;
    }
    public int GameplayNosp
    {
        get; set;
    }
    public string Refresh { get; set; } = string.Empty;
    public string Channels { get; set; } = string.Empty;
    public string Service { get; set; } = string.Empty;
    public string Tilt { get; set; } = string.Empty;
    public string GameDataWorking { get; set; } = string.Empty;
    public string GameDataCorrectColors { get; set; } = string.Empty;
    public string GameDataSound { get; set; } = string.Empty;
    public string GameDataFlipScreen { get; set; } = string.Empty;
    public int MovieLoops
    {
        get; set;
    }
    public int MovieStartFrame
    {
        get; set;
    }
    public int MovieEndFrame
    {
        get; set;
    }
    public bool HasChd
    {
        get; set;
    }
    public bool IsInControlsDat
    {
        get; set;
    }
    public bool ParentInControlsDat
    {
        get; set;
    }
    public string SaveState { get; set; } = string.Empty;
    public string YearText { get; set; } = string.Empty;

    public string GetField(string name)
    {
        return name.ToLowerInvariant() switch
        {
            "romname" => Entry.GameName,
            "full_desc" => FullDescription,
            "stripped_desc" => StrippedDescription,
            "is_bios" => BoolToInt(IsBios),
            "is_device" => BoolToInt(IsDevice),
            "is_mechanical" => BoolToInt(IsMechanical),
            "runnable" => BoolToInt(Runnable),
            "has_softwarelist" => BoolToInt(HasSoftwareList),
            "incomplete" => BoolToInt(Incomplete),
            "no_sound_hardware" => BoolToInt(NoSoundHardware),
            "emulation" => Emulation,
            "year" => YearText,
            "manufacturer" => Entry.Manufacturer,
            "screen" => Entry.ScreenType,
            "orientation" => Entry.Orientation,
            "color" => Entry.ColorStatus,
            "status" => Entry.DriverStatus,
            "sound" => Entry.SoundStatus,
            "width" => Entry.XSize.ToString(CultureInfo.InvariantCulture),
            "height" => Entry.YSize.ToString(CultureInfo.InvariantCulture),
            "isclone" => BoolToInt(IsClone),
            "aspectx" => AspectX.ToString(CultureInfo.InvariantCulture),
            "aspecty" => AspectY.ToString(CultureInfo.InvariantCulture),
            "players" => Players.ToString(CultureInfo.InvariantCulture),
            "buttons" => Entry.ButtonCount.ToString(CultureInfo.InvariantCulture),
            "coins" => Coins.ToString(CultureInfo.InvariantCulture),
            "sourcefile" => SourceFile,
            "cloneof" => Entry.CloneOf,
            "romof" => RomOf,
            "catver_category" => CatverCategory,
            "catver_veradded" => CatverVerAdded,
            "nplayers_category" => NPlayersCategory,
            "gameplay_category" => GameplayCategory,
            "gameplay_layout" => GameplayLayout,
            "gameplay_mnop" => GameplayMnop.ToString(CultureInfo.InvariantCulture),
            "gameplay_nosp" => GameplayNosp.ToString(CultureInfo.InvariantCulture),
            "refresh" => Refresh,
            "channels" => Channels,
            "service" => Service,
            "tilt" => Tilt,
            "gamedata_working" or "gamelist_working" => GameDataWorking,
            "gamedata_correct_colors" or "gamelist_correct_colors" => GameDataCorrectColors,
            "gamedata_sound" or "gamelist_sound" => GameDataSound,
            "gamedata_flip_screen" or "gamelist_screen_flip" => GameDataFlipScreen,
            "movieloops" => MovieLoops.ToString(CultureInfo.InvariantCulture),
            "moviestartframe" => MovieStartFrame.ToString(CultureInfo.InvariantCulture),
            "movieendframe" => MovieEndFrame.ToString(CultureInfo.InvariantCulture),
            "has_chd" => BoolToInt(HasChd),
            "is_in_controls_dat" => BoolToInt(IsInControlsDat),
            "parent_in_controls_dat" => BoolToInt(ParentInControlsDat),
            "savestate" => SaveState,
            "control_count" => Entry.Controls.Count.ToString(CultureInfo.InvariantCulture),
            "control" => GetControl(0),
            "control2" => GetControl(1),
            "control3" => GetControl(2),
            "control4" => GetControl(3),
            "filler" => "0",
            _ => string.Empty
        };
    }

    public string ToIntermediateLine()
    {
        string[] fields =
        [
            Entry.GameName,
            FullDescription,
            StrippedDescription,
            BoolToInt(IsBios),
            YearText,
            Entry.Manufacturer,
            Entry.ScreenType,
            Entry.Orientation,
            Entry.ColorStatus,
            Entry.DriverStatus,
            Entry.SoundStatus,
            Entry.XSize.ToString(CultureInfo.InvariantCulture),
            Entry.YSize.ToString(CultureInfo.InvariantCulture),
            BoolToInt(IsClone),
            AspectX.ToString(CultureInfo.InvariantCulture),
            AspectY.ToString(CultureInfo.InvariantCulture),
            Players.ToString(CultureInfo.InvariantCulture),
            Entry.ButtonCount.ToString(CultureInfo.InvariantCulture),
            Coins.ToString(CultureInfo.InvariantCulture),
            SourceFile,
            Entry.CloneOf,
            RomOf,
            CatverCategory,
            CatverVerAdded,
            NPlayersCategory,
            GameplayCategory,
            GameplayLayout,
            GameplayMnop.ToString(CultureInfo.InvariantCulture),
            GameplayNosp.ToString(CultureInfo.InvariantCulture),
            Refresh,
            Channels,
            Service,
            Tilt,
            GameDataWorking,
            GameDataCorrectColors,
            GameDataSound,
            GameDataFlipScreen,
            MovieLoops.ToString(CultureInfo.InvariantCulture),
            MovieStartFrame.ToString(CultureInfo.InvariantCulture),
            MovieEndFrame.ToString(CultureInfo.InvariantCulture),
            BoolToInt(HasChd),
            BoolToInt(IsInControlsDat),
            BoolToInt(ParentInControlsDat),
            SaveState,
            Entry.Controls.Count.ToString(CultureInfo.InvariantCulture),
            GetControl(0),
            GetControl(1),
            GetControl(2),
            GetControl(3),
            "0",
            BoolToInt(IsDevice),
            BoolToInt(IsMechanical),
            BoolToInt(Runnable),
            BoolToInt(HasSoftwareList),
            BoolToInt(Incomplete),
            BoolToInt(NoSoundHardware),
            Emulation
        ];

        return string.Join('|', fields.Select(SanitizeField)) + "|";
    }

    private static string BoolToInt(bool value)
        => value ? "1" : "0";

    private string GetControl(int index)
        => index >= 0 && index < Entry.Controls.Count ? Entry.Controls[index] : string.Empty;

    private static string SanitizeField(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value
            .Replace('|', '/')
            .Replace("\r", string.Empty, StringComparison.Ordinal)
            .Replace("\n", string.Empty, StringComparison.Ordinal);
    }
}
