using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Ryutsu.Core;

internal sealed class ExchangeRow
{
    public required ExchangeEntry Entry { get; init; }
    public string DisplayName { get; set; } = string.Empty;
    public string RawName => Entry.Name;
    public uint ItemId { get; set; }
    public uint IconId { get; set; }

    public long MinPrice { get; set; }
    public bool ListedHq { get; set; }
    public int StackQuantity { get; set; }

    public int WeeklySales { get; set; }
    public int QuantityPerWeek { get; set; }
    public bool HasHistory { get; set; }

    public string? Error { get; set; }

    public int Cost => Entry.Cost;
    public double ValuePerUnit => Cost > 0 ? (double)MinPrice / Cost : 0;
}

internal sealed class ExchangeResult
{
    public string CurrencyLabel { get; init; } = string.Empty;
    public string Unit { get; init; } = string.Empty;
    public string Endpoint { get; init; } = string.Empty;
    public string HistoryWorld { get; init; } = string.Empty;
    public List<ExchangeRow> Rows { get; } = [];
    public string? Error { get; set; }
}

/// <summary>
/// Ranks what a currency can buy by gil earned per currency spent, plus how fast the item
/// actually sells (the website's Tome/Scrip/Cosmic pages).
/// </summary>
internal sealed class ExchangeAnalyzer
{
    private readonly UniversalIs universalis;

    public ExchangeAnalyzer(UniversalIs universalis)
    {
        this.universalis = universalis;
    }

    public async Task<ExchangeResult> LoadAsync(
        CurrencyTable table,
        ServerScope scope,
        CancellationToken cancellationToken)
    {
        var result = new ExchangeResult
        {
            CurrencyLabel = table.Label,
            Unit = table.Unit,
            Endpoint = scope.ListingsEndpoint,
            HistoryWorld = scope.CurrentWorld,
        };

        foreach (var entry in table.Entries)
        {
            var row = new ExchangeRow { Entry = entry, DisplayName = entry.Name };
            if (ItemCatalog.TryResolve(entry.Name, out var item, out var error))
            {
                row.ItemId = item.RowId;
                row.IconId = item.Icon;
                var resolvedName = item.Name.ToString();
                if (!string.IsNullOrWhiteSpace(resolvedName))
                {
                    row.DisplayName = resolvedName;
                }
            }
            else
            {
                row.Error = error ?? "not found";
            }

            result.Rows.Add(row);
        }

        if (!scope.Ready)
        {
            result.Error = scope.Problem;
            return result;
        }

        var ids = result.Rows.Where(r => r.Error is null && r.ItemId != 0).Select(r => r.ItemId).Distinct().ToList();

        try
        {
            var market = await universalis
                .GetMarketAsync(scope.ListingsEndpoint, ids, 20, cancellationToken)
                .ConfigureAwait(false);

            foreach (var row in result.Rows)
            {
                if (row.Error is not null)
                {
                    continue;
                }

                if (!market.TryGetValue(row.ItemId, out var data) || data.Listings is not { Count: > 0 })
                {
                    row.Error = "no listings";
                    continue;
                }

                var usable = data.Listings
                    .Where(l => l.PricePerUnit > 0
                        && l.Quantity > 0
                        && !l.OnMannequin
                        && !string.IsNullOrEmpty(l.WorldName)
                        && scope.IsShopWorld(l.WorldName))
                    .ToList();

                if (usable.Count == 0)
                {
                    row.Error = "no listings in reach";
                    continue;
                }

                // NQ is the normal case for currency items; fall back to whatever exists.
                var preferred = usable.Where(l => !l.Hq).ToList();
                if (preferred.Count == 0)
                {
                    preferred = usable;
                }

                var best = preferred.OrderBy(l => l.PricePerUnit).First();
                row.MinPrice = best.PricePerUnit;
                row.ListedHq = best.Hq;
                row.StackQuantity = best.Quantity;
            }
        }
        catch (UniversalisException ex)
        {
            result.Error = ex.Message;
            return result;
        }

        try
        {
            if (ids.Count > 0)
            {
                var history = await universalis
                    .GetHistoryAsync(scope.CurrentWorld, ids, cancellationToken)
                    .ConfigureAwait(false);

                var cutoff = DateTimeOffset.UtcNow.AddDays(-7).ToUnixTimeSeconds();
                foreach (var row in result.Rows)
                {
                    if (!history.TryGetValue(row.ItemId, out var entries))
                    {
                        continue;
                    }

                    var recent = entries.Where(e => e.Timestamp >= cutoff).ToList();
                    row.HasHistory = true;
                    row.WeeklySales = recent.Count;
                    row.QuantityPerWeek = recent.Sum(e => e.Quantity);
                }
            }
        }
        catch (UniversalisException)
        {
            // Sales columns stay empty; prices are still useful.
        }

        return result;
    }
}
