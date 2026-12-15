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
using System.Xml.Linq;

namespace ListGen;

// Reads the text game list that MAME printed with -listinfo before -listxml existed (MAME 0.84), the
// ClrMamePro-style DAT format:
//
//   game (
//       name dkong
//       description "Donkey Kong (US set 1)"
//       year 1981
//       manufacturer "Nintendo of America"
//       cloneof ...  romof ...
//       rom ( name c_5et_g.bin size 4096 crc ba70b88b )
//       video ( screen raster orientation vertical x 256 y 224 )
//       input ( players 2 control joy4way buttons 1 coins 2 )
//       driver ( status good color good sound good )
//   )
//
// Each game/resource/machine block becomes an element shaped like -listxml's <game>, so the XML record
// builder handles both sources: name/cloneof/romof/sourcefile as attributes, description/year/manufacturer
// as children, video/input/driver as attribute-only children (video's x/y become width/height, input's
// control becomes a <control type=""> child), disk blocks as <disk/>, and resource blocks (BIOS sets) as
// isbios="yes".
internal static class ListInfoDatReader
{
    private abstract record Node;

    private sealed record ValueNode(string Value) : Node;

    private sealed record BlockNode(List<KeyValuePair<string, Node>> Items) : Node;

    public static List<XElement> ReadGames(string path)
    {
        string text;
        using (StreamReader reader = new(path, Encoding.Latin1, detectEncodingFromByteOrderMarks: true))
        {
            text = reader.ReadToEnd();
        }

        List<string> tokens = Tokenize(text);
        List<XElement> games = [];
        int position = 0;
        while (position < tokens.Count)
        {
            string blockName = tokens[position++];
            if (position >= tokens.Count || tokens[position] != "(")
            {
                continue;
            }

            position++;
            BlockNode block = ParseBlock(tokens, ref position);
            if (blockName.Equals("game", StringComparison.OrdinalIgnoreCase) ||
                blockName.Equals("machine", StringComparison.OrdinalIgnoreCase) ||
                blockName.Equals("resource", StringComparison.OrdinalIgnoreCase))
            {
                games.Add(ToGameElement(block, isBios: blockName.Equals("resource", StringComparison.OrdinalIgnoreCase)));
            }
        }

        return games;
    }

    private static List<string> Tokenize(string text)
    {
        List<string> tokens = [];
        int index = 0;
        while (index < text.Length)
        {
            char current = text[index];
            if (char.IsWhiteSpace(current))
            {
                index++;
                continue;
            }

            if (current == '(' || current == ')')
            {
                tokens.Add(current.ToString());
                index++;
                continue;
            }

            StringBuilder token = new();
            if (current == '"')
            {
                index++;
                while (index < text.Length && text[index] != '"')
                {
                    if (text[index] == '\\' && index + 1 < text.Length)
                    {
                        index++;
                    }

                    token.Append(text[index]);
                    index++;
                }

                index++;
                tokens.Add(token.ToString());
                continue;
            }

            while (index < text.Length && !char.IsWhiteSpace(text[index]) && text[index] != '(' && text[index] != ')')
            {
                token.Append(text[index]);
                index++;
            }

            tokens.Add(token.ToString());
        }

        return tokens;
    }

    // Reads "key value" and "key ( ... )" items up to the matching ')'. A key directly followed by ')' gets an
    // empty value, which keeps the parentheses balanced even for value-less flags.
    private static BlockNode ParseBlock(List<string> tokens, ref int position)
    {
        List<KeyValuePair<string, Node>> items = [];
        while (position < tokens.Count)
        {
            string key = tokens[position++];
            if (key == ")")
            {
                break;
            }

            if (position >= tokens.Count)
            {
                items.Add(new KeyValuePair<string, Node>(key, new ValueNode(string.Empty)));
                break;
            }

            string next = tokens[position];
            if (next == "(")
            {
                position++;
                items.Add(new KeyValuePair<string, Node>(key, ParseBlock(tokens, ref position)));
            }
            else if (next == ")")
            {
                items.Add(new KeyValuePair<string, Node>(key, new ValueNode(string.Empty)));
            }
            else
            {
                position++;
                items.Add(new KeyValuePair<string, Node>(key, new ValueNode(next)));
            }
        }

        return new BlockNode(items);
    }

    private static XElement ToGameElement(BlockNode block, bool isBios)
    {
        XElement game = new("game");
        if (isBios)
        {
            game.SetAttributeValue("isbios", "yes");
        }

        foreach (KeyValuePair<string, Node> item in block.Items)
        {
            string key = item.Key.ToLowerInvariant();
            if (item.Value is ValueNode value)
            {
                switch (key)
                {
                    case "name":
                    case "cloneof":
                    case "romof":
                    case "sourcefile":
                        game.SetAttributeValue(key, value.Value);
                        break;
                    case "description":
                    case "year":
                    case "manufacturer":
                        game.Add(new XElement(key, value.Value));
                        break;
                }

                continue;
            }

            BlockNode child = (BlockNode)item.Value;
            switch (key)
            {
                case "video":
                    game.Add(ToAttributeElement("video", child, name => name switch
                    {
                        "x" => "width",
                        "y" => "height",
                        _ => name
                    }));
                    break;
                case "input":
                    XElement input = ToAttributeElement("input", child, name => name == "control" ? null : name);
                    foreach (KeyValuePair<string, Node> control in child.Items)
                    {
                        if (control.Key.Equals("control", StringComparison.OrdinalIgnoreCase) &&
                            control.Value is ValueNode controlType &&
                            !string.IsNullOrWhiteSpace(controlType.Value))
                        {
                            input.Add(new XElement("control", new XAttribute("type", controlType.Value)));
                        }
                    }

                    game.Add(input);
                    break;
                case "driver":
                    game.Add(ToAttributeElement("driver", child, name => name));
                    break;
                case "disk":
                    game.Add(new XElement("disk"));
                    break;
            }
        }

        return game;
    }

    // Copies a block's simple "key value" pairs onto an element as attributes; mapName renames a key or
    // returns null to skip it. The first occurrence of a key wins.
    private static XElement ToAttributeElement(string elementName, BlockNode block, Func<string, string?> mapName)
    {
        XElement element = new(elementName);
        foreach (KeyValuePair<string, Node> item in block.Items)
        {
            if (item.Value is not ValueNode value)
            {
                continue;
            }

            string? attributeName = mapName(item.Key.ToLowerInvariant());
            if (attributeName is not null && element.Attribute(attributeName) is null)
            {
                element.SetAttributeValue(attributeName, value.Value);
            }
        }

        return element;
    }
}
