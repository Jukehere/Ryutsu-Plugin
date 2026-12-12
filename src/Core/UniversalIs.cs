using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Ryutsu.Core;

internal sealed class UniversalisException : Exception
{
    public UniversalisException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}

/// <summary>Thin Universalis v2 client (market listings and sale history).</summary>
internal sealed class UniversalIs : IDisposable
{
    private const int MaxIdsPerRequest = 100;

    private readonly HttpClient http;

    public UniversalIs(string version)
    {
        http = new HttpClient
        {
            BaseAddress = new Uri("https://universalis.app/api/v2/"),
            Timeout = TimeSpan.FromSeconds(20),
        };
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Ryutsu-Plugin", version));
        http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    /// <summary>
    /// Fetches current listings for many items. <paramref name="scope"/> is a world, a data
    /// center name or a Universalis region name.
    /// </summary>
    public async Task<Dictionary<uint, ItemMarket>> GetMarketAsync(
        string scope,
        IReadOnlyCollection<uint> itemIds,
        int listings,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<uint, ItemMarket>();
        if (itemIds.Count == 0)
        {
            return result;
        }

        foreach (var chunk in Chunk(itemIds))
        {
            var path = $"{Uri.EscapeDataString(scope)}/{string.Join(',', chunk)}?listings={listings}";
            var response = await GetJsonAsync<MarketResponse>(path, cancellationToken).ConfigureAwait(false);
            if (response is null)
            {
                continue;
            }

            var unresolved = new List<uint>();
            if (response.Items is { Count: > 0 })
            {
                foreach (var (key, value) in response.Items)
                {
                    if (uint.TryParse(key, out var id))
                    {
                        result[id] = value;
                    }
                }

                if (response.Unresolved is { Count: > 0 })
                {
                    unresolved.AddRange(response.Unresolved.Where(chunk.Contains));
                }
            }
            else if (chunk.Count == 1)
            {
                // Single-item requests answer with the item object instead of an "items" map.
                result[chunk[0]] = new ItemMarket
                {
                    Listings = response.Listings,
                    RecentHistory = response.RecentHistory,
                };
            }

            foreach (var id in unresolved)
            {
                var single = await GetJsonAsync<MarketResponse>(
                    $"{Uri.EscapeDataString(scope)}/{id}?listings={listings}", cancellationToken).ConfigureAwait(false);
                if (single is null)
                {
                    continue;
                }

                result[id] = new ItemMarket
                {
                    Listings = single.Items?.TryGetValue(id.ToString(), out var nested) == true ? nested.Listings : single.Listings,
                    RecentHistory = single.Items?.TryGetValue(id.ToString(), out var nestedHistory) == true
                        ? nestedHistory.RecentHistory
                        : single.RecentHistory,
                };
            }
        }

        return result;
    }

    /// <summary>Fetches recent sales for many items on a single world.</summary>
    public async Task<Dictionary<uint, List<HistoryEntry>>> GetHistoryAsync(
        string world,
        IReadOnlyCollection<uint> itemIds,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<uint, List<HistoryEntry>>();
        if (itemIds.Count == 0)
        {
            return result;
        }

        foreach (var chunk in Chunk(itemIds))
        {
            var path = $"history/{Uri.EscapeDataString(world)}/{string.Join(',', chunk)}";
            var response = await GetJsonAsync<HistoryResponse>(path, cancellationToken).ConfigureAwait(false);
            if (response?.Items is null)
            {
                continue;
            }

            foreach (var (key, value) in response.Items)
            {
                if (uint.TryParse(key, out var id))
                {
                    result[id] = value.Entries ?? [];
                }
            }
        }

        return result;
    }

    public void Dispose() => http.Dispose();

    private static IEnumerable<List<uint>> Chunk(IReadOnlyCollection<uint> itemIds)
    {
        var buffer = new List<uint>(MaxIdsPerRequest);
        foreach (var id in itemIds.Distinct())
        {
            buffer.Add(id);
            if (buffer.Count == MaxIdsPerRequest)
            {
                yield return buffer;
                buffer = new List<uint>(MaxIdsPerRequest);
            }
        }

        if (buffer.Count > 0)
        {
            yield return buffer;
        }
    }

    private async Task<T?> GetJsonAsync<T>(string path, CancellationToken cancellationToken)
        where T : class
    {
        HttpResponseMessage response;
        try
        {
            response = await http.GetAsync(path, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            throw new UniversalisException("Could not reach Universalis. Check your connection.", ex);
        }

        using (response)
        {
            var status = (int)response.StatusCode;
            if (status == 404)
            {
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                throw status switch
                {
                    504 or 502 or 503 => new UniversalisException("Universalis is busy right now (gateway timeout). Try again in a few seconds."),
                    429 => new UniversalisException("Universalis is rate limiting this client. Wait a few seconds and retry."),
                    _ => new UniversalisException($"Universalis returned HTTP {status}."),
                };
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                return await JsonSerializer.DeserializeAsync<T>(stream, cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (JsonException ex)
            {
                throw new UniversalisException("Universalis returned an unreadable response.", ex);
            }
        }
    }
}
