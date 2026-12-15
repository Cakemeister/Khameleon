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
using Khameleon.LibCore.Input;
using Khameleon.LibCore.Serialization;
using Khameleon.LibCore.IO;

namespace Khameleon.LibCore.Sound;

public static class SoundMapLoader
{
    public static SoundMap Load(string filePath)
    {
        SoundMap map = new SoundMap();
        if (!CaseInsensitivePath.TryResolveFile(filePath, out filePath))
        {
            return map;
        }

        XMLFile xml = new XMLFile();
        if (!xml.Load(filePath) || !xml.FindElem("SoundMap"))
        {
            return map;
        }

        xml.IntoElem();
        xml.LoadXMLString("PlayListFileName", out string? playlistFileName);
        xml.LoadXMLBool("PlayBackgroundMusic", out bool playBackgroundMusic);
        xml.LoadXMLBool("RandomizeMusic", out bool randomizeMusic);

        map.PlaylistFileName = playlistFileName;
        map.PlayBackgroundMusic = playBackgroundMusic;
        map.RandomizeMusic = randomizeMusic;

        if (xml.FindElem("SoundMapEvents"))
        {
            xml.IntoElem();
            bool found = xml.FindElem("Entry");
            while (found)
            {
                xml.PushElem();
                xml.IntoElem();

                SoundMapEntry entry = new SoundMapEntry();
                if (xml.LoadXMLString("EventCode", out string? eventCodeName))
                {
                    entry.EventCode = EventCodeMapper.FromName(eventCodeName);
                }

                if (xml.FindElem("SoundFiles"))
                {
                    xml.IntoElem();
                    bool soundFound = xml.FindElem("SoundFile");
                    while (soundFound)
                    {
                        string soundFile = xml.GetCurrentValue();
                        if (!string.IsNullOrWhiteSpace(soundFile))
                        {
                            entry.SoundFiles.Add(soundFile.Trim());
                        }

                        soundFound = xml.NextElem("SoundFile");
                    }

                    xml.OutOfElem();
                }

                if (entry.EventCode != EventCode.Unknown && entry.SoundFiles.Count > 0)
                {
                    map.Entries.Add(entry);
                }

                xml.OutOfElem();
                xml.PopElem();
                found = xml.NextElem("Entry");
            }

            xml.OutOfElem();
        }

        xml.OutOfElem();
        return map;
    }
}
