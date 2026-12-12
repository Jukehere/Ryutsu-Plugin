using System.Collections.Generic;

namespace Ryutsu.Core;

internal enum TravelKind
{
    /// <summary>You are already on this world.</summary>
    Here,

    /// <summary>Same data center as your current world: a normal World Visit.</summary>
    WorldVisit,

    /// <summary>Different data center in the same region: requires Data Center Travel.</summary>
    DataCenterTravel,

    /// <summary>Not reachable with the current character.</summary>
    Unreachable,
}

internal sealed record WorldEntry(
    uint Id,
    string Name,
    string DataCenter,
    uint DataCenterId,
    uint RegionId,
    TravelKind Travel,
    bool IsHome)
{
    public bool Reachable => Travel != TravelKind.Unreachable;
}

/// <summary>A single line of the pasted shopping list.</summary>
internal sealed class ShoppingItem
{
    public int Quantity { get; init; } = 1;
    public string RawName { get; init; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public uint ItemId { get; set; }
    public uint IconId { get; set; }
    public bool Resolved { get; set; }
    public bool Untradable { get; set; }
    public string? ResolveError { get; set; }
}

/// <summary>The cheapest reachable listing for one shopping item.</summary>
internal sealed class ItemQuote
{
    public required ShoppingItem Item { get; init; }

    public string World { get; set; } = string.Empty;
    public string DataCenter { get; set; } = string.Empty;
    public TravelKind Travel { get; set; } = TravelKind.Unreachable;

    public long UnitPrice { get; set; }
    public int StackQuantity { get; set; }
    public bool ListedHq { get; set; }

    /// <summary>The requested quality was unavailable and the other one was used.</summary>
    public bool QualityFallback { get; set; }

    /// <summary>Cheapest unit price for this item on the character's home world, if listed.</summary>
    public long? HomeUnitPrice { get; set; }

    public string? Error { get; set; }

    public int Quantity => Item.Quantity;
    public long Total => UnitPrice * Item.Quantity;
    public bool LowStock => StackQuantity > 0 && StackQuantity < Item.Quantity;
    public bool HasPrice => UnitPrice > 0;
}

/// <summary>One world of the planned route.</summary>
internal sealed class RouteStep
{
    public required string World { get; init; }
    public required string DataCenter { get; init; }
    public TravelKind Travel { get; init; }
    public List<ItemQuote> Quotes { get; } = [];
    public bool Done { get; set; }

    public long Subtotal { get; set; }
    public int ItemCount => Quotes.Count;
}

internal sealed class RouteResult
{
    public List<RouteStep> Steps { get; } = [];
    public long Total { get; set; }

    /// <summary>Cost of buying everything on the home world. Null when any item has no home listing.</summary>
    public long? HomeBaseline { get; set; }

    public long? Savings => HomeBaseline is { } baseline ? baseline - Total : null;
}
