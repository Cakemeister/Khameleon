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

public sealed class KHScene
{
    // Draw order of the debug overlays, in scene units (entries draw in ascending CenterZ). A skin's own z is scaled
    // from its 8192 grid to at most the screen width in pixels, so these stay above every skin object.
    public const float DebugGridZ = 7998.0f;
    public const float FpsOverlayZ = 7999.0f;

    public List<KHSceneEntry> Entries = [];
    private readonly UiObjectContext? _objectContext;

    public KHScene()
    {
    }

    private KHScene(UiObjectContext? objectContext)
    {
        _objectContext = objectContext;
    }

    public static KHScene FromObjects(IEnumerable<UIObject> objects, UiObjectContext? objectContext = null)
    {
        KHScene scene = new KHScene(objectContext);
        scene.AddObjects(objects);

        return scene;
    }

    public void AddObjects(IEnumerable<UIObject> objects)
    {
        Queue<UIObject> pendingObjects = new Queue<UIObject>();
        foreach (UIObject obj in objects)
        {
            pendingObjects.Enqueue(obj);
        }

        while (pendingObjects.Count > 0)
        {
            UIObject currentObject = pendingObjects.Dequeue();
            AddObject(currentObject);

            foreach (UIObject child in GetChildObjects(currentObject))
            {
                pendingObjects.Enqueue(child);
            }
        }
    }

    public void AddObject(UIObject obj)
    {
        if (_objectContext is not null && !obj.MatchesCondition(_objectContext))
        {
            return;
        }

        if (!obj.HasSceneGeometry())
        {
            return;
        }

        InsertEntry(KHSceneEntry.FromObject(obj));
    }

    public void InsertEntry(KHSceneEntry entry)
    {
        if (Entries.Count == 0)
        {
            Entries.Add(entry);
            return;
        }

        bool inserted = false;
        for (int index = 0; index < Entries.Count; index++)
        {
            if (CompareRenderOrder(entry, Entries[index]) < 0)
            {
                Entries.Insert(index, entry);
                inserted = true;
                break;
            }
        }

        if (!inserted)
        {
            Entries.Add(entry);
        }
    }

    private static int CompareRenderOrder(KHSceneEntry left, KHSceneEntry right)
    {
        return left.Params.CenterZ.CompareTo(right.Params.CenterZ);
    }

    private static IEnumerable<UIObject> GetChildObjects(UIObject obj)
    {
        if (obj is UIPanel panel)
        {
            foreach (UIObject child in panel.Children)
            {
                yield return child;
            }

            yield break;
        }

        if (obj is UIWindow window)
        {
            foreach (UIObject child in window.Children)
            {
                yield return child;
            }
        }
    }
}

