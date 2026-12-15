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
using Khameleon.LibCore.Primitives;
using Khameleon.LibCore.Input;

namespace Khameleon.LibCore.UI;

public sealed class UIPanel : UIObject
{
    public KHColor BackgroundColor = KHColor.FromArgb(180, 24, 28, 36);
    public KHColor BorderColor = KHColor.FromArgb(180, 220, 220, 220);
    public List<UIObject> Children = new List<UIObject>();
    public string InputContext = string.Empty;
    public List<string> Items = [];
    public int SelectedItemIndex;
    public int PageSize = 24;

    public void ShowModal(string inputContext, IEnumerable<string> items)
    {
        InputContext = inputContext?.Trim() ?? string.Empty;
        Items.Clear();
        Items.AddRange(items
            .Select(static item => item?.Trim() ?? string.Empty)
            .Where(static item => !string.IsNullOrWhiteSpace(item)));
        InputText = string.Empty;
        SelectedItemIndex = 0;
        Visible = Items.Count > 0;
        HasTextInputFocus = Visible && AcceptsTextInput;
    }

    public void CloseModal()
    {
        Visible = false;
        HasTextInputFocus = false;
        InputText = string.Empty;
        SelectedItemIndex = 0;
    }

    public IReadOnlyList<string> GetVisibleItems()
    {
        IEnumerable<string> items = Items;
        string query = InputText.Trim();
        if (!string.IsNullOrWhiteSpace(query))
        {
            items = items.Where(item => item.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        return items.ToList();
    }

    public bool HandleUIEvent(EventCode eventCode, out string? selectedValue)
    {
        selectedValue = null;
        if (!Visible || !IsModal)
        {
            return false;
        }

        switch (eventCode)
        {
            case EventCode.Select:
                IReadOnlyList<string> visibleItems = GetVisibleItems();
                if (visibleItems.Count > 0)
                {
                    SelectedItemIndex = Math.Clamp(SelectedItemIndex, 0, visibleItems.Count - 1);
                    selectedValue = visibleItems[SelectedItemIndex];
                }

                return true;
            case EventCode.PageUp:
            case EventCode.PrevItem:
                MovePage(previous: true);
                return true;
            case EventCode.PageDown:
            case EventCode.NextItem:
                MovePage(previous: false);
                return true;
            case EventCode.ExitFrontend:
            case EventCode.ExitAndShutdown:
                CloseModal();
                return true;
            default:
                return false;
        }
    }

    public override bool HandleUITextInput(string text)
    {
        bool changed = base.HandleUITextInput(text);
        if (changed && IsModal)
        {
            SelectedItemIndex = 0;
        }

        return changed;
    }

    private void MovePage(bool previous)
    {
        int maximumIndex = Math.Max(0, GetVisibleItems().Count - 1);
        int delta = previous ? -Math.Max(1, PageSize) : Math.Max(1, PageSize);
        SelectedItemIndex = Math.Clamp(SelectedItemIndex + delta, 0, maximumIndex);
    }

    public UIPanel CreateRuntimeClone(
        Func<UIObject, UIObject?> childCloner,
        Skin templateSkin,
        EventCode activeAnimationEventCode,
        long activeAnimationStartedTicks,
        long frameTicks,
        TimeSpan triggeredAnimationStepDurationOverride)
    {
        UIPanel panel = new UIPanel
        {
            BackgroundColor = BackgroundColor,
            BorderColor = BorderColor,
            InputContext = InputContext,
            SelectedItemIndex = SelectedItemIndex,
            PageSize = PageSize
        };

        panel.CopySharedPropertiesFrom(this);
        panel.Items.AddRange(Items);
        foreach (UIObject child in Children)
        {
            UIObject? childClone = childCloner(child);
            if (childClone is not null)
            {
                panel.Children.Add(childClone);
            }
        }

        panel.ApplyRuntimeAnimations(this, templateSkin, activeAnimationEventCode, activeAnimationStartedTicks, frameTicks, triggeredAnimationStepDurationOverride);
        return panel;
    }
}


