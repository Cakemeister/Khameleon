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
using Khameleon.LibCore.Games;

namespace Khameleon.LibCore.UI;

public static class UiRuntimeObjectFactory
{
    public static UIObject? CreateRuntimeObject(UIObject? templateObject, UiRuntimeObjectContext context)
    {
        if (templateObject is null)
        {
            return null;
        }

        // Ensure viewport size is available before runtime clone/animations run.
        templateObject.SceneParams.ViewportWidth = Math.Max(1.0f, context.ViewportWidth);
        templateObject.SceneParams.ViewportHeight = Math.Max(1.0f, context.ViewportHeight);

        if (!templateObject.CanParticipateInScene(context.ObjectContext, context.TimeSinceLastInput, context.MediaDelay))
        {
            return null;
        }

        UIObject? runtimeObject;
        switch (templateObject)
        {
            case UIText text:
                runtimeObject = text.CreateRuntimeClone(
                    context.TextContext,
                    context.TemplateSkin,
                    context.ActiveAnimationEventCode,
                    context.ActiveAnimationStartedTicks,
                    context.FrameTicks,
                    context.TriggeredAnimationStepDurationOverride);
                break;
            case UIMultiline multiline:
                runtimeObject = multiline.CreateRuntimeClone(
                    context.TemplateSkin,
                    context.ActiveAnimationEventCode,
                    context.ActiveAnimationStartedTicks,
                    context.FrameTicks,
                    context.TriggeredAnimationStepDurationOverride);
                break;
            case UIGameList list:
                runtimeObject = CreateRuntimeList(list, context);
                break;
            case UIImage image:
                runtimeObject = image.CreateRuntimeClone(
                    context.AssetResolutionContext,
                    context.TimeSinceLastInput,
                    context.MediaDelay,
                    context.TemplateSkin,
                    context.ActiveAnimationEventCode,
                    context.ActiveAnimationStartedTicks,
                    context.FrameTicks,
                    context.TriggeredAnimationStepDurationOverride);
                break;
            case UIMovie movie:
                runtimeObject = movie.CreateRuntimeClone(
                    context.AssetResolutionContext,
                    context.TimeSinceLastInput,
                    context.MediaDelay,
                    context.TemplateSkin,
                    context.ActiveAnimationEventCode,
                    context.ActiveAnimationStartedTicks,
                    context.FrameTicks,
                    context.TriggeredAnimationStepDurationOverride);
                break;
            case UIGrid grid:
                runtimeObject = CreateRuntimeGrid(grid, context);
                break;
            case UIShape shape:
                runtimeObject = shape.CreateRuntimeClone(
                    context.AssetResolutionContext,
                    context.TemplateSkin,
                    context.ActiveAnimationEventCode,
                    context.ActiveAnimationStartedTicks,
                    context.FrameTicks,
                    context.TriggeredAnimationStepDurationOverride);
                break;
            case UIPanel panel:
                runtimeObject = panel.CreateRuntimeClone(
                    child => CreateRuntimeObject(child, context),
                    context.TemplateSkin,
                    context.ActiveAnimationEventCode,
                    context.ActiveAnimationStartedTicks,
                    context.FrameTicks,
                    context.TriggeredAnimationStepDurationOverride);
                break;
            case UIWindow window:
                runtimeObject = window.CreateRuntimeClone(
                    child => CreateRuntimeObject(child, context),
                    context.TemplateSkin,
                    context.ActiveAnimationEventCode,
                    context.ActiveAnimationStartedTicks,
                    context.FrameTicks,
                    context.TriggeredAnimationStepDurationOverride);
                break;
            case UIButton button:
                runtimeObject = button.CreateRuntimeClone(
                    context.TemplateSkin,
                    context.ActiveAnimationEventCode,
                    context.ActiveAnimationStartedTicks,
                    context.FrameTicks,
                    context.TriggeredAnimationStepDurationOverride);
                break;
            case UIParticleSystem particleSystem:
                runtimeObject = particleSystem.CreateRuntimeClone(
                    context.AssetResolutionContext,
                    context.TemplateSkin,
                    context.ActiveAnimationEventCode,
                    context.ActiveAnimationStartedTicks,
                    context.FrameTicks,
                    context.TriggeredAnimationStepDurationOverride);
                break;
            default:
                runtimeObject = null;
                break;
        }

        if (runtimeObject is not null)
        {
            runtimeObject.SceneParams.ViewportWidth = Math.Max(1.0f, context.ViewportWidth);
            runtimeObject.SceneParams.ViewportHeight = Math.Max(1.0f, context.ViewportHeight);
        }

        return runtimeObject;
    }

    private static UIGameList CreateRuntimeList(UIGameList template, UiRuntimeObjectContext context)
    {
        GameList source = template.ListKind switch
        {
            SceneListKind.Emulators => context.Emulators,
            SceneListKind.Categories => context.Categories,
            _ => context.Games
        };

        string? selectedName = template.ListKind switch
        {
            SceneListKind.Emulators => context.CurrentEmulator,
            SceneListKind.Categories => context.CurrentCategory,
            _ => context.Games.GetCurrentGame()?.GameName
        };

        bool allowGenericItemNavigation = template.ListKind switch
        {
            SceneListKind.Emulators => context.AllowGenericEmulatorItemNavigation,
            SceneListKind.Categories => context.AllowGenericCategoryItemNavigation,
            _ => context.AllowGenericGameItemNavigation
        };

        return template.CreateRuntimeClone(
            source,
            selectedName,
            context.AssetResolutionContext,
            context.TemplateSkin,
            allowGenericItemNavigation,
            context.ActiveAnimationEventCode,
            context.ActiveAnimationStartedTicks,
            context.FrameTicks,
            context.TriggeredAnimationStepDurationOverride);
    }

    private static UIGrid CreateRuntimeGrid(UIGrid template, UiRuntimeObjectContext context)
    {
        return template.CreateRuntimeClone(
            context,
            context.TemplateSkin,
            context.ActiveAnimationEventCode,
            context.ActiveAnimationStartedTicks,
            context.FrameTicks,
            context.TriggeredAnimationStepDurationOverride);
    }
}
