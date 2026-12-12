using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Ryutsu.Core;

/// <summary>
/// Turns the shopping list into one cheapest reachable listing per item, including the
/// quality fallback and the "what would this cost on my home world" baseline.
/// </summary>
internal sealed class PriceScanner
{
    private const int ListingsPerItem = 50;

    private readonly UniversalIs universalis;

    public PriceScanner(UniversalIs universalis)
    {
        this.universalis = universalis;
    }

    public async Task<List<ItemQuote>> ScanAsync(
        IReadOnlyList<ShoppingItem> items,
        ServerScope scope,
        bool hq,
        CancellationToken cancellationToken)
    {
        var quotes = items.Select(item => new ItemQuote { Item = item }).ToList();

        if (!scope.Ready)
        {
            foreach (var quote in quotes)
            {
                quote.Error = scope.Problem;
            }

            return quotes;
        }

        var scannable = items.Where(i => i.Resolved && !i.Untradable && i.ItemId != 0).ToList();
        var ids = scannable.Select(i => i.ItemId).Distinct().ToList();

        Dictionary<uint, ItemMarket> market;
        try
        {
            market = await universalis
                .GetMarketAsync(scope.ListingsEndpoint, ids, ListingsPerItem, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (UniversalisException ex)
        {
            foreach (var quote in quotes)
            {
                quote.Error = ex.Message;
            }

            return quotes;
        }

        foreach (var quote in quotes)
        {
            var item = quote.Item;
            if (!item.Resolved)
            {
                quote.Error = item.ResolveError ?? "not found";
                continue;
            }

            if (item.Untradable)
            {
                quote.Error = "not marketable";
                continue;
            }

            if (!market.TryGetValue(item.ItemId, out var data) || data.Listings is not { Count: > 0 })
            {
                quote.Error = "no listings";
                continue;
            }

            var reachable = ListingSelector.Usable(data.Listings)
                .Where(l => scope.IsShopWorld(l.WorldName))
                .ToList();

            if (reachable.Count == 0)
            {
                quote.Error = "no listings in reach";
                continue;
            }

            var best = ListingSelector.Best(reachable, hq, out var usedFallback);
            if (best is null)
            {
                quote.Error = "no listings";
                continue;
            }

            quote.World = best.WorldName!;
            quote.UnitPrice = best.PricePerUnit;
            quote.StackQuantity = best.Quantity;
            quote.ListedHq = best.Hq;
            quote.QualityFallback = usedFallback;
            quote.DataCenter = scope.TryGetWorld(best.WorldName, out var entry) ? entry.DataCenter : string.Empty;
            quote.Travel = scope.TryGetWorld(best.WorldName, out var travelEntry) ? travelEntry.Travel : TravelKind.Unreachable;
            quote.HomeUnitPrice = ListingSelector.CheapestOnWorld(data.Listings, scope.HomeWorld, hq);
        }

        return quotes;
    }
}
