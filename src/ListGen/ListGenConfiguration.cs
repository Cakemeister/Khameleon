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

using Khameleon.LibCore.Games;

namespace ListGen;

internal sealed class ListGenConfiguration
{
    public bool Debug
    {
        get; set;
    }
    public bool Verbose
    {
        get; set;
    }
    public bool Silent
    {
        get; set;
    }
    public bool WriteLog
    {
        get; set;
    }
    public bool AuditRoms
    {
        get; set;
    }
    public bool Unique
    {
        get; set;
    }
    public bool UseClones
    {
        get; set;
    }
    public bool StripDescription
    {
        get; set;
    }
    public bool ReuseMameData
    {
        get; set;
    }
    public int UsVersionPriority
    {
        get; set;
    }
    public int WorldVersionPriority
    {
        get; set;
    }
    public int JapanVersionPriority
    {
        get; set;
    }
    public int EuroVersionPriority
    {
        get; set;
    }
    public bool ShowUsage
    {
        get; set;
    }
    public bool ShowVersion
    {
        get; set;
    }
    public bool ForceUppercaseRomNames
    {
        get; set;
    }
    public bool ForceLowercaseRomNames
    {
        get; set;
    }
    public bool SkipFinalStep
    {
        get; set;
    }
    public int KonfigParams
    {
        get; set;
    }
    public string MameName { get; set; } = LaunchCommand.DefaultMameExecutable;
    public string MamePath { get; set; } = Path.Combine("..", "mame");
    public string CatVerPath { get; set; } = "data";
    public string ControlsPath { get; set; } = "data";
    public bool MergeDescriptions { get; set; } = true;
    public bool UseCatver
    {
        get; set;
    }
    public bool UseControls
    {
        get; set;
    }
    public bool WorkingArcadeOnly
    {
        get; set;
    }
    public string ArcadeFilterFilename { get; set; } = Path.Combine("filters", "arcade_working.flt");
    public string NPlayersPath { get; set; } = ".";
    public string GameplayPath { get; set; } = ".";
    public string BoundaryPath { get; set; } = ".";
    public string RomPath { get; set; } = Path.Combine("..", "mame", "roms");
    public string RomExtension { get; set; } = ".zip";
    public string InputFilename { get; set; } = "listxml.txt";
    public string OutputFilename { get; set; } = "output.txt";
    public string SecondaryOutput { get; set; } = string.Empty;
    public string FilterFilename { get; set; } = "filter.flt";
    public string BoundaryFilename { get; set; } = "boundary.txt";
    public string FrontendName { get; set; } = "khameleon";
    public string EmulatorName { get; set; } = "MAME";
    public string CategoryName { get; set; } = string.Empty;
    public string CategoryImage { get; set; } = string.Empty;
    public string DatFilename { get; set; } = string.Empty;
    public string XmlFilename { get; set; } = string.Empty;
}
