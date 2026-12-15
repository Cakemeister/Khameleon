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
using System.Diagnostics.CodeAnalysis;

namespace Khameleon.LibCore.Collections;

public sealed class LinkedListEx<T>
{
    private readonly Random _random = new();
    private readonly LinkedList<T> _items = new();

    public LinkedListNode<T>? First => _items.First;

    public LinkedListNode<T>? Last => _items.Last;

    public int Count => _items.Count;

    public bool Add(T item)
    {
        _items.AddLast(item);
        return true;
    }

    public bool Remove(T item)
    {
        return _items.Remove(item);
    }

    public bool Remove(int index)
    {
        LinkedListNode<T>? node = GetListItem(index);
        return node is not null && Remove(node);
    }

    public bool Remove(LinkedListNode<T> node)
    {
        if (node.List != _items)
        {
            return false;
        }

        _items.Remove(node);
        return true;
    }

    public void Clear()
    {
        _items.Clear();
    }

    public LinkedListNode<T>? GetListItem(int index)
    {
        if (index < 0)
        {
            return null;
        }

        int currentIndex = 0;
        for (LinkedListNode<T>? current = _items.First; current is not null; current = current.Next)
        {
            if (currentIndex == index)
            {
                return current;
            }

            currentIndex++;
        }

        return null;
    }

    [return: MaybeNull]
    public T GetItem(int index)
    {
        LinkedListNode<T>? node = GetListItem(index);
        return node is null ? default : node.Value;
    }

    public int GetItemIndex(T item)
    {
        EqualityComparer<T> comparer = EqualityComparer<T>.Default;
        int currentIndex = 0;
        for (LinkedListNode<T>? current = _items.First; current is not null; current = current.Next)
        {
            if (comparer.Equals(current.Value, item))
            {
                return currentIndex;
            }

            currentIndex++;
        }

        return -1;
    }

    [return: MaybeNull]
    public T GetRandomItem()
    {
        if (Count == 0)
        {
            return default;
        }

        return GetItem(_random.Next(0, Count));
    }

    public void Sort(Comparison<T> comparison)
    {
        List<T> items = new List<T>(Count);
        for (LinkedListNode<T>? current = _items.First; current is not null; current = current.Next)
        {
            items.Add(current.Value);
        }

        items.Sort(comparison);
        Clear();
        foreach (T item in items)
        {
            Add(item);
        }
    }
}

