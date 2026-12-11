using System.Globalization;

namespace IdxMenu.Core.Search;

/// <summary>
/// Tiny recursive descent calculator (KRunner style "=2*21").
/// Supports + - * / % ^, parentheses, unary minus, ',' or '.' as decimal separator,
/// '×'/'x' and '÷' as operators, constants pi/e and common functions.
/// </summary>
public static class ExpressionEvaluator
{
    private static readonly Dictionary<string, Func<double, double>> Functions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["sqrt"] = Math.Sqrt,
        ["wurzel"] = Math.Sqrt,
        ["abs"] = Math.Abs,
        ["sin"] = Math.Sin,
        ["cos"] = Math.Cos,
        ["tan"] = Math.Tan,
        ["asin"] = Math.Asin,
        ["acos"] = Math.Acos,
        ["atan"] = Math.Atan,
        ["ln"] = Math.Log,
        ["log"] = Math.Log10,
        ["exp"] = Math.Exp,
        ["round"] = Math.Round,
        ["floor"] = Math.Floor,
        ["ceil"] = Math.Ceiling,
    };

    private static readonly Dictionary<string, double> Constants = new(StringComparer.OrdinalIgnoreCase)
    {
        ["pi"] = Math.PI,
        ["π"] = Math.PI,
        ["e"] = Math.E,
        ["tau"] = Math.Tau,
    };

    public static bool TryEvaluate(string expression, out double value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(expression)) return false;
        try
        {
            var parser = new Parser(expression);
            value = parser.ParseExpression();
            parser.SkipWhitespace();
            if (!parser.AtEnd) return false;
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>
    /// True if the text looks like a calculation the user expects to be evaluated without '=' prefix:
    /// only math characters, at least one digit and one binary operator.
    /// </summary>
    public static bool LooksLikeMath(string text)
    {
        var hasDigit = false;
        var hasOperator = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (char.IsDigit(c)) hasDigit = true;
            else if ("+*/^%×÷".Contains(c) || (c == '-' && i > 0)) hasOperator = true;
            else if (" .,()-".Contains(c)) { }
            else return false;
        }
        return hasDigit && hasOperator;
    }

    public static string Format(double value, CultureInfo culture)
    {
        if (Math.Abs(value) >= 1e15 || (Math.Abs(value) < 1e-6 && value != 0))
            return value.ToString("G12", culture);
        return Math.Round(value, 10).ToString("0.##########", culture);
    }

    private sealed class Parser(string text)
    {
        private int _pos;

        public bool AtEnd => _pos >= text.Length;

        public void SkipWhitespace()
        {
            while (_pos < text.Length && char.IsWhiteSpace(text[_pos])) _pos++;
        }

        private char Peek()
        {
            SkipWhitespace();
            return _pos < text.Length ? text[_pos] : '\0';
        }

        // expression := term (('+'|'-') term)*
        public double ParseExpression()
        {
            var value = ParseTerm();
            while (true)
            {
                var c = Peek();
                if (c == '+') { _pos++; value += ParseTerm(); }
                else if (c == '-') { _pos++; value -= ParseTerm(); }
                else return value;
            }
        }

        // term := factor (('*'|'/'|'%') factor)*
        private double ParseTerm()
        {
            var value = ParseFactor();
            while (true)
            {
                var c = Peek();
                if (c is '*' or '×' or 'x' or 'X') { _pos++; value *= ParseFactor(); }
                else if (c is '/' or '÷') { _pos++; value /= ParseFactor(); }
                else if (c == '%') { _pos++; value %= ParseFactor(); }
                else return value;
            }
        }

        // factor := unary ('^' factor)?   (right associative)
        private double ParseFactor()
        {
            var value = ParseUnary();
            if (Peek() == '^')
            {
                _pos++;
                return Math.Pow(value, ParseFactor());
            }
            return value;
        }

        private double ParseUnary()
        {
            var c = Peek();
            if (c == '-') { _pos++; return -ParseUnary(); }
            if (c == '+') { _pos++; return ParseUnary(); }
            return ParsePrimary();
        }

        private double ParsePrimary()
        {
            var c = Peek();
            if (c == '(')
            {
                _pos++;
                var value = ParseExpression();
                if (Peek() != ')') throw new FormatException("Missing )");
                _pos++;
                return value;
            }

            if (char.IsDigit(c) || c is '.' or ',') return ParseNumber();

            if (char.IsLetter(c))
            {
                var start = _pos;
                while (_pos < text.Length && char.IsLetter(text[_pos])) _pos++;
                var name = text[start.._pos];
                if (Functions.TryGetValue(name, out var fn))
                {
                    if (Peek() != '(') throw new FormatException("Function needs (");
                    return fn(ParsePrimary());
                }
                if (Constants.TryGetValue(name, out var constant)) return constant;
                throw new FormatException("Unknown identifier " + name);
            }

            throw new FormatException("Unexpected character");
        }

        private double ParseNumber()
        {
            SkipWhitespace();
            var start = _pos;
            var seenSeparator = false;
            while (_pos < text.Length)
            {
                var ch = text[_pos];
                if (char.IsDigit(ch)) { _pos++; continue; }
                if ((ch == '.' || ch == ',') && !seenSeparator) { seenSeparator = true; _pos++; continue; }
                break;
            }
            var token = text[start.._pos].Replace(',', '.');
            if (token == ".") throw new FormatException("Lonely separator");
            return double.Parse(token, NumberStyles.Float, CultureInfo.InvariantCulture);
        }
    }
}
