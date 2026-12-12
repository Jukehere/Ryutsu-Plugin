using System;
using System.Collections.Generic;
using System.Linq;
using Ryutsu.Core;

namespace Ryutsu.Tests;

internal static class Program
{
    private static int checks;
    private static int failures;

    private static void Main()
    {
        Console.WriteLine("Ryutsu core logic checks");
        Console.WriteLine();

        Console.WriteLine("shopping list parser");
        ParserTests();

        Console.WriteLine("listing selection");
        SelectorTests();

        Console.WriteLine("route planning");
        RouteTests();

        Console.WriteLine();
        Console.WriteLine(failures == 0
            ? $"PASS: {checks} checks passed"
            : $"FAIL: {failures} of {checks} checks failed");
        Environment.Exit(failures == 0 ? 0 : 1);
    }

    private static void ParserTests()
    {
        var items = ShoppingListParser.Parse(
            "4x Claro Walnut Lumber\n" +
            "- 10 Hoptrap Leaf\n" +
            "8 x Effervescent Water\n" +
            "5 Ra'Kaznar Ingot\n" +
            "Titanium Gold Nugget\n" +
            "\n" +
            "  4x Claro Walnut Lumber (HQ)  ");

        Check("parses 6 lines", items.Count == 6, $"got {items.Count}");
        Check("Nx name", items[0].Quantity == 4 && items[0].RawName == "Claro Walnut Lumber", Show(items[0]));
        Check("- N name", items[1].Quantity == 10 && items[1].RawName == "Hoptrap Leaf", Show(items[1]));
        Check("N x name", items[2].Quantity == 8 && items[2].RawName == "Effervescent Water", Show(items[2]));
        Check("N name", items[3].Quantity == 5 && items[3].RawName == "Ra'Kaznar Ingot", Show(items[3]));
        Check("bare name defaults to 1", items[4].Quantity == 1 && items[4].RawName == "Titanium Gold Nugget", Show(items[4]));
        Check("(HQ) suffix removed", items[5].RawName == "Claro Walnut Lumber", Show(items[5]));

        var star = ShoppingListParser.Parse("2x Something Nice★");
        Check("★ suffix removed", star.Count == 1 && star[0].RawName == "Something Nice", star.Count == 1 ? Show(star[0]) : "none");

        var empty = ShoppingListParser.Parse("   \n\n  ");
        Check("blank input yields nothing", empty.Count == 0, $"got {empty.Count}");

        var many = ShoppingListParser.Parse(string.Join('\n', Enumerable.Range(0, 200).Select(i => $"{i + 1}x Item {i}")));
        Check("caps at MaxLines", many.Count == ShoppingListParser.MaxLines, $"got {many.Count}");
    }

    private static void SelectorTests()
    {
        var cheaperNq = Listing("Alpha", 100, hq: false);
        var priceyHq = Listing("Alpha", 150, hq: true);
        var all = new List<MarketListing> { cheaperNq, priceyHq };

        var hqPick = ListingSelector.Best(all, true, out var fallbackOnHq);
        Check("HQ requested picks HQ even when NQ is cheaper",
            hqPick is not null && hqPick.PricePerUnit == 150 && !fallbackOnHq,
            hqPick?.PricePerUnit.ToString() ?? "null");

        var nqPick = ListingSelector.Best(all, false, out var fallbackOnNq);
        Check("NQ requested picks NQ",
            nqPick is not null && nqPick.PricePerUnit == 100 && !fallbackOnNq,
            nqPick?.PricePerUnit.ToString() ?? "null");

        var onlyNq = new List<MarketListing> { Listing("Alpha", 100, hq: false) };
        var fallbackPick = ListingSelector.Best(onlyNq, true, out var usedFallback);
        Check("HQ requested with only NQ falls back and flags it",
            fallbackPick is not null && fallbackPick.PricePerUnit == 100 && usedFallback,
            $"fallback={usedFallback}");

        var onlyHq = new List<MarketListing> { Listing("Alpha", 200, hq: true) };
        var reverseFallback = ListingSelector.Best(onlyHq, false, out var reverseFlag);
        Check("NQ requested with only HQ falls back and flags it",
            reverseFallback is not null && reverseFallback.PricePerUnit == 200 && reverseFlag,
            $"fallback={reverseFlag}");

        var dirty = new List<MarketListing>
        {
            new() { WorldName = "Alpha", PricePerUnit = 0, Quantity = 5 },
            new() { WorldName = "Alpha", PricePerUnit = 50, Quantity = 0 },
            new() { WorldName = "Alpha", PricePerUnit = 50, Quantity = 1, OnMannequin = true },
            new() { WorldName = null, PricePerUnit = 50, Quantity = 1 },
        };
        var clean = ListingSelector.Usable(dirty);
        Check("unusable listings are filtered out", clean.Count == 0, $"got {clean.Count}");

        var mixed = new List<MarketListing>
        {
            Listing("Alpha", 90, hq: false),
            Listing("Alpha", 70, hq: false),
            Listing("Beta", 10, hq: false),
        };
        var alphaPrice = ListingSelector.CheapestOnWorld(mixed, "Alpha", false);
        Check("home world price ignores other worlds", alphaPrice == 70, alphaPrice?.ToString() ?? "null");
        Check("unknown world has no baseline", ListingSelector.CheapestOnWorld(mixed, "Gamma", false) is null, "expected null");
    }

    private static void RouteTests()
    {
        var quotes = new List<ItemQuote>
        {
            Quote("Ore", qty: 1, world: "Alpha", TravelKind.Here, unit: 10, home: 30),
            Quote("Cloth", qty: 2, world: "Alpha", TravelKind.Here, unit: 5, home: 12),
            Quote("Ingot", qty: 1, world: "Beta", TravelKind.WorldVisit, unit: 100, home: 120),
            Quote("Resin", qty: 1, world: "Gamma", TravelKind.DataCenterTravel, unit: 50, home: 90),
        };

        var route = RoutePlanner.Build(quotes);

        Check("groups items per world", route.Steps.Count == 3, $"got {route.Steps.Count}");
        Check("items on the same world share a step",
            route.Steps.First(s => s.World == "Alpha").Quotes.Count == 2,
            route.Steps.First(s => s.World == "Alpha").Quotes.Count.ToString());
        Check("orders here, visit, DC travel",
            route.Steps.Select(s => s.World).SequenceEqual(["Alpha", "Beta", "Gamma"]),
            string.Join(",", route.Steps.Select(s => s.World)));

        Check("subtotal is price times quantity",
            route.Steps.First(s => s.World == "Alpha").Subtotal == 20,
            route.Steps.First(s => s.World == "Alpha").Subtotal.ToString());
        Check("total sums every step", route.Total == 20 + 100 + 50, route.Total.ToString());

        // home: 30*1 + 12*2 + 120*1 + 90*1 = 264; total 170 => saves 94
        Check("home baseline is complete", route.HomeBaseline == 264, route.HomeBaseline?.ToString() ?? "null");
        Check("savings is baseline minus total", route.Savings == 94, route.Savings?.ToString() ?? "null");

        var partial = RoutePlanner.Build(
        [
            Quote("Ore", 1, "Alpha", TravelKind.Here, 10, home: 30),
            Quote("Ingot", 1, "Beta", TravelKind.WorldVisit, 100, home: null),
        ]);
        Check("incomplete home prices yield no savings claim", partial.Savings is null, partial.Savings?.ToString() ?? "null");

        var failuresOnly = RoutePlanner.Build(
        [
            new ItemQuote { Item = new ShoppingItem { DisplayName = "Missing", RawName = "Missing", Quantity = 1 }, Error = "not found" },
        ]);
        Check("items without prices are left out of the route", failuresOnly.Steps.Count == 0 && failuresOnly.Total == 0, failuresOnly.Steps.Count.ToString());

        var sameTier = RoutePlanner.Build(
        [
            Quote("Cheap", 1, "Delta", TravelKind.WorldVisit, 10),
            Quote("Big", 1, "Echo", TravelKind.WorldVisit, 90),
        ]);
        Check("within a tier the expensive stop comes first",
            sameTier.Steps[0].World == "Echo",
            string.Join(",", sameTier.Steps.Select(s => s.World)));
    }

    private static ItemQuote Quote(string name, int qty, string world, TravelKind travel, long unit, long? home = null)
        => new()
        {
            Item = new ShoppingItem
            {
                RawName = name,
                DisplayName = name,
                Quantity = qty,
                Resolved = true,
                ItemId = 1,
            },
            World = world,
            DataCenter = "DC",
            Travel = travel,
            UnitPrice = unit,
            StackQuantity = qty,
            HomeUnitPrice = home,
        };

    private static MarketListing Listing(string world, long unit, bool hq)
        => new() { WorldName = world, PricePerUnit = unit, Quantity = 1, Hq = hq };

    private static string Show(ShoppingItem item) => $"{item.Quantity}x '{item.RawName}'";

    private static void Check(string name, bool condition, string detail)
    {
        checks++;
        if (condition)
        {
            Console.WriteLine($"  ok    {name}");
            return;
        }

        failures++;
        Console.WriteLine($"  FAIL  {name}  [{detail}]");
    }
}
