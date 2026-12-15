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
using Khameleon.LibCore.IO;

namespace Khameleon.LibCore.Input;

public static class InputEventMapLoader
{
    public static InputEventMap Load(string filePath)
    {
        InputEventMap map = new InputEventMap();
        if (!CaseInsensitivePath.TryResolveFile(filePath, out filePath))
        {
            return map;
        }

        XMLFile xml = new XMLFile();
        if (!xml.Load(filePath) || !xml.FindElem("INPUT_EVENT_MAP"))
        {
            return map;
        }

        xml.IntoElem();
        if (xml.LoadXMLString("Version", out string? version) && !string.IsNullOrWhiteSpace(version))
        {
            map.Version = version;
        }

        bool found = xml.FindElem("InputEventDef");
        while (found)
        {
            xml.PushElem();
            xml.IntoElem();

            InputEventDefinition definition = new InputEventDefinition();
            if (xml.LoadXMLString("Action", out string? actionName))
            {
                definition.Action = EventCodeMapper.FromName(actionName);
            }

            if (xml.LoadXMLString("Parameter", out string? parameter))
            {
                definition.Parameter = parameter;
            }
            else if (xml.LoadXMLString("EventParameter", out string? eventParameter))
            {
                definition.Parameter = eventParameter;
            }

            if (xml.FindElem("InputCodes"))
            {
                xml.PushElem();
                xml.IntoElem();
                bool codeFound = xml.FindElem("InputCode");
                while (codeFound)
                {
                    xml.PushElem();
                    xml.IntoElem();
                    InputBlock block = new InputBlock();
                    if (xml.LoadXMLString("IOtype", out string? ioTypeName))
                    {
                        block.IoType = ParseIoType(ioTypeName);
                    }

                    if (xml.LoadXMLString("Code", out string? codeName))
                    {
                        block.Code = codeName;
                    }

                    if (!string.IsNullOrWhiteSpace(block.Code))
                    {
                        definition.InputCodes.Add(block);
                    }

                    xml.OutOfElem();
                    xml.PopElem();
                    codeFound = xml.NextElem("InputCode");
                }

                xml.OutOfElem();
                xml.PopElem();
            }

            if (xml.FindElem("InputOpCodes"))
            {
                xml.PushElem();
                xml.IntoElem();
                bool opFound = xml.FindElem("InputOpCode");
                while (opFound)
                {
                    xml.PushElem();
                    xml.IntoElem();
                    if (xml.LoadXMLString("Inputop", out string? inputOp))
                    {
                        definition.InputOperators.Add(ParseOperator(inputOp));
                    }

                    xml.OutOfElem();
                    xml.PopElem();
                    opFound = xml.NextElem("InputOpCode");
                }

                xml.OutOfElem();
                xml.PopElem();
            }

            if (definition.Action != EventCode.Unknown)
            {
                map.Events.Add(definition);
            }
            xml.OutOfElem();
            xml.PopElem();
            found = xml.NextElem("InputEventDef");
        }

        xml.OutOfElem();
        return map;
    }

    private static InputIoType ParseIoType(string name)
        => name.ToUpperInvariant() switch
        {
            "KEYBOARD" => InputIoType.Keyboard,
            "MOUSE" => InputIoType.Mouse,
            "JOYSTICK" => InputIoType.Joystick,
            _ => InputIoType.Unknown
        };

    private static InputOperator ParseOperator(string name)
        => name.ToUpperInvariant() switch
        {
            "OR" => InputOperator.Or,
            "AND" => InputOperator.And,
            "SEQ" => InputOperator.Seq,
            "NONE" => InputOperator.None,
            _ => InputOperator.Unknown
        };
}
