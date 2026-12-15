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

namespace Konfig;

internal enum ConditionJoinOperator
{
    And,
    Or
}

internal enum ConditionComparisonOperator
{
    Equals,
    NotEquals
}

internal enum ConditionVariableKind
{
    FrontendState,
    EmulatorText,
    CategoryText,
    GameRomName,
    GameDescription,
    Custom
}

internal sealed class ConditionClauseDocument
{
    public ConditionVariableKind VariableKind { get; set; } = ConditionVariableKind.FrontendState;

    public string CustomVariableName { get; set; } = string.Empty;

    public ConditionComparisonOperator ComparisonOperator { get; set; } = ConditionComparisonOperator.Equals;

    public string Value { get; set; } = string.Empty;
}

internal sealed class ConditionEditorDocument
{
    public bool UseConditionalDisplay
    {
        get; set;
    }

    public ConditionJoinOperator JoinOperator { get; set; } = ConditionJoinOperator.And;

    public List<ConditionClauseDocument> Clauses { get; set; } = [];
}

internal static class SkinConditionExpressionCodec
{
    private const string FrontendStateToken = "__FRONTEND_STATE__";
    private const string EmulatorTextToken = "__E_TEXT__";
    private const string CategoryTextToken = "__C_TEXT__";
    private const string GameRomNameToken = "__G_ROMNAME__";
    private const string GameDescriptionToken = "__G_DESCRIPTION__";

    public static ConditionEditorDocument Parse(string? expression, out bool usedFallback)
    {
        usedFallback = false;
        string text = (expression ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            return new ConditionEditorDocument();
        }

        ConditionEditorDocument document = new()
        {
            UseConditionalDisplay = true
        };

        if (!TryParseMacro(text, out MacroCall? macro) || macro is null)
        {
            usedFallback = true;
            return document;
        }

        string name = macro.Name.Trim().ToUpperInvariant();
        if (name is "AND" or "OR")
        {
            document.JoinOperator = name == "OR" ? ConditionJoinOperator.Or : ConditionJoinOperator.And;
            foreach (string argument in macro.Arguments)
            {
                if (TryParseClause(argument, out ConditionClauseDocument? clause) && clause is not null)
                {
                    document.Clauses.Add(clause);
                }
            }

            usedFallback = document.Clauses.Count == 0;
            return document;
        }

        if (TryParseClause(text, out ConditionClauseDocument? singleClause) && singleClause is not null)
        {
            document.Clauses.Add(singleClause);
            return document;
        }

        usedFallback = true;
        return document;
    }

    public static string Build(ConditionEditorDocument? document)
    {
        if (document is null || !document.UseConditionalDisplay)
        {
            return string.Empty;
        }

        List<ConditionClauseDocument> clauses = document.Clauses
            .Where(static clause => !string.IsNullOrWhiteSpace(clause.Value))
            .ToList();
        if (clauses.Count == 0)
        {
            return string.Empty;
        }

        List<string> clauseExpressions = [];
        foreach (ConditionClauseDocument clause in clauses)
        {
            string variableToken = ResolveVariableToken(clause);
            string literalValue = QuoteLiteral(clause.Value);
            string equalExpression = $"$(eq,$(getvar,{variableToken}),{literalValue})";
            string clauseExpression = clause.ComparisonOperator == ConditionComparisonOperator.NotEquals
                ? $"$(=,{equalExpression},0)"
                : equalExpression;
            clauseExpressions.Add(clauseExpression);
        }

        if (clauseExpressions.Count == 1)
        {
            return clauseExpressions[0];
        }

        string joinName = document.JoinOperator == ConditionJoinOperator.Or ? "or" : "and";
        return $"$({joinName},{string.Join(",", clauseExpressions)})";
    }

    public static ConditionClauseDocument CreateDefaultClause()
        => new()
        {
            VariableKind = ConditionVariableKind.FrontendState,
            ComparisonOperator = ConditionComparisonOperator.Equals,
            Value = "NORMAL"
        };

    private static bool TryParseClause(string rawExpression, out ConditionClauseDocument? clause)
    {
        clause = null;
        if (!TryParseMacro(rawExpression, out MacroCall? macro) || macro is null)
        {
            return false;
        }

        string functionName = macro.Name.Trim().ToUpperInvariant();
        if (functionName == "EQ" && macro.Arguments.Count >= 2)
        {
            if (!TryParseVariable(macro.Arguments[0], out ConditionVariableKind kind, out string customVariable))
            {
                return false;
            }

            clause = new ConditionClauseDocument
            {
                VariableKind = kind,
                CustomVariableName = customVariable,
                ComparisonOperator = ConditionComparisonOperator.Equals,
                Value = DecodeLiteral(macro.Arguments[1])
            };
            return true;
        }

        if (functionName == "!=" && macro.Arguments.Count >= 2)
        {
            if (!TryParseVariable(macro.Arguments[0], out ConditionVariableKind kind, out string customVariable))
            {
                return false;
            }

            clause = new ConditionClauseDocument
            {
                VariableKind = kind,
                CustomVariableName = customVariable,
                ComparisonOperator = ConditionComparisonOperator.NotEquals,
                Value = DecodeLiteral(macro.Arguments[1])
            };
            return true;
        }

        if (functionName == "=" && macro.Arguments.Count == 2 && IsZeroLiteral(macro.Arguments[1]))
        {
            if (!TryParseMacro(macro.Arguments[0], out MacroCall? inner) || inner is null)
            {
                return false;
            }

            if (!string.Equals(inner.Name.Trim(), "EQ", StringComparison.OrdinalIgnoreCase) || inner.Arguments.Count < 2)
            {
                return false;
            }

            if (!TryParseVariable(inner.Arguments[0], out ConditionVariableKind kind, out string customVariable))
            {
                return false;
            }

            clause = new ConditionClauseDocument
            {
                VariableKind = kind,
                CustomVariableName = customVariable,
                ComparisonOperator = ConditionComparisonOperator.NotEquals,
                Value = DecodeLiteral(inner.Arguments[1])
            };
            return true;
        }

        return false;
    }

    private static bool TryParseVariable(string rawArgument, out ConditionVariableKind kind, out string customVariable)
    {
        kind = ConditionVariableKind.Custom;
        customVariable = string.Empty;

        if (!TryParseMacro(rawArgument, out MacroCall? macro) || macro is null)
        {
            return false;
        }

        if (!string.Equals(macro.Name.Trim(), "GETVAR", StringComparison.OrdinalIgnoreCase) || macro.Arguments.Count == 0)
        {
            return false;
        }

        string token = DecodeLiteral(macro.Arguments[0]).Trim();
        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        string normalized = NormalizeVariableToken(token);
        kind = normalized switch
        {
            FrontendStateToken => ConditionVariableKind.FrontendState,
            EmulatorTextToken => ConditionVariableKind.EmulatorText,
            CategoryTextToken => ConditionVariableKind.CategoryText,
            GameRomNameToken => ConditionVariableKind.GameRomName,
            GameDescriptionToken => ConditionVariableKind.GameDescription,
            _ => ConditionVariableKind.Custom
        };

        if (kind == ConditionVariableKind.Custom)
        {
            customVariable = token;
        }

        return true;
    }

    private static string ResolveVariableToken(ConditionClauseDocument clause)
    {
        if (clause.VariableKind == ConditionVariableKind.Custom)
        {
            string custom = (clause.CustomVariableName ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(custom))
            {
                return custom;
            }
        }

        return clause.VariableKind switch
        {
            ConditionVariableKind.FrontendState => FrontendStateToken,
            ConditionVariableKind.EmulatorText => EmulatorTextToken,
            ConditionVariableKind.CategoryText => CategoryTextToken,
            ConditionVariableKind.GameRomName => GameRomNameToken,
            ConditionVariableKind.GameDescription => GameDescriptionToken,
            _ => FrontendStateToken
        };
    }

    private static bool TryParseMacro(string value, out MacroCall? call)
    {
        call = null;
        string text = (value ?? string.Empty).Trim();
        if (text.Length < 4 || !text.StartsWith("$(", StringComparison.Ordinal) || !text.EndsWith(")", StringComparison.Ordinal))
        {
            return false;
        }

        if (!TryReadMacro(text, 0, out MacroCall? parsed, out int nextIndex) || parsed is null)
        {
            return false;
        }

        if (nextIndex != text.Length)
        {
            return false;
        }

        call = parsed;
        return true;
    }

    private static bool TryReadMacro(string text, int startIndex, out MacroCall? call, out int nextIndex)
    {
        call = null;
        nextIndex = startIndex;

        if (startIndex + 1 >= text.Length || text[startIndex] != '$' || text[startIndex + 1] != '(')
        {
            return false;
        }

        List<string> pieces = [];
        StringBuilder current = new();
        int depth = 0;
        bool inQuotes = false;
        int index = startIndex + 2;
        for (; index < text.Length; index++)
        {
            char ch = text[index];
            if (ch == '"')
            {
                if (inQuotes && index + 1 < text.Length && text[index + 1] == '"')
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
                if (ch == '$' && index + 1 < text.Length && text[index + 1] == '(')
                {
                    depth += 1;
                    current.Append("$(");
                    index += 1;
                    continue;
                }

                if (ch == ')')
                {
                    if (depth == 0)
                    {
                        pieces.Add(current.ToString().Trim());
                        current.Clear();
                        break;
                    }

                    depth -= 1;
                    current.Append(ch);
                    continue;
                }

                if (ch == ',' && depth == 0)
                {
                    pieces.Add(current.ToString().Trim());
                    current.Clear();
                    continue;
                }
            }

            current.Append(ch);
        }

        if (index >= text.Length || text[index] != ')' || pieces.Count == 0)
        {
            return false;
        }

        nextIndex = index + 1;
        string functionName = pieces[0];
        if (string.IsNullOrWhiteSpace(functionName))
        {
            return false;
        }

        call = new MacroCall(functionName, pieces.Skip(1).ToList());
        return true;
    }

    private static string QuoteLiteral(string value)
    {
        string escaped = (value ?? string.Empty).Replace("\"", "\"\"", StringComparison.Ordinal);
        return "\"" + escaped + "\"";
    }

    private static string DecodeLiteral(string value)
    {
        string text = (value ?? string.Empty).Trim();
        if (text.Length >= 2 && text[0] == '"' && text[^1] == '"')
        {
            string inner = text.Substring(1, text.Length - 2);
            return inner.Replace("\"\"", "\"", StringComparison.Ordinal);
        }

        return text;
    }

    private static bool IsZeroLiteral(string value)
    {
        string text = DecodeLiteral(value);
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
        {
            return Math.Abs(parsed) < 1e-10d;
        }

        return false;
    }

    private static string NormalizeVariableToken(string token)
    {
        string text = (token ?? string.Empty).Trim().ToUpperInvariant();
        return text switch
        {
            "FRONTEND_STATE" => FrontendStateToken,
            "E_TEXT" => EmulatorTextToken,
            "C_TEXT" => CategoryTextToken,
            "G_ROMNAME" => GameRomNameToken,
            "G_DESCRIPTION" => GameDescriptionToken,
            _ => text
        };
    }

    private sealed class MacroCall(string name, List<string> arguments)
    {
        public string Name { get; } = name;

        public List<string> Arguments { get; } = arguments;
    }
}
