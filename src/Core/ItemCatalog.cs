using System;
using System.Collections.Generic;
using System.Linq;
using ECommons.DalamudServices;
using Lumina.Excel.Sheets;

namespace Ryutsu.Core;

/// <summary>
/// Resolves item names from the pasted list against the game's own item sheet, so the
/// plugin works offline, in any client language, and without XIVAPI.
/// </summary>
internal static class ItemCatalog
{
    private static readonly Dictionary<string, uint> ExactNames = new(StringComparer.OrdinalIgnoreCase);
    private static readonly List<string> AllNames = [];
    private static bool built;

    public static void WarmUp()
    {
        EnsureBuilt();
    }

    private static void EnsureBuilt()
    {
        if (built)
        {
            return;
        }

        built = true;
        var sheet = Svc.Data.GetExcelSheet<Item>();
        if (sheet is null)
        {
            Svc.Log.Warning("[Ryutsu] item sheet unavailable");
            return;
        }

        foreach (var row in sheet)
        {
            var name = row.Name.ToString();
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            if (ExactNames.TryAdd(name, row.RowId))
            {
                AllNames.Add(name);
            }
        }

        Svc.Log.Information($"[Ryutsu] item catalog: {ExactNames.Count} names");
    }

    /// <summary>Resolves a pasted name (or a raw item id) to an item row.</summary>
    public static bool TryResolve(string rawName, out Item item, out string? error)
    {
        EnsureBuilt();
        item = default;
        error = null;

        var name = rawName.Trim();
        if (name.Length == 0)
        {
            error = "empty";
            return false;
        }

        if (uint.TryParse(name, out var asId))
        {
            if (TryGet(asId, out item))
            {
                return true;
            }

            error = $"no item with id {asId}";
            return false;
        }

        if (!ExactNames.TryGetValue(name, out var itemId))
        {
            var match = FindFuzzy(name);
            if (match is null)
            {
                error = "not found";
                return false;
            }

            itemId = ExactNames[match];
            name = match;
        }

        if (!TryGet(itemId, out item))
        {
            error = "not found";
            return false;
        }

        return true;
    }

    public static bool TryGet(uint itemId, out Item item)
    {
        item = default;
        var sheet = Svc.Data.GetExcelSheet<Item>();
        if (sheet is null || !sheet.TryGetRow(itemId, out var row))
        {
            return false;
        }

        item = row;
        return true;
    }

    public static IReadOnlyList<string> Suggest(string rawName, int max = 3)
    {
        EnsureBuilt();
        var needle = rawName.Trim();
        if (needle.Length < 2)
        {
            return [];
        }

        return AllNames
            .Where(n => n.Contains(needle, StringComparison.OrdinalIgnoreCase))
            .OrderBy(n => n.Length)
            .ThenBy(n => n, StringComparer.OrdinalIgnoreCase)
            .Take(max)
            .ToList();
    }

    private static string? FindFuzzy(string needle)
    {
        var exact = AllNames.FirstOrDefault(n => n.Equals(needle, StringComparison.OrdinalIgnoreCase));
        if (exact is not null)
        {
            return exact;
        }

        var prefix = AllNames
            .Where(n => n.StartsWith(needle, StringComparison.OrdinalIgnoreCase))
            .OrderBy(n => n.Length)
            .Take(2)
            .ToList();
        if (prefix.Count == 1)
        {
            return prefix[0];
        }

        var contains = AllNames
            .Where(n => n.Contains(needle, StringComparison.OrdinalIgnoreCase))
            .OrderBy(n => n.Length)
            .Take(2)
            .ToList();
        return contains.Count == 1 ? contains[0] : null;
    }
}
