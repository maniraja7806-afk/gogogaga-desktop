using System.Globalization;

namespace GogoGaga.Core.Utilities;

public static class ScientificCalculatorEngine
{
    private enum TokenType { Number, Operator, Function, LeftParen, RightParen }

    private sealed record Token(TokenType Type, string Text, double Value = 0);

    public static (bool Success, double Result, string Display, string? Error) Evaluate(string expression, bool useDegrees = true)
    {
        if (string.IsNullOrWhiteSpace(expression))
            return (false, 0, "0", "Empty expression");

        try
        {
            var tokens = Tokenize(expression);
            var rpn = ToRpn(tokens);
            var result = EvalRpn(rpn, useDegrees);
            if (double.IsNaN(result) || double.IsInfinity(result))
                return (false, result, "Undefined", "Math error (division by zero or out of domain)");

            var display = Math.Abs(result) < 1e-12 ? "0" : result.ToString("G12", CultureInfo.InvariantCulture);
            return (true, result, display, null);
        }
        catch (Exception ex)
        {
            return (false, 0, "Error", ex.Message);
        }
    }

    private static List<Token> Tokenize(string expr)
    {
        var tokens = new List<Token>();
        int i = 0;
        var s = expr.Replace("×", "*").Replace("÷", "/").Replace("−", "-").Replace("π", "pi");

        while (i < s.Length)
        {
            char c = s[i];
            if (char.IsWhiteSpace(c)) { i++; continue; }

            if (char.IsDigit(c) || c == '.')
            {
                int start = i;
                while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++;
                var numStr = s[start..i];
                if (!double.TryParse(numStr, NumberStyles.Float, CultureInfo.InvariantCulture, out var val))
                    throw new FormatException($"Invalid number: {numStr}");
                tokens.Add(new Token(TokenType.Number, numStr, val));
                continue;
            }

            if (char.IsLetter(c))
            {
                int start = i;
                while (i < s.Length && char.IsLetter(s[i])) i++;
                var word = s[start..i].ToLowerInvariant();
                if (word == "pi")
                    tokens.Add(new Token(TokenType.Number, "pi", Math.PI));
                else if (word == "e")
                    tokens.Add(new Token(TokenType.Number, "e", Math.E));
                else
                    tokens.Add(new Token(TokenType.Function, word));
                continue;
            }

            if (c == '(') { tokens.Add(new Token(TokenType.LeftParen, "(")); i++; continue; }
            if (c == ')') { tokens.Add(new Token(TokenType.RightParen, ")")); i++; continue; }

            if (c == '-' && (tokens.Count == 0 || tokens[^1].Type is TokenType.Operator or TokenType.LeftParen or TokenType.Function))
            {
                tokens.Add(new Token(TokenType.Function, "neg"));
                i++;
                continue;
            }

            if (c is '+' or '-' or '*' or '/' or '^' or '%' or '!')
            {
                tokens.Add(new Token(TokenType.Operator, c.ToString()));
                i++;
                continue;
            }

            throw new FormatException($"Unexpected character '{c}'");
        }

        return tokens;
    }

    private static int Precedence(string op) => op switch
    {
        "+" or "-" => 1,
        "*" or "/" or "%" => 2,
        "^" => 3,
        "!" => 4,
        _ => 0
    };

    private static bool IsRightAssociative(string op) => op == "^";

    private static List<Token> ToRpn(List<Token> tokens)
    {
        var output = new List<Token>();
        var stack = new Stack<Token>();

        foreach (var tok in tokens)
        {
            switch (tok.Type)
            {
                case TokenType.Number:
                    output.Add(tok);
                    break;
                case TokenType.Function:
                    stack.Push(tok);
                    break;
                case TokenType.Operator:
                    if (tok.Text == "!")
                    {
                        output.Add(tok);
                        break;
                    }
                    while (stack.Count > 0 &&
                           ((stack.Peek().Type == TokenType.Operator &&
                             (Precedence(stack.Peek().Text) > Precedence(tok.Text) ||
                              (Precedence(stack.Peek().Text) == Precedence(tok.Text) && !IsRightAssociative(tok.Text)))) ||
                            stack.Peek().Type == TokenType.Function))
                    {
                        output.Add(stack.Pop());
                    }
                    stack.Push(tok);
                    break;
                case TokenType.LeftParen:
                    stack.Push(tok);
                    break;
                case TokenType.RightParen:
                    while (stack.Count > 0 && stack.Peek().Type != TokenType.LeftParen)
                        output.Add(stack.Pop());
                    if (stack.Count == 0) throw new FormatException("Mismatched parentheses");
                    stack.Pop();
                    if (stack.Count > 0 && stack.Peek().Type == TokenType.Function)
                        output.Add(stack.Pop());
                    break;
            }
        }

        while (stack.Count > 0)
        {
            var top = stack.Pop();
            if (top.Type == TokenType.LeftParen) throw new FormatException("Mismatched parentheses");
            output.Add(top);
        }

        return output;
    }

    private static double EvalRpn(List<Token> rpn, bool useDegrees)
    {
        var stack = new Stack<double>();
        double AngleToRad(double x) => useDegrees ? x * Math.PI / 180.0 : x;

        foreach (var tok in rpn)
        {
            if (tok.Type == TokenType.Number)
            {
                stack.Push(tok.Value);
            }
            else if (tok.Type == TokenType.Function)
            {
                if (stack.Count < 1) throw new FormatException($"Missing operand for {tok.Text}");
                var a = stack.Pop();
                stack.Push(tok.Text switch
                {
                    "neg" => -a,
                    "sin" => Math.Sin(AngleToRad(a)),
                    "cos" => Math.Cos(AngleToRad(a)),
                    "tan" => Math.Tan(AngleToRad(a)),
                    "sqrt" => a < 0 ? double.NaN : Math.Sqrt(a),
                    "abs" => Math.Abs(a),
                    "log" => a <= 0 ? double.NaN : Math.Log10(a),
                    "ln" => a <= 0 ? double.NaN : Math.Log(a),
                    "exp" => Math.Exp(a),
                    _ => throw new FormatException($"Unknown function '{tok.Text}'")
                });
            }
            else if (tok.Type == TokenType.Operator)
            {
                if (tok.Text == "!")
                {
                    if (stack.Count < 1) throw new FormatException("Missing operand for !");
                    var n = stack.Pop();
                    if (n < 0 || n > 170 || Math.Abs(n - Math.Round(n)) > 1e-9)
                        throw new ArgumentException("Factorial requires integer 0..170");
                    double f = 1;
                    for (int k = 2; k <= (int)Math.Round(n); k++) f *= k;
                    stack.Push(f);
                    continue;
                }

                if (stack.Count < 2) throw new FormatException($"Missing operands for {tok.Text}");
                var b = stack.Pop();
                var a = stack.Pop();
                stack.Push(tok.Text switch
                {
                    "+" => a + b,
                    "-" => a - b,
                    "*" => a * b,
                    "/" => b == 0 ? double.NaN : a / b,
                    "%" => b == 0 ? double.NaN : a % b,
                    "^" => Math.Pow(a, b),
                    _ => throw new FormatException($"Unknown operator '{tok.Text}'")
                });
            }
        }

        if (stack.Count != 1) throw new FormatException("Invalid expression");
        return stack.Pop();
    }
}
