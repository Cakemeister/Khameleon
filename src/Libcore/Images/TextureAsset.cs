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
namespace Khameleon.LibCore.Images;

public sealed class TextureAsset
{
    public TextureContentKind ContentKind
    {
        get; set;
    }

    public TextureSourceKind SourceKind
    {
        get; set;
    }

    public string SourceToken { get; set; } = string.Empty;

    public string FixedFileName { get; set; } = string.Empty;

    public string ResolvedFileName { get; set; } = string.Empty;

    public bool IsStatic => !string.IsNullOrWhiteSpace(FixedFileName);

    public TextureAsset Clone()
        => new()
        {
            ContentKind = ContentKind,
            SourceKind = SourceKind,
            SourceToken = SourceToken,
            FixedFileName = FixedFileName,
            ResolvedFileName = ResolvedFileName
        };
}
