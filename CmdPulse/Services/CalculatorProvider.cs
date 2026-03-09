using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;

namespace CmdPulse.Services;

/// <summary>
/// High-performance calculator provider - evaluates mathematical expressions
/// Optimized for speed and minimal memory usage
/// </summary>
public class CalculatorProvider : ISearchProvider
{
    public string Name => "Calculator";
    public int Priority => 200; // Fourth priority - after folders

    // Matches expressions like: 2+2, 10*5, 100/4, 2^3, 3.14*2
    private static readonly Regex CalculatorPattern = new Regex(
        @"^[\d\s\+\-\*\/\(\)\.\^%]+$",
        RegexOptions.Compiled
    );

    public bool CanHandle(string query)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Length < 2)
            return false;

        // Must contain at least one operator
        if (!query.Any(c => "+-*/%^".Contains(c)))
            return false;

        // Must match calculator pattern
        return CalculatorPattern.IsMatch(query);
    }

    public Task<IEnumerable<SearchResult>> SearchAsync(string query, CancellationToken cancellationToken = default)
    {
        try
        {
            var expression = query.Trim();
            var result = Evaluate(expression);

            if (result.HasValue)
            {
                var resultStr = FormatResult(result.Value);

                var searchResult = new SearchResult(
                    Title: $"= {resultStr}",
                    Subtitle: $"{query} = {resultStr} (Press Enter to copy)",
                    Path: resultStr,
                    Type: SearchResultType.Command,
                    ExecuteAction: () => CopyToClipboard(resultStr),
                    Icon: CreateCalculatorIcon()
                );

                return Task.FromResult<IEnumerable<SearchResult>>(new[] { searchResult });
            }
        }
        catch
        {
            // Invalid expression
        }

        return Task.FromResult(Enumerable.Empty<SearchResult>());
    }

    private double? Evaluate(string expression)
    {
        try
        {
            // Remove all whitespace for faster parsing
            expression = new string(expression.Where(c => !char.IsWhiteSpace(c)).ToArray());

            int pos = 0;
            return ParseExpression(expression, ref pos);
        }
        catch
        {
            return null;
        }
    }

    // Recursive descent parser - very fast and memory efficient
    private double ParseExpression(string expr, ref int pos)
    {
        var left = ParseTerm(expr, ref pos);

        while (pos < expr.Length)
        {
            char op = expr[pos];
            if (op != '+' && op != '-') break;

            pos++; // consume operator
            var right = ParseTerm(expr, ref pos);
            left = op == '+' ? left + right : left - right;
        }

        return left;
    }

    private double ParseTerm(string expr, ref int pos)
    {
        var left = ParseExponent(expr, ref pos);

        while (pos < expr.Length)
        {
            char op = expr[pos];
            if (op != '*' && op != '/' && op != '%') break;

            pos++; // consume operator
            var right = ParseExponent(expr, ref pos);

            left = op switch
            {
                '*' => left * right,
                '/' => left / right,
                '%' => left % right,
                _ => left
            };
        }

        return left;
    }

    private double ParseExponent(string expr, ref int pos)
    {
        var left = ParseFactor(expr, ref pos);

        if (pos < expr.Length && expr[pos] == '^')
        {
            pos++; // consume ^
            var right = ParseExponent(expr, ref pos); // right associative
            left = Math.Pow(left, right);
        }

        return left;
    }

    private double ParseFactor(string expr, ref int pos)
    {
        // Handle negative numbers
        if (pos < expr.Length && expr[pos] == '-')
        {
            pos++;
            return -ParseFactor(expr, ref pos);
        }

        // Handle positive sign
        if (pos < expr.Length && expr[pos] == '+')
        {
            pos++;
            return ParseFactor(expr, ref pos);
        }

        // Handle parentheses
        if (pos < expr.Length && expr[pos] == '(')
        {
            pos++; // consume (
            var result = ParseExpression(expr, ref pos);
            if (pos < expr.Length && expr[pos] == ')')
                pos++; // consume )
            return result;
        }

        // Parse number (integer or decimal)
        return ParseNumber(expr, ref pos);
    }

    private double ParseNumber(string expr, ref int pos)
    {
        int start = pos;

        // Read digits and decimal point
        while (pos < expr.Length && (char.IsDigit(expr[pos]) || expr[pos] == '.'))
        {
            pos++;
        }

        var numberStr = expr.Substring(start, pos - start);
        return double.Parse(numberStr, CultureInfo.InvariantCulture);
    }

    private string FormatResult(double value)
    {
        // Handle special values
        if (double.IsInfinity(value)) return "∞";
        if (double.IsNaN(value)) return "Error";

        // Handle very large or very small numbers
        if (Math.Abs(value) > 1e10 || (Math.Abs(value) < 1e-4 && value != 0))
        {
            return value.ToString("E2", CultureInfo.InvariantCulture);
        }

        // Check if it's effectively an integer
        if (Math.Abs(value % 1) < 1e-10)
        {
            return value.ToString("F0", CultureInfo.InvariantCulture);
        }

        // Show up to 10 decimal places, remove trailing zeros
        var formatted = value.ToString("0.##########", CultureInfo.InvariantCulture);
        return formatted;
    }

    private void CopyToClipboard(string text)
    {
        try
        {
            Clipboard.SetText(text);
        }
        catch
        {
            // Clipboard access failed
        }
    }

    private static System.Windows.Media.ImageSource? _calculatorIcon;

    private System.Windows.Media.ImageSource CreateCalculatorIcon()
    {
        return _calculatorIcon ??= FluentIconFactory.Create("Calculator24", 20);
    }
}
