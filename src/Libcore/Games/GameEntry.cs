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
using Khameleon.LibCore.Serialization;

namespace Khameleon.LibCore.Games;

public sealed class GameEntry
{
    public string GameName = string.Empty;
    public string Description = string.Empty;
    public string EmulatorFilename = string.Empty;
    public string ScreenName = string.Empty;
    public string Manufacturer = string.Empty;
    public string CloneOf = string.Empty;
    public string CategoryInfo = string.Empty;
    public int Year = -1;
    public int Index;
    public string Orientation = string.Empty;
    public string ScreenType = string.Empty;
    public int XSize = -1;
    public int YSize = -1;
    public List<string> Controls = [];
    public int ButtonCount;
    public int NumberOfSimultaneousPlayers = -1;
    public int MaximumNumberOfPlayers = -1;
    public string GamePlay = string.Empty;
    public string ControlLayout = string.Empty;
    public string DriverStatus = string.Empty;
    public string RomParameters = string.Empty;
    public string ColorStatus = string.Empty;
    public string SoundStatus = string.Empty;
    public GameEntry()
    {
    }

    public GameEntry(GameEntry source)
    {
        CopyFrom(source);
    }

    public void CopyFrom(GameEntry source)
    {
        GameName = source.GameName;
        Description = source.Description;
        EmulatorFilename = source.EmulatorFilename;
        ScreenName = source.ScreenName;
        Manufacturer = source.Manufacturer;
        CloneOf = source.CloneOf;
        CategoryInfo = source.CategoryInfo;
        Year = source.Year;
        Index = source.Index;
        Orientation = source.Orientation;
        ScreenType = source.ScreenType;
        XSize = source.XSize;
        YSize = source.YSize;
        Controls.Clear();
        Controls.AddRange(source.Controls);
        ButtonCount = source.ButtonCount;
        NumberOfSimultaneousPlayers = source.NumberOfSimultaneousPlayers;
        MaximumNumberOfPlayers = source.MaximumNumberOfPlayers;
        GamePlay = source.GamePlay;
        ControlLayout = source.ControlLayout;
        DriverStatus = source.DriverStatus;
        RomParameters = source.RomParameters;
        ColorStatus = source.ColorStatus;
        SoundStatus = source.SoundStatus;
    }

    public GameEntry Clone()
    {
        return new GameEntry(this);
    }

    public void Save(XMLFile xmlDocument)
    {
        xmlDocument.SaveXMLString("m_gamename", GameName);
        xmlDocument.SaveXMLString("Emulator", EmulatorFilename);
        xmlDocument.SaveXMLString("m_description", Description);
        xmlDocument.SaveXMLString("m_manufacturer", Manufacturer);
        xmlDocument.SaveXMLString("m_cloneof", CloneOf);
        xmlDocument.SaveXMLString("m_catinfo", CategoryInfo);
        xmlDocument.SaveXMLVar("year", Year);
        xmlDocument.SaveXMLString("orientation", Orientation);
        xmlDocument.SaveXMLString("screentype", ScreenType);
        xmlDocument.SaveXMLVar("xsize", XSize);
        xmlDocument.SaveXMLVar("ysize", YSize);
        xmlDocument.SaveXMLString("Screen", ScreenName);

        xmlDocument.AddElem("controls");
        xmlDocument.IntoElem();
        foreach (string control in Controls)
        {
            xmlDocument.AddElem("control");
            xmlDocument.IntoElem();
            xmlDocument.SaveXMLString("ControlName", control);
            xmlDocument.OutOfElem();
        }
        xmlDocument.OutOfElem();

        xmlDocument.SaveXMLVar("ButtonCount", ButtonCount);
        xmlDocument.SaveXMLVar("NOSP", NumberOfSimultaneousPlayers);
        xmlDocument.SaveXMLVar("MNOP", MaximumNumberOfPlayers);
        xmlDocument.SaveXMLString("Gameplay", GamePlay);
        xmlDocument.SaveXMLString("ControlLayout", ControlLayout);
        xmlDocument.SaveXMLString("DriverStatus", DriverStatus);
        xmlDocument.SaveXMLString("ColorStatus", ColorStatus);
        xmlDocument.SaveXMLString("SoundStatus", SoundStatus);
        xmlDocument.SaveXMLString("RomParms", RomParameters);
    }

    public void Load(XMLFile xmlDocument)
    {
        string gameName;
        xmlDocument.LoadXMLString("m_gamename", out gameName);
        GameName = gameName;
        string emulatorFilename;
        xmlDocument.LoadXMLString("Emulator", out emulatorFilename);
        EmulatorFilename = emulatorFilename;
        string description;
        xmlDocument.LoadXMLString("m_description", out description);
        Description = description;
        string manufacturer;
        xmlDocument.LoadXMLString("m_manufacturer", out manufacturer);
        Manufacturer = manufacturer;
        string cloneOf;
        xmlDocument.LoadXMLString("m_cloneof", out cloneOf);
        CloneOf = cloneOf;
        string categoryInfo;
        xmlDocument.LoadXMLString("m_catinfo", out categoryInfo);
        CategoryInfo = categoryInfo;
        int year;
        if (xmlDocument.LoadXMLVar("year", out year))
        {
            Year = year;
        }

        string screenName;
        xmlDocument.LoadXMLString("Screen", out screenName);
        ScreenName = screenName;
        string orientation;
        xmlDocument.LoadXMLString("orientation", out orientation);
        Orientation = orientation;
        string screenType;
        xmlDocument.LoadXMLString("screentype", out screenType);
        ScreenType = screenType;
        int xSize;
        if (xmlDocument.LoadXMLVar("xsize", out xSize))
        {
            XSize = xSize;
        }
        int ySize;
        if (xmlDocument.LoadXMLVar("ysize", out ySize))
        {
            YSize = ySize;
        }

        Controls.Clear();
        if (xmlDocument.FindElem("controls"))
        {
            xmlDocument.IntoElem();
            bool result = xmlDocument.FindElem("control");
            while (result)
            {
                xmlDocument.PushElem();
                xmlDocument.IntoElem();
                string controlName;
                if (xmlDocument.LoadXMLString("ControlName", out controlName))
                {
                    Controls.Add(controlName);
                }
                xmlDocument.OutOfElem();
                xmlDocument.PopElem();
                result = xmlDocument.NextElem("control");
            }
            xmlDocument.OutOfElem();
        }

        int buttonCount;
        if (xmlDocument.LoadXMLVar("ButtonCount", out buttonCount))
        {
            ButtonCount = buttonCount;
        }
        int nosp;
        if (xmlDocument.LoadXMLVar("NOSP", out nosp))
        {
            NumberOfSimultaneousPlayers = nosp;
        }
        int mnop;
        if (xmlDocument.LoadXMLVar("MNOP", out mnop))
        {
            MaximumNumberOfPlayers = mnop;
        }
        string gameplay;
        xmlDocument.LoadXMLString("Gameplay", out gameplay);
        GamePlay = gameplay;
        string controlLayout;
        xmlDocument.LoadXMLString("ControlLayout", out controlLayout);
        ControlLayout = controlLayout;
        string driverStatus;
        xmlDocument.LoadXMLString("DriverStatus", out driverStatus);
        DriverStatus = driverStatus;
        string colorStatus;
        xmlDocument.LoadXMLString("ColorStatus", out colorStatus);
        ColorStatus = colorStatus;
        string soundStatus;
        xmlDocument.LoadXMLString("SoundStatus", out soundStatus);
        SoundStatus = soundStatus;
        string romParameters;
        xmlDocument.LoadXMLString("RomParms", out romParameters);
        RomParameters = romParameters;
    }
}

