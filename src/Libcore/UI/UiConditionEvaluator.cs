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
namespace Khameleon.LibCore.UI;

public static class UiConditionEvaluator
{
    public static bool Evaluate(string condition, UiObjectContext context)
    {
        if (string.IsNullOrWhiteSpace(condition))
        {
            return true;
        }

        try
        {
            DieselEvaluator evaluator = new(variableName => ResolveVariable(variableName, context));
            string result = evaluator.Evaluate(condition);
            return IsTruthy(result);
        }
        catch
        {
            return false;
        }
    }

    private static string ResolveVariable(string variableName, UiObjectContext context)
    {
        string token = variableName.Trim();
        return token switch
        {
            "__FRONTEND_STATE__" => context.FrontendState.ToString().ToUpperInvariant(),
            "__E_TEXT__" => context.CurrentEmulatorText,
            "__C_TEXT__" => context.CurrentCategoryText,
            "__G_ROMNAME__" => context.CurrentGameName,
            "__G_DESCRIPTION__" => context.CurrentGameDescription,
            "FRONTEND_STATE" => context.FrontendState.ToString().ToUpperInvariant(),
            "E_TEXT" => context.CurrentEmulatorText,
            "C_TEXT" => context.CurrentCategoryText,
            "G_ROMNAME" => context.CurrentGameName,
            "G_DESCRIPTION" => context.CurrentGameDescription,
            _ => string.Empty
        };
    }

    private static bool IsTruthy(string value)
    {
        string trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            return false;
        }

        if (bool.TryParse(trimmed, out bool boolValue))
        {
            return boolValue;
        }

        if (double.TryParse(trimmed, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double number))
        {
            return Math.Abs(number) > 1e-10d;
        }

        return !string.Equals(trimmed, "0", StringComparison.Ordinal);
    }
}
