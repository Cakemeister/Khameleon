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
namespace Khameleon.Ffmpeg;

internal sealed class UnsupportedMovieFrameSource : IMovieFrameSource
{
    public UnsupportedMovieFrameSource(string filePath, string statusText)
    {
        FilePath = filePath;
        StatusText = statusText;
    }

    public string FilePath { get; }

    public bool CanDecode
    {
        get
        {
            return false;
        }
    }

    public string StatusText { get; }

    public MoviePixelFrame? GetPixelFrame(long nowTicks)
    {
        return null;
    }

    public void Dispose()
    {
    }
}
