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
using Khameleon.LibCore.UI;

namespace Khameleon.LibCore.Scene;

public sealed class KHSceneEntry
{
    public KHSceneEntryType EntryType;
    public UIObject Object = null!;
    public string Comparison = string.Empty;
    public KHSceneParams Params = new();
    public static KHSceneEntry FromObject(UIObject obj)
        => new()
        {
            EntryType = obj switch
            {
                UIText => KHSceneEntryType.UIText,
                UIGameList => KHSceneEntryType.UIGameList,
                UIImage => KHSceneEntryType.UIImage,
                UIMovie => KHSceneEntryType.UIMovie,
                UIGrid => KHSceneEntryType.UIGrid,
                UIShape => KHSceneEntryType.UIShape,
                UIParticleSystem => KHSceneEntryType.UIParticleSystem,
                UIMultiline => KHSceneEntryType.UIMultiline,
                UIPanel => KHSceneEntryType.UIPanel,
                UIWindow => KHSceneEntryType.UIWindow,
                UIButton => KHSceneEntryType.UIButton,
                _ => KHSceneEntryType.Unknown
            },
            Object = obj,
            Comparison = obj switch
            {
                UIText text => text.Text,
                UIMultiline multiline => multiline.Text,
                UIImage image => image.Asset.FixedFileName,
                UIMovie movie => movie.Asset.FixedFileName,
                UIGrid grid => grid.Name,
                UIShape shape => shape.ModelAsset.FixedFileName.Length > 0 ? shape.ModelAsset.FixedFileName : shape.TextureAsset.FixedFileName,
                UIParticleSystem particleSystem => particleSystem.TextureAsset.FixedFileName,
                UIWindow window => window.Title,
                UIButton button => button.Text,
                _ => obj.FixedFileName
            },
            Params = obj.SceneParams.Clone()
        };
}

