using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Ryutsu.Core;

/// <summary>One Universalis listing.</summary>
internal sealed class MarketListing
{
    [JsonPropertyName("worldName")]
    public string? WorldName { get; set; }

    [JsonPropertyName("pricePerUnit")]
    public long PricePerUnit { get; set; }

    [JsonPropertyName("quantity")]
    public int Quantity { get; set; }

    [JsonPropertyName("total")]
    public long Total { get; set; }

    [JsonPropertyName("hq")]
    public bool Hq { get; set; }

    [JsonPropertyName("onMannequin")]
    public bool OnMannequin { get; set; }

    [JsonPropertyName("lastReviewTime")]
    public long LastReviewTime { get; set; }
}

internal sealed class HistoryEntry
{
    [JsonPropertyName("timestamp")]
    public long Timestamp { get; set; }

    [JsonPropertyName("quantity")]
    public int Quantity { get; set; }

    [JsonPropertyName("hq")]
    public bool Hq { get; set; }
}

/// <summary>Market data for a single item; also used for the flat single-item response.</summary>
internal sealed class ItemMarket
{
    [JsonPropertyName("listings")]
    public List<MarketListing>? Listings { get; set; }

    [JsonPropertyName("recentHistory")]
    public List<HistoryEntry>? RecentHistory { get; set; }
}

/// <summary>
/// Universalis answers a multi-item request with <c>{ items: {...}, unresolved: [...] }</c>
/// and a single-item request with the item object itself.
/// </summary>
internal sealed class MarketResponse
{
    [JsonPropertyName("items")]
    public Dictionary<string, ItemMarket>? Items { get; set; }

    [JsonPropertyName("unresolved")]
    public List<uint>? Unresolved { get; set; }

    [JsonPropertyName("itemID")]
    public uint? ItemId { get; set; }

    [JsonPropertyName("listings")]
    public List<MarketListing>? Listings { get; set; }

    [JsonPropertyName("recentHistory")]
    public List<HistoryEntry>? RecentHistory { get; set; }
}

internal sealed class HistoryItemResponse
{
    [JsonPropertyName("entries")]
    public List<HistoryEntry>? Entries { get; set; }
}

internal sealed class HistoryResponse
{
    [JsonPropertyName("items")]
    public Dictionary<string, HistoryItemResponse>? Items { get; set; }
}
