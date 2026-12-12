using System;
using System.Collections.Generic;
using System.Linq;

namespace Ryutsu.Core;

/// <summary>
/// Groups the winning listings into a per-world shopping route. Steps are ordered by what
/// actually costs time: the world you are already on, then World Visits, then Data Center
/// Travels; within a group the most expensive stop comes first.
/// </summary>
internal static class RoutePlanner
{
    public static RouteResult Build(IReadOnlyList<ItemQuote> quotes)
    {
        var result = new RouteResult();
        var priced = quotes.Where(q => q.Error is null && q.HasPrice).ToList();

        var steps = new Dictionary<string, RouteStep>(StringComparer.OrdinalIgnoreCase);
        foreach (var quote in priced)
        {
            if (!steps.TryGetValue(quote.World, out var step))
            {
                step = new RouteStep
                {
                    World = quote.World,
                    DataCenter = quote.DataCenter,
                    Travel = quote.Travel,
                };
                steps[quote.World] = step;
            }

            step.Quotes.Add(quote);
            step.Subtotal += quote.Total;
        }

        result.Steps.AddRange(steps.Values
            .OrderBy(step => TravelOrder(step.Travel))
            .ThenByDescending(step => step.Subtotal)
            .ThenBy(step => step.World, StringComparer.OrdinalIgnoreCase));

        result.Total = priced.Sum(q => q.Total);

        if (priced.Count > 0 && priced.All(q => q.HomeUnitPrice is > 0))
        {
            result.HomeBaseline = priced.Sum(q => q.HomeUnitPrice!.Value * q.Quantity);
        }

        return result;
    }

    private static int TravelOrder(TravelKind kind) => kind switch
    {
        TravelKind.Here => 0,
        TravelKind.WorldVisit => 1,
        TravelKind.DataCenterTravel => 2,
        _ => 3,
    };
}
