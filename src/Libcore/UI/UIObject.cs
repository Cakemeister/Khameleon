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
using Khameleon.LibCore.Configuration;
using Khameleon.LibCore.Animation;
using Khameleon.LibCore.Input;
using Khameleon.LibCore.Scene;

namespace Khameleon.LibCore.UI;

public abstract class UIObject
{
    public string Name = string.Empty;
    public KHRect Rect;
    public bool Visible = true;
    public bool DelayWhenScrolling;
    public bool Selected = true;
    public bool IsSelectObject;
    public int ListOffset;
    public string FixedFileName = string.Empty;
    public string Condition = string.Empty;
    public string ShaderName = string.Empty;
    public bool IsModal;
    public bool AcceptsTextInput;
    public bool HasTextInputFocus;
    public string InputRole = string.Empty;
    public string InputText = string.Empty;
    public int MaximumInputTextLength = 64;
    public KHColor Color = KHColor.Black;
    public bool ColorSet;
    public KHColor TransparentColor = KHColor.Transparent;
    public bool TransparentColorSet;
    public UiBlendMode BlendMode = UiBlendMode.Superimpose;
    public UiAspectConstraint AspectConstraint = UiAspectConstraint.None;
    public int PixelAlphaPosition;
    public KHPoint RotationCenter;
    public float RotationCenterZ;
    public bool RotationCenterSet;
    public KHPoint RotationSpeed;
    public float RotationSpeedZ;
    public List<UiEventAnimation> EventAnimations = [];
    public List<UiCannedAnimation> CannedAnimations = [];
    public KHSceneParams SceneParams = new();
    public bool Dirty = true;

    public bool CanParticipateInScene(
        UiObjectContext context,
        TimeSpan timeSinceLastInput,
        TimeSpan mediaDelay)
    {
        if (!Visible)
        {
            return false;
        }

        if (!Selected)
        {
            return false;
        }

        if (!IsFrontendStateCompatible(context))
        {
            return false;
        }

        if (!MatchesCondition(context))
        {
            return false;
        }

        return true;
    }

    public bool MatchesCondition(UiObjectContext context)
    {
        return UiConditionEvaluator.Evaluate(Condition, context);
    }

    public bool ShouldDelayRender(TimeSpan timeSinceLastInput, TimeSpan mediaDelay)
    {
        if (!DelayWhenScrolling)
        {
            return false;
        }

        if (mediaDelay <= TimeSpan.Zero)
        {
            return false;
        }

        return timeSinceLastInput < mediaDelay;
    }

    public bool HasEventAnimation(EventCode eventCode)
    {
        foreach (UiEventAnimation eventAnimation in EventAnimations)
        {
            if (eventAnimation.EventCode == eventCode)
            {
                return true;
            }
        }

        return false;
    }

    public IEnumerable<UiEventAnimation> GetEventAnimations(EventCode eventCode)
    {
        foreach (UiEventAnimation eventAnimation in EventAnimations)
        {
            if (eventAnimation.EventCode == eventCode)
            {
                yield return eventAnimation;
            }
        }
    }

    public bool HasSceneGeometry()
    {
        if (SceneParams.SizeX == 0 && SceneParams.SizeY == 0 && SceneParams.SizeZ == 0)
        {
            return false;
        }

        return true;
    }

    public virtual bool HandleUITextInput(string text)
    {
        if (!Visible || !AcceptsTextInput || !HasTextInputFocus || string.IsNullOrEmpty(text))
        {
            return false;
        }

        bool changed = false;
        int maximumLength = Math.Max(0, MaximumInputTextLength);
        foreach (char ch in text)
        {
            switch (ch)
            {
                case '\b':
                case '\u007f':
                    if (InputText.Length > 0)
                    {
                        InputText = InputText[..^1];
                        changed = true;
                    }

                    break;
                default:
                    if (!char.IsControl(ch) && InputText.Length < maximumLength)
                    {
                        InputText += ch;
                        changed = true;
                    }

                    break;
            }
        }

        return changed;
    }

    public void CopySharedPropertiesFrom(UIObject source)
    {
        Name = source.Name;
        Visible = source.Visible;
        DelayWhenScrolling = source.DelayWhenScrolling;
        IsSelectObject = source.IsSelectObject;
        ListOffset = source.ListOffset;
        FixedFileName = source.FixedFileName;
        Condition = source.Condition;
        ShaderName = source.ShaderName;
        IsModal = source.IsModal;
        AcceptsTextInput = source.AcceptsTextInput;
        HasTextInputFocus = source.HasTextInputFocus;
        InputRole = source.InputRole;
        InputText = source.InputText;
        MaximumInputTextLength = source.MaximumInputTextLength;
        Color = source.Color;
        ColorSet = source.ColorSet;
        TransparentColor = source.TransparentColor;
        TransparentColorSet = source.TransparentColorSet;
        BlendMode = source.BlendMode;
        AspectConstraint = source.AspectConstraint;
        PixelAlphaPosition = source.PixelAlphaPosition;
        Rect = source.Rect;
        RotationCenter = source.RotationCenter;
        RotationCenterZ = source.RotationCenterZ;
        RotationCenterSet = source.RotationCenterSet;
        RotationSpeed = source.RotationSpeed;
        RotationSpeedZ = source.RotationSpeedZ;
        Selected = source.Selected;
        Dirty = source.Dirty;
        SceneParams = source.SceneParams.Clone();

        EventAnimations.Clear();
        foreach (UiEventAnimation eventAnimation in source.EventAnimations)
        {
            EventAnimations.Add(new UiEventAnimation
            {
                AnimationName = eventAnimation.AnimationName,
                Canned = eventAnimation.Canned,
                EventCode = eventAnimation.EventCode
            });
        }

        CannedAnimations.Clear();
        foreach (UiCannedAnimation cannedAnimation in source.CannedAnimations)
        {
            CannedAnimations.Add(new UiCannedAnimation
            {
                Animation = cannedAnimation.Animation,
                Type = cannedAnimation.Type,
                Start = cannedAnimation.Start,
                End = cannedAnimation.End,
                Rest = cannedAnimation.Rest,
                Time = cannedAnimation.Time,
                Delay = cannedAnimation.Delay,
                In = cannedAnimation.In,
                Out = cannedAnimation.Out,
                Length = cannedAnimation.Length,
                EventCode = cannedAnimation.EventCode
            });
        }
    }

    public void ApplyRuntimeAnimations(
        UIObject templateObject,
        Skin templateSkin,
        EventCode activeAnimationEventCode,
        long activeAnimationStartedTicks,
        long frameTicks,
        TimeSpan? triggeredAnimationStepDurationOverride = null)
    {
        bool appliedTriggeredEventAnimation = UiEventAnimationRuntime.ApplyTriggeredAnimations(
            this,
            templateObject,
            templateSkin.AnimationLibrary,
            activeAnimationEventCode,
            activeAnimationStartedTicks,
            frameTicks,
            triggeredAnimationStepDurationOverride);

        bool appliedTriggeredCannedAnimation = UiCannedAnimationRuntime.ApplyTriggeredAnimations(
            this,
            activeAnimationEventCode,
            activeAnimationStartedTicks,
            frameTicks);

        bool appliedIdleEventAnimation = false;
        bool appliedIdleCannedAnimation = false;
        if (!appliedTriggeredEventAnimation && !appliedTriggeredCannedAnimation)
        {
            appliedIdleEventAnimation = UiEventAnimationRuntime.ApplyTriggeredAnimations(
                this,
                templateObject,
                templateSkin.AnimationLibrary,
                EventCode.Idle,
                0L,
                frameTicks);

            appliedIdleCannedAnimation = UiCannedAnimationRuntime.ApplyTriggeredAnimations(
                this,
                EventCode.Idle,
                0L,
                frameTicks);
        }

        bool appliedRestEventAnimation = false;
        if (!appliedTriggeredEventAnimation && !appliedIdleEventAnimation)
        {
            appliedRestEventAnimation = UiEventAnimationRuntime.ApplyRestAnimations(
                this,
                templateObject,
                templateSkin.AnimationLibrary,
                frameTicks);
        }

        if (!appliedTriggeredCannedAnimation && !appliedIdleCannedAnimation && !appliedRestEventAnimation)
        {
            UiCannedAnimationRuntime.ApplyRestAnimations(this, frameTicks);
        }

        if (!appliedTriggeredEventAnimation
            && !appliedTriggeredCannedAnimation
            && !appliedIdleEventAnimation
            && !appliedIdleCannedAnimation)
        {
            ApplyRotationSpeed(frameTicks);
        }
    }

    private void ApplyRotationSpeed(long frameTicks)
    {
        if (Math.Abs(RotationSpeed.X) < float.Epsilon &&
            Math.Abs(RotationSpeed.Y) < float.Epsilon &&
            Math.Abs(RotationSpeedZ) < float.Epsilon)
        {
            return;
        }

        double elapsedSeconds = frameTicks / 1000.0d;
        SceneParams.AngleX = NormalizeDegrees(SceneParams.AngleX + (RotationSpeed.X * elapsedSeconds));
        SceneParams.AngleY = NormalizeDegrees(SceneParams.AngleY + (RotationSpeed.Y * elapsedSeconds));
        SceneParams.AngleZ = NormalizeDegrees(SceneParams.AngleZ + (RotationSpeedZ * elapsedSeconds));
    }

    private static float NormalizeDegrees(double value)
    {
        double normalized = value % 360.0d;
        if (normalized < 0.0d)
        {
            normalized += 360.0d;
        }

        return (float)normalized;
    }

    private static bool IsFrontendStateCompatible(UiObjectContext context)
    {
        if (context.FrontendState == ApplicationState.Done)
        {
            return false;
        }

        return true;
    }
}



