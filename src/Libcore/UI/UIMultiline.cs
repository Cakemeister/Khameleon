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

public sealed class UIMultiline : UIObject
{
    public string Text = string.Empty;
    public string Citation = string.Empty;
    public string FontName = "Segoe UI";
    public float FontSize = 16.0f;
    public KHColor ForeColor = KHColor.White;
    public float VerticalSpacing;
    public int TimeIntervalMilliseconds;
    public bool HasShadow;
    public int ShadowDirection = 3;
    public int ShadowDepth = 3;
    public TextAlignment Alignment = TextAlignment.Left;
    // False = show exactly Text/Citation. True (the verses behaviour) fills an empty Text or Citation from
    // the verse library, which a plain label -- such as a grid cell's game-name fallback -- must not do.
    public bool UseVerseLibrary = true;
    public UIMultiline CreateRuntimeClone(
        Skin templateSkin,
        EventCode activeAnimationEventCode,
        long activeAnimationStartedTicks,
        long frameTicks,
        TimeSpan triggeredAnimationStepDurationOverride)
    {
        UIMultiline multiline = new UIMultiline
        {
            Text = Text,
            Citation = Citation,
            FontName = FontName,
            FontSize = FontSize,
            ForeColor = ForeColor,
            VerticalSpacing = VerticalSpacing,
            TimeIntervalMilliseconds = TimeIntervalMilliseconds,
            HasShadow = HasShadow,
            ShadowDirection = ShadowDirection,
            ShadowDepth = ShadowDepth,
            Alignment = Alignment,
            UseVerseLibrary = UseVerseLibrary
        };

        multiline.CopySharedPropertiesFrom(this);
        multiline.ApplyRuntimeAnimations(this, templateSkin, activeAnimationEventCode, activeAnimationStartedTicks, frameTicks, triggeredAnimationStepDurationOverride);
        return multiline;
    }

    public MultilineDisplayContent GetDisplayContent(long frameTicks, string appRoot)
    {
        if (!UseVerseLibrary)
        {
            return new MultilineDisplayContent(Text, Citation);
        }

        VerseEntry verseEntry = ResolveVerseEntry(frameTicks, appRoot);
        string sourceText = string.IsNullOrWhiteSpace(Text)
            ? verseEntry.Quote
            : Text;
        string sourceCitation = string.IsNullOrWhiteSpace(Citation)
            ? verseEntry.Citation
            : Citation;

        return new MultilineDisplayContent(sourceText, sourceCitation);
    }

    private VerseEntry ResolveVerseEntry(long frameTicks, string appRoot)
    {
        IReadOnlyList<VerseEntry> verses = VerseLibrary.Load(appRoot);
        if (verses.Count == 0)
        {
            return new VerseEntry(
                "Multiline text placeholder. Port more libcore to populate live verse and text sources.",
                "Khameleon Managed Port");
        }

        if (TimeIntervalMilliseconds <= 0)
        {
            return verses[0];
        }

        long interval = Math.Max(1, TimeIntervalMilliseconds);
        long intervalBucket = frameTicks / interval;
        int stableSeed = ComputeStableSeed(Name, intervalBucket);
        int index = Math.Abs(stableSeed % verses.Count);
        return verses[(int)index];
    }

    private static int ComputeStableSeed(string value, long intervalBucket)
    {
        unchecked
        {
            int hash = 17;
            foreach (char character in value)
            {
                hash = (hash * 31) + character;
            }

            hash = (hash * 31) + intervalBucket.GetHashCode();
            return hash;
        }
    }
}

public readonly record struct MultilineDisplayContent(string Text, string Citation);


