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
        if (_calculatorIcon != null)
            return _calculatorIcon;

        // Create calculator icon from your custom SVG
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(
            20, 20, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        var visual = new System.Windows.Media.DrawingVisual();

        using (var context = visual.RenderOpen())
        {
            // Scale from 24x24 to 20x20
            var scale = 20.0 / 24.0;

            // Calculator body (rounded rectangle)
            var bodyBrush = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(66, 165, 245)); // Material blue
            var bodyPen = new System.Windows.Media.Pen(
                new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0, 122, 204)), 1.2);

            var bodyRect = new Rect(1 * scale, 1 * scale, 22 * scale, 22 * scale);
            context.DrawRoundedRectangle(bodyBrush, bodyPen, bodyRect, 2, 2);

            // Calculator buttons/symbols (white lines from your SVG)
            var pen = new System.Windows.Media.Pen(System.Windows.Media.Brushes.White, 1.2);

            // Top buttons (15, 17, 19 y=7)
            context.DrawLine(pen, new System.Windows.Point(15 * scale, 7 * scale), 
                new System.Windows.Point(19 * scale, 7 * scale));

            // Middle buttons (y=15.5)
            context.DrawLine(pen, new System.Windows.Point(15 * scale, 15.5 * scale), 
                new System.Windows.Point(19 * scale, 15.5 * scale));

            // Bottom buttons (y=18.5)
            context.DrawLine(pen, new System.Windows.Point(15 * scale, 18.5 * scale), 
                new System.Windows.Point(19 * scale, 18.5 * scale));

            // Plus sign (left side)
            context.DrawLine(pen, new System.Windows.Point(5 * scale, 7 * scale), 
                new System.Windows.Point(9 * scale, 7 * scale));
            context.DrawLine(pen, new System.Windows.Point(7 * scale, 5 * scale), 
                new System.Windows.Point(7 * scale, 9 * scale));

            // X symbol (bottom left)
            context.DrawLine(pen, new System.Windows.Point(5.6 * scale, 15.6 * scale), 
                new System.Windows.Point(8.4 * scale, 18.4 * scale));
            context.DrawLine(pen, new System.Windows.Point(5.6 * scale, 18.4 * scale), 
                new System.Windows.Point(8.4 * scale, 15.6 * scale));
        }

        bitmap.Render(visual);
        bitmap.Freeze();

        _calculatorIcon = bitmap;
        return _calculatorIcon;
    }
}
