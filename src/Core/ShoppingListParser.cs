using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Ryutsu.Core;

/// <summary>
/// Parses the pasted shopping list. Mirrors the original Ryutsu parser so the same
/// clipboard text works in the plugin.
/// <code>
/// 4x Claro Walnut Lumber
/// - 10 Hoptrap Leaf
/// 8 × Effervescent Water
/// 5 Ra'Kaznar Ingot
/// Titanium Gold Nugget      (quantity 1)
/// </code>
/// </summary>
internal static partial class ShoppingListParser
{
    public const int MaxLines = 100;

    [GeneratedRegex(@"(\d+)\s*[x×]\s*(.+)|-\s*(\d+)\s*(.+)|(\d+)\s+(.+)", RegexOptions.IgnoreCase)]
    private static partial Regex LinePattern();

    [GeneratedRegex(@"\s*\((?:HQ|NQ)\)$|\s(?:HQ|NQ)$|★$", RegexOptions.IgnoreCase)]
    private static partial Regex QualitySuffixPattern();

    public static List<ShoppingItem> Parse(string text)
    {
        var result = new List<ShoppingItem>();
        if (string.IsNullOrWhiteSpace(text))
        {
            return result;
        }

        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (result.Count >= MaxLines)
            {
                break;
            }

            var match = LinePattern().Match(line);
            int quantity;
            string name;
            if (match.Success && match.Groups[1].Success && match.Groups[2].Success)
            {
                quantity = ParseQuantity(match.Groups[1].Value);
                name = match.Groups[2].Value;
            }
            else if (match.Success && match.Groups[3].Success && match.Groups[4].Success)
            {
                quantity = ParseQuantity(match.Groups[3].Value);
                name = match.Groups[4].Value;
            }
            else if (match.Success && match.Groups[5].Success && match.Groups[6].Success)
            {
                quantity = ParseQuantity(match.Groups[5].Value);
                name = match.Groups[6].Value;
            }
            else
            {
                quantity = 1;
                name = line;
            }

            name = QualitySuffixPattern().Replace(name, string.Empty).Trim();
            if (name.Length == 0)
            {
                continue;
            }

            result.Add(new ShoppingItem { Quantity = quantity, RawName = name, DisplayName = name });
        }

        return result;
    }

    private static int ParseQuantity(string value)
    {
        return int.TryParse(value, out var parsed) && parsed > 0 ? Math.Min(parsed, 9999) : 1;
    }
}
