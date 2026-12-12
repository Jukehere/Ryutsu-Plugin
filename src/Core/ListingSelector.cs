using System;
using System.Collections.Generic;
using System.Linq;

namespace Ryutsu.Core;

/// <summary>
/// Quality preference and cheapest-listing selection. Kept free of game and network state so
/// it can be exercised without the client.
/// </summary>
internal static class ListingSelector
{
    /// <summary>Listings that are actually buyable (ignoring reachability).</summary>
    public static List<MarketListing> Usable(IEnumerable<MarketListing> listings)
        => listings
            .Where(l => l.PricePerUnit > 0
                && l.Quantity > 0
                && !l.OnMannequin
                && !string.IsNullOrEmpty(l.WorldName))
            .ToList();

    /// <summary>
    /// Picks the cheapest listing with the requested quality. When that quality has no
    /// listings at all, the other quality is used and <paramref name="usedFallback"/> is set.
    /// </summary>
    public static MarketListing? Best(
        IReadOnlyCollection<MarketListing> usable,
        bool requestedHq,
        out bool usedFallback)
    {
        usedFallback = false;
        if (usable.Count == 0)
        {
            return null;
        }

        var preferred = usable.Where(l => l.Hq == requestedHq).ToList();
        if (preferred.Count == 0)
        {
            preferred = usable.Where(l => l.Hq != requestedHq).ToList();
            usedFallback = preferred.Count > 0;
        }

        return preferred.Count == 0
            ? null
            : preferred
                .OrderBy(l => l.PricePerUnit)
                .ThenByDescending(l => l.LastReviewTime)
                .First();
    }

    /// <summary>Cheapest unit price on one world, preferring the requested quality.</summary>
    public static long? CheapestOnWorld(IEnumerable<MarketListing> listings, string world, bool requestedHq)
    {
        if (string.IsNullOrEmpty(world))
        {
            return null;
        }

        var onWorld = Usable(listings)
            .Where(l => world.Equals(l.WorldName, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (onWorld.Count == 0)
        {
            return null;
        }

        var preferred = onWorld.Where(l => l.Hq == requestedHq).ToList();
        if (preferred.Count == 0)
        {
            preferred = onWorld;
        }

        return preferred.Min(l => l.PricePerUnit);
    }
}
