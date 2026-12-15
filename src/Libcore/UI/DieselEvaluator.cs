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
using System.Globalization;
using System.Text;

namespace Khameleon.LibCore.UI;

/// <summary>
/// DIESEL (Dumb Interpretively Evaluated String Expression Language) evaluator.
/// Ported from legacy libcore/diesel.cpp for skin condition evaluation.
/// </summary>
internal sealed class DieselEvaluator
{
    private const int MaxDepth = 32;
    private const double NumberEpsilon = 1e-10d;

    private readonly Func<string, string> _variableResolver;
    private readonly Dictionary<string, string> _variables = new(StringComparer.OrdinalIgnoreCase);

    public DieselEvaluator(Func<string, string> variableResolver)
    {
        _variableResolver = variableResolver;
    }

    public string Evaluate(string expression)
    {
        return Expand(expression ?? string.Empty, depth: 0);
    }

    private string Expand(string input, int depth)
    {
        if (depth > MaxDepth || string.IsNullOrEmpty(input))
        {
            return string.Empty;
        }

        StringBuilder output = new(input.Length);
        int index = 0;
        while (index < input.Length)
        {
            char current = input[index];
            if (current == '"')
            {
                index += 1;
                while (index < input.Length)
                {
                    char quoted = input[index];
                    if (quoted == '"')
                    {
                        if (index + 1 < input.Length && input[index + 1] == '"')
                        {
                            output.Append('"');
                            index += 2;
                            continue;
                        }

                        index += 1;
                        break;
                    }

                    output.Append(quoted);
                    index += 1;
                }

                continue;
            }

            if (current == '$' && index + 1 < input.Length && input[index + 1] == '(')
            {
                if (TryReadMacroBody(input, index, out string macroBody, out int nextIndex))
                {
                    output.Append(EvaluateMacro(macroBody, depth + 1));
                    index = nextIndex;
                    continue;
                }

                output.Append("$?");
                break;
            }

            output.Append(current);
            index += 1;
        }

        return output.ToString();
    }

    private static bool TryReadMacroBody(string input, int startIndex, out string body, out int nextIndex)
    {
        int index = startIndex + 2;
        int nesting = 1;
        bool inQuotes = false;

        while (index < input.Length)
        {
            char current = input[index];
            if (current == '"')
            {
                if (inQuotes && index + 1 < input.Length && input[index + 1] == '"')
                {
                    index += 2;
                    continue;
                }

                inQuotes = !inQuotes;
                index += 1;
                continue;
            }

            if (!inQuotes)
            {
                if (current == '(')
                {
                    nesting += 1;
                }
                else if (current == ')')
                {
                    nesting -= 1;
                    if (nesting == 0)
                    {
                        int bodyStart = startIndex + 2;
                        body = input.Substring(bodyStart, index - bodyStart);
                        nextIndex = index + 1;
                        return true;
                    }
                }
            }

            index += 1;
        }

        body = string.Empty;
        nextIndex = input.Length;
        return false;
    }

    private string EvaluateMacro(string body, int depth)
    {
        List<string> tokens = SplitTopLevel(body);
        if (tokens.Count == 0)
        {
            return string.Empty;
        }

        string function = tokens[0].Trim();
        List<string> args = tokens.Skip(1).ToList();
        string key = function.ToUpperInvariant();

        return key switch
        {
            "+" => EvaluateNumericFold(args, depth, static (left, right) => left + right, 0.0d),
            "-" => EvaluateNumericFold(args, depth, static (left, right) => left - right, 0.0d),
            "*" => EvaluateNumericFold(args, depth, static (left, right) => left * right, 1.0d),
            "/" => EvaluateNumericFold(args, depth, static (left, right) => left / right, 1.0d),
            "=" => EvaluateNumericComparison(args, depth, static (left, right) => Math.Abs(left - right) < NumberEpsilon),
            "!=" => EvaluateNumericComparison(args, depth, static (left, right) => Math.Abs(left - right) >= NumberEpsilon),
            "LT" => EvaluateNumericComparison(args, depth, static (left, right) => left < right),
            "GT" => EvaluateNumericComparison(args, depth, static (left, right) => left > right),
            "LTE" => EvaluateNumericComparison(args, depth, static (left, right) => left <= right),
            "GTE" => EvaluateNumericComparison(args, depth, static (left, right) => left >= right),
            "AND" => EvaluateBitwiseFold(args, depth, static (left, right) => left & right),
            "OR" => EvaluateBitwiseFold(args, depth, static (left, right) => left | right),
            "XOR" => EvaluateBitwiseFold(args, depth, static (left, right) => left ^ right),
            "EQ" => EvaluateStringEqual(args, depth),
            "EVAL" => EvaluateEval(args, depth),
            "FIX" => EvaluateFix(args, depth),
            "IF" => EvaluateIf(args, depth),
            "INDEX" => EvaluateIndex(args, depth),
            "NTH" => EvaluateNth(args, depth),
            "STRFILL" => EvaluateStrFill(args, depth),
            "STRLEN" => EvaluateStrLen(args, depth),
            "SUBSTR" => EvaluateSubStr(args, depth),
            "UPPER" => EvaluateUpper(args, depth),
            "GETVAR" => EvaluateGetVar(args, depth),
            "SETVAR" => EvaluateSetVar(args, depth),
            "GETENV" => EvaluateGetEnv(args, depth),
            "TIME" => DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
            _ => $"$({function})??"
        };
    }

    private static List<string> SplitTopLevel(string value)
    {
        List<string> result = [];
        StringBuilder current = new();
        int depth = 0;
        bool inQuotes = false;

        for (int index = 0; index < value.Length; index++)
        {
            char ch = value[index];
            if (ch == '"')
            {
                if (inQuotes && index + 1 < value.Length && value[index + 1] == '"')
                {
                    current.Append("\"\"");
                    index += 1;
                    continue;
                }

                inQuotes = !inQuotes;
                current.Append(ch);
                continue;
            }

            if (!inQuotes)
            {
                if (ch == '(')
                {
                    depth += 1;
                }
                else if (ch == ')')
                {
                    depth = Math.Max(0, depth - 1);
                }
                else if (ch == ',' && depth == 0)
                {
                    result.Add(current.ToString());
                    current.Clear();
                    continue;
                }
            }

            current.Append(ch);
        }

        result.Add(current.ToString());
        return result;
    }

    private string EvaluateNumericFold(List<string> args, int depth, Func<double, double, double> operation, double emptyValue)
    {
        if (args.Count == 0)
        {
            return FormatReal(emptyValue);
        }

        double value = EvaluateNumber(args[0], depth);
        for (int index = 1; index < args.Count; index++)
        {
            value = operation(value, EvaluateNumber(args[index], depth));
        }

        return FormatReal(value);
    }

    private string EvaluateNumericComparison(List<string> args, int depth, Func<double, double, bool> comparison)
    {
        if (args.Count != 2)
        {
            return "0";
        }

        double left = EvaluateNumber(args[0], depth);
        double right = EvaluateNumber(args[1], depth);
        return comparison(left, right) ? "1" : "0";
    }

    private string EvaluateBitwiseFold(List<string> args, int depth, Func<int, int, int> operation)
    {
        if (args.Count == 0)
        {
            return "0";
        }

        int result = (int)Math.Truncate(EvaluateNumber(args[0], depth));
        for (int index = 1; index < args.Count; index++)
        {
            int arg = (int)Math.Truncate(EvaluateNumber(args[index], depth));
            result = operation(result, arg);
        }

        return result.ToString(CultureInfo.InvariantCulture);
    }

    private string EvaluateStringEqual(List<string> args, int depth)
    {
        if (args.Count != 2)
        {
            return "0";
        }

        string left = Expand(args[0], depth);
        string right = Expand(args[1], depth);
        return string.Equals(left, right, StringComparison.Ordinal) ? "1" : "0";
    }

    private string EvaluateEval(List<string> args, int depth)
    {
        if (args.Count < 1)
        {
            return string.Empty;
        }

        string expression = Expand(args[0], depth);
        return Expand(expression, depth + 1);
    }

    private string EvaluateFix(List<string> args, int depth)
    {
        if (args.Count < 1)
        {
            return "0";
        }

        int fixedValue = (int)Math.Truncate(EvaluateNumber(args[0], depth));
        return fixedValue.ToString(CultureInfo.InvariantCulture);
    }

    private string EvaluateIf(List<string> args, int depth)
    {
        if (args.Count < 3)
        {
            return string.Empty;
        }

        bool conditionTrue = IsTruthy(Expand(args[0], depth));
        return conditionTrue
            ? Expand(args[1], depth)
            : Expand(args[2], depth);
    }

    private string EvaluateIndex(List<string> args, int depth)
    {
        if (args.Count < 2)
        {
            return string.Empty;
        }

        int which = (int)Math.Truncate(EvaluateNumber(args[0], depth));
        string list = Expand(args[1], depth);
        if (which < 0)
        {
            return string.Empty;
        }

        string[] parts = list.Split(',');
        return which < parts.Length ? parts[which] : string.Empty;
    }

    private string EvaluateNth(List<string> args, int depth)
    {
        if (args.Count < 2)
        {
            return string.Empty;
        }

        int which = (int)Math.Truncate(EvaluateNumber(args[0], depth));
        int selectedArg = which + 1;
        if (selectedArg < 1 || selectedArg >= args.Count)
        {
            return string.Empty;
        }

        return Expand(args[selectedArg], depth);
    }

    private string EvaluateStrFill(List<string> args, int depth)
    {
        if (args.Count < 2)
        {
            return string.Empty;
        }

        string value = Expand(args[0], depth);
        int copies = Math.Clamp((int)Math.Truncate(EvaluateNumber(args[1], depth)), 0, 8192);
        if (copies == 0 || value.Length == 0)
        {
            return string.Empty;
        }

        StringBuilder result = new(value.Length * copies);
        for (int index = 0; index < copies; index++)
        {
            result.Append(value);
        }

        return result.ToString();
    }

    private string EvaluateStrLen(List<string> args, int depth)
    {
        if (args.Count < 1)
        {
            return "0";
        }

        return Expand(args[0], depth).Length.ToString(CultureInfo.InvariantCulture);
    }

    private string EvaluateSubStr(List<string> args, int depth)
    {
        if (args.Count < 2)
        {
            return string.Empty;
        }

        string value = Expand(args[0], depth);
        int start = Math.Max(1, (int)Math.Truncate(EvaluateNumber(args[1], depth)));
        int startIndex = start - 1;
        if (startIndex >= value.Length)
        {
            return string.Empty;
        }

        int length = args.Count >= 3
            ? Math.Max(0, (int)Math.Truncate(EvaluateNumber(args[2], depth)))
            : value.Length - startIndex;
        length = Math.Min(length, value.Length - startIndex);
        return length <= 0 ? string.Empty : value.Substring(startIndex, length);
    }

    private string EvaluateUpper(List<string> args, int depth)
    {
        if (args.Count < 1)
        {
            return string.Empty;
        }

        return Expand(args[0], depth).ToUpperInvariant();
    }

    private string EvaluateGetVar(List<string> args, int depth)
    {
        if (args.Count < 1)
        {
            return string.Empty;
        }

        string variableName = Expand(args[0], depth).Trim();
        if (_variables.TryGetValue(variableName, out string? localValue))
        {
            return localValue;
        }

        return _variableResolver(variableName) ?? string.Empty;
    }

    private string EvaluateSetVar(List<string> args, int depth)
    {
        if (args.Count < 2)
        {
            return string.Empty;
        }

        string variableName = Expand(args[0], depth).Trim();
        string value = Expand(args[1], depth);
        _variables[variableName] = value;
        return value;
    }

    private static string EvaluateGetEnv(List<string> args, int depth)
    {
        if (args.Count < 1)
        {
            return string.Empty;
        }

        string variableName = args[0].Trim();
        return Environment.GetEnvironmentVariable(variableName) ?? string.Empty;
    }

    private double EvaluateNumber(string argument, int depth)
    {
        string evaluated = Expand(argument, depth).Trim();
        if (double.TryParse(evaluated, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out double value))
        {
            return value;
        }

        return 0.0d;
    }

    private static string FormatReal(double value)
    {
        if (!double.IsFinite(value))
        {
            return "0";
        }

        string text = value.ToString("G15", CultureInfo.InvariantCulture);
        if (text.Contains('.', StringComparison.Ordinal))
        {
            text = text.TrimEnd('0').TrimEnd('.');
        }

        return text.Length == 0 ? "0" : text;
    }

    private static bool IsTruthy(string value)
    {
        string trimmed = (value ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return false;
        }

        if (bool.TryParse(trimmed, out bool boolValue))
        {
            return boolValue;
        }

        if (double.TryParse(trimmed, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out double numericValue))
        {
            return Math.Abs(numericValue) > NumberEpsilon;
        }

        return !string.Equals(trimmed, "0", StringComparison.Ordinal);
    }
}
