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

public static class MovieFrameSourceFactory
{
    public static IMovieFrameSource? Open(string filePath)
    {
        if (!File.Exists(filePath))
        {
            return null;
        }

        string extension = Path.GetExtension(filePath).ToLowerInvariant();
        if (extension is ".gif")
        {
            return FFmpegAutoGenIndexedMovieFrameSource.Open(filePath);
        }

        if (extension is ".avi" or ".mp4" or ".m4v" or ".mpg" or ".mpeg" or ".mov" or ".wmv" or ".mkv" or ".flv")
        {
            return FFmpegAutoGenMovieFrameSource.Open(filePath);
        }

        return new UnsupportedMovieFrameSource(filePath, $"Movie codec/container {extension} is not decoded by the managed port yet.");
    }
}
