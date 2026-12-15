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
using Libcore.Primitives;

namespace Khameleon.LibCore.IO;

public sealed class FileName
{
    public FileName()
    {
    }

    public FileName(string fileName, bool fullPath = false)
    {
        Set(fileName, fullPath);
    }

    public KHString Directory = new(".");
    public KHString Name = new();
    public KHString Extension = new();
    public KHString FullName = new();
    public KHString FullPathName = new();
    public void Set(string fileName, bool fullPath = false)
    {
        string directory = StringUtil.GetFilePath(fileName);
        string extension = StringUtil.GetExtension(fileName);
        string name = Path.GetFileNameWithoutExtension(StringUtil.GetFileName(fileName));

        Directory = new KHString(directory);
        Name = new KHString(name);
        Extension = new KHString(extension);
        FullName = string.IsNullOrWhiteSpace(extension)
            ? new KHString(name)
            : new KHString($"{name}.{extension}");

        FullPathName = fullPath
            ? new KHString(Path.Combine(directory, FullName.ToString()))
            : new KHString();
    }
}

