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
namespace Khameleon.LibCore.Animation;

public sealed class UiAnimationLibrary
{
    private readonly Dictionary<string, UiAnimationClip> _clips = new(StringComparer.OrdinalIgnoreCase);

    public IEnumerable<UiAnimationClip> GetClips()
    {
        return _clips.Values;
    }

    public void Add(UiAnimationClip clip)
    {
        if (string.IsNullOrWhiteSpace(clip.Name))
        {
            return;
        }

        _clips[clip.Name] = clip;
    }

    public UiAnimationClip? Find(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        if (_clips.TryGetValue(name, out UiAnimationClip? clip))
        {
            return clip;
        }

        return null;
    }
}
