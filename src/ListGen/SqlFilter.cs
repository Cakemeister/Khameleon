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
using System.Text.RegularExpressions;

namespace ListGen;

internal sealed class SqlQuery
{
    public SqlExpression? WhereExpression
    {
        get; set;
    }
    public List<SqlOrderClause> OrderClauses { get; } = [];
}

internal sealed record SqlOrderClause(string FieldName, bool Descending);

internal abstract class SqlExpression
{
    public abstract bool Evaluate(GameRecord record);
}

internal sealed class SqlBinaryExpression(SqlExpression left, SqlExpression right, bool isAnd) : SqlExpression
{
    public override bool Evaluate(GameRecord record)
        => isAnd
            ? left.Evaluate(record) && right.Evaluate(record)
            : left.Evaluate(record) || right.Evaluate(record);
}

internal sealed class SqlComparisonExpression(string fieldName, SqlComparisonOperator comparisonOperator, SqlLiteral literal) : SqlExpression
{
    private Regex? _cachedLikeRegex;

    public override bool Evaluate(GameRecord record)
    {
        string left = record.GetField(fieldName);

        return comparisonOperator switch
        {
            SqlComparisonOperator.Equal => Compare(left, literal) == 0,
            SqlComparisonOperator.NotEqual => Compare(left, literal) != 0,
            SqlComparisonOperator.Less => Compare(left, literal) < 0,
            SqlComparisonOperator.LessOrEqual => Compare(left, literal) <= 0,
            SqlComparisonOperator.Greater => Compare(left, literal) > 0,
            SqlComparisonOperator.GreaterOrEqual => Compare(left, literal) >= 0,
            SqlComparisonOperator.Like => LikeMatch(left),
            SqlComparisonOperator.NotLike => !LikeMatch(left),
            _ => false
        };
    }

    private int Compare(string left, SqlLiteral right)
    {
        if (right.IsNumeric && double.TryParse(left, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out double leftNumber))
        {
            return leftNumber.CompareTo(right.NumericValue);
        }

        return string.Compare(left, right.Text, StringComparison.OrdinalIgnoreCase);
    }

    private bool LikeMatch(string value)
    {
        _cachedLikeRegex ??= BuildLikeRegex(literal.Text);
        return _cachedLikeRegex.IsMatch(value);
    }

    private static Regex BuildLikeRegex(string pattern)
    {
        StringBuilder regexBuilder = new();
        regexBuilder.Append('^');

        foreach (char ch in pattern)
        {
            switch (ch)
            {
                case '%':
                    regexBuilder.Append(".*");
                    break;
                case '_':
                    regexBuilder.Append('.');
                    break;
                default:
                    regexBuilder.Append(Regex.Escape(ch.ToString()));
                    break;
            }
        }

        regexBuilder.Append('$');
        return new Regex(regexBuilder.ToString(), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    }
}

internal sealed class SqlLiteral(string text, bool isNumeric, double numericValue)
{
    public string Text { get; } = text;
    public bool IsNumeric { get; } = isNumeric;
    public double NumericValue { get; } = numericValue;
}

internal enum SqlComparisonOperator
{
    Equal,
    NotEqual,
    Less,
    LessOrEqual,
    Greater,
    GreaterOrEqual,
    Like,
    NotLike
}

internal enum SqlTokenKind
{
    End,
    Identifier,
    Number,
    String,
    Star,
    Comma,
    LParen,
    RParen,
    Semicolon,
    Equal,
    NotEqual,
    Less,
    LessOrEqual,
    Greater,
    GreaterOrEqual
}

internal readonly record struct SqlToken(SqlTokenKind Kind, string Text, int Position);

internal sealed class SqlFilterParser
{
    private readonly List<SqlToken> _tokens;
    private int _index;

    private SqlFilterParser(List<SqlToken> tokens)
    {
        _tokens = tokens;
    }

    public static SqlQuery Parse(string sql)
    {
        SqlFilterParser parser = new(SqlTokenizer.Tokenize(sql));
        return parser.ParseQuery();
    }

    private SqlQuery ParseQuery()
    {
        ExpectKeyword("select");
        Expect(SqlTokenKind.Star);
        ExpectKeyword("from");

        string table = ExpectIdentifier();
        if (!table.Equals("gamedata", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Unsupported table '{table}'. Only 'gamedata' is supported.");
        }

        SqlQuery query = new();

        if (MatchKeyword("where"))
        {
            query.WhereExpression = ParseExpression();
        }

        if (MatchKeyword("order"))
        {
            ExpectKeyword("by");
            do
            {
                string fieldName = ExpectIdentifier();
                bool descending = MatchKeyword("desc");
                if (!descending)
                {
                    MatchKeyword("asc");
                }

                query.OrderClauses.Add(new SqlOrderClause(fieldName, descending));
            }
            while (Match(SqlTokenKind.Comma));
        }

        while (Match(SqlTokenKind.Semicolon))
        {
        }

        Expect(SqlTokenKind.End);
        return query;
    }

    private SqlExpression ParseExpression()
    {
        SqlExpression left = ParseAndExpression();
        while (MatchKeyword("or"))
        {
            SqlExpression right = ParseAndExpression();
            left = new SqlBinaryExpression(left, right, isAnd: false);
        }

        return left;
    }

    private SqlExpression ParseAndExpression()
    {
        SqlExpression left = ParsePrimaryExpression();
        while (MatchKeyword("and"))
        {
            SqlExpression right = ParsePrimaryExpression();
            left = new SqlBinaryExpression(left, right, isAnd: true);
        }

        return left;
    }

    private SqlExpression ParsePrimaryExpression()
    {
        if (Match(SqlTokenKind.LParen))
        {
            SqlExpression expression = ParseExpression();
            Expect(SqlTokenKind.RParen);
            return expression;
        }

        return ParseComparisonExpression();
    }

    private SqlExpression ParseComparisonExpression()
    {
        string fieldName = ExpectIdentifier();

        SqlComparisonOperator op;
        if (MatchKeyword("not"))
        {
            ExpectKeyword("like");
            op = SqlComparisonOperator.NotLike;
        }
        else if (MatchKeyword("like"))
        {
            op = SqlComparisonOperator.Like;
        }
        else if (Match(SqlTokenKind.Equal))
        {
            op = SqlComparisonOperator.Equal;
        }
        else if (Match(SqlTokenKind.NotEqual))
        {
            op = SqlComparisonOperator.NotEqual;
        }
        else if (Match(SqlTokenKind.LessOrEqual))
        {
            op = SqlComparisonOperator.LessOrEqual;
        }
        else if (Match(SqlTokenKind.GreaterOrEqual))
        {
            op = SqlComparisonOperator.GreaterOrEqual;
        }
        else if (Match(SqlTokenKind.Less))
        {
            op = SqlComparisonOperator.Less;
        }
        else if (Match(SqlTokenKind.Greater))
        {
            op = SqlComparisonOperator.Greater;
        }
        else
        {
            throw new InvalidOperationException($"Expected comparison operator at position {Current.Position}");
        }

        SqlLiteral literal = ParseLiteral();
        return new SqlComparisonExpression(fieldName, op, literal);
    }

    private SqlLiteral ParseLiteral()
    {
        SqlToken token = Current;
        if (token.Kind == SqlTokenKind.String)
        {
            Advance();
            return new SqlLiteral(token.Text, isNumeric: false, numericValue: 0);
        }

        if (token.Kind == SqlTokenKind.Number)
        {
            Advance();
            bool parsed = double.TryParse(token.Text, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out double number);
            return new SqlLiteral(token.Text, parsed, parsed ? number : 0);
        }

        if (token.Kind == SqlTokenKind.Identifier)
        {
            Advance();
            return new SqlLiteral(token.Text, isNumeric: false, numericValue: 0);
        }

        throw new InvalidOperationException($"Expected literal at position {token.Position}");
    }

    private string ExpectIdentifier()
    {
        SqlToken token = Current;
        if (token.Kind != SqlTokenKind.Identifier)
        {
            throw new InvalidOperationException($"Expected identifier at position {token.Position}");
        }

        Advance();
        return token.Text;
    }

    private void ExpectKeyword(string keyword)
    {
        if (!MatchKeyword(keyword))
        {
            throw new InvalidOperationException($"Expected keyword '{keyword}' at position {Current.Position}");
        }
    }

    private SqlToken Expect(SqlTokenKind kind)
    {
        SqlToken token = Current;
        if (token.Kind != kind)
        {
            throw new InvalidOperationException($"Expected token {kind} at position {token.Position}");
        }

        Advance();
        return token;
    }

    private bool MatchKeyword(string keyword)
    {
        if (Current.Kind == SqlTokenKind.Identifier && Current.Text.Equals(keyword, StringComparison.OrdinalIgnoreCase))
        {
            Advance();
            return true;
        }

        return false;
    }

    private bool Match(SqlTokenKind kind)
    {
        if (Current.Kind == kind)
        {
            Advance();
            return true;
        }

        return false;
    }

    private SqlToken Current => _tokens[_index];

    private void Advance()
    {
        if (_index < _tokens.Count - 1)
        {
            _index++;
        }
    }
}

internal static class SqlTokenizer
{
    public static List<SqlToken> Tokenize(string sql)
    {
        List<SqlToken> tokens = [];
        int index = 0;

        while (index < sql.Length)
        {
            char ch = sql[index];

            if (char.IsWhiteSpace(ch))
            {
                index++;
                continue;
            }

            if (ch == '-' && index + 1 < sql.Length && sql[index + 1] == '-')
            {
                index += 2;
                while (index < sql.Length && sql[index] != '\n')
                {
                    index++;
                }

                continue;
            }

            if (ch == '/' && index + 1 < sql.Length && sql[index + 1] == '*')
            {
                index += 2;
                while (index + 1 < sql.Length && !(sql[index] == '*' && sql[index + 1] == '/'))
                {
                    index++;
                }

                index = Math.Min(index + 2, sql.Length);
                continue;
            }

            if (char.IsLetter(ch) || ch == '_')
            {
                int start = index;
                index++;
                while (index < sql.Length && (char.IsLetterOrDigit(sql[index]) || sql[index] == '_' || sql[index] == '.'))
                {
                    index++;
                }

                tokens.Add(new SqlToken(SqlTokenKind.Identifier, sql[start..index], start));
                continue;
            }

            if (char.IsDigit(ch) || (ch == '-' && index + 1 < sql.Length && char.IsDigit(sql[index + 1])))
            {
                int start = index;
                index++;
                while (index < sql.Length && (char.IsDigit(sql[index]) || sql[index] == '.'))
                {
                    index++;
                }

                tokens.Add(new SqlToken(SqlTokenKind.Number, sql[start..index], start));
                continue;
            }

            if (ch == '\'')
            {
                int start = index;
                index++;
                StringBuilder builder = new();

                while (index < sql.Length)
                {
                    char current = sql[index];
                    if (current == '\'')
                    {
                        if (index + 1 < sql.Length && sql[index + 1] == '\'')
                        {
                            builder.Append('\'');
                            index += 2;
                            continue;
                        }

                        index++;
                        break;
                    }

                    builder.Append(current);
                    index++;
                }

                tokens.Add(new SqlToken(SqlTokenKind.String, builder.ToString(), start));
                continue;
            }

            switch (ch)
            {
                case '*':
                    tokens.Add(new SqlToken(SqlTokenKind.Star, "*", index));
                    index++;
                    break;
                case ',':
                    tokens.Add(new SqlToken(SqlTokenKind.Comma, ",", index));
                    index++;
                    break;
                case '(':
                    tokens.Add(new SqlToken(SqlTokenKind.LParen, "(", index));
                    index++;
                    break;
                case ')':
                    tokens.Add(new SqlToken(SqlTokenKind.RParen, ")", index));
                    index++;
                    break;
                case ';':
                    tokens.Add(new SqlToken(SqlTokenKind.Semicolon, ";", index));
                    index++;
                    break;
                case '=':
                    tokens.Add(new SqlToken(SqlTokenKind.Equal, "=", index));
                    index++;
                    break;
                case '!':
                    if (index + 1 < sql.Length && sql[index + 1] == '=')
                    {
                        tokens.Add(new SqlToken(SqlTokenKind.NotEqual, "!=", index));
                        index += 2;
                        break;
                    }

                    throw new InvalidOperationException($"Unexpected token at position {index}");
                case '<':
                    if (index + 1 < sql.Length && sql[index + 1] == '=')
                    {
                        tokens.Add(new SqlToken(SqlTokenKind.LessOrEqual, "<=", index));
                        index += 2;
                    }
                    else if (index + 1 < sql.Length && sql[index + 1] == '>')
                    {
                        tokens.Add(new SqlToken(SqlTokenKind.NotEqual, "<>", index));
                        index += 2;
                    }
                    else
                    {
                        tokens.Add(new SqlToken(SqlTokenKind.Less, "<", index));
                        index++;
                    }

                    break;
                case '>':
                    if (index + 1 < sql.Length && sql[index + 1] == '=')
                    {
                        tokens.Add(new SqlToken(SqlTokenKind.GreaterOrEqual, ">=", index));
                        index += 2;
                    }
                    else
                    {
                        tokens.Add(new SqlToken(SqlTokenKind.Greater, ">", index));
                        index++;
                    }

                    break;
                default:
                    throw new InvalidOperationException($"Unexpected token '{ch}' at position {index}");
            }
        }

        tokens.Add(new SqlToken(SqlTokenKind.End, string.Empty, index));
        return tokens;
    }
}
