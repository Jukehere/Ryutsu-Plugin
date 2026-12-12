using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Dalamud.Utility;
using ECommons.DalamudServices;
using Ryutsu.Core;

namespace Ryutsu.Ui;

/// <summary>Every listing for one item, ordered by price (the website's "Price List").</summary>
internal sealed class PriceListWindow : Window
{
    private readonly Plugin plugin;

    private uint itemId;
    private string itemName = string.Empty;
    private ServerScope? scope;
    private List<(MarketListing Listing, WorldEntry? World)> rows = [];
    private bool loading;
    private string? error;
    private bool includeUnreachable;

    public PriceListWindow(Plugin plugin)
        : base("Prices###ryutsu-prices")
    {
        this.plugin = plugin;
        Size = new Vector2(440, 380);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public void ShowFor(uint id, string name, ServerScope currentScope)
    {
        itemId = id;
        itemName = name;
        scope = currentScope;
        includeUnreachable = false;
        WindowName = $"Prices - {name}###ryutsu-prices";
        _ = LoadAsync();
        IsOpen = true;
    }

    public override void Draw()
    {
        if (scope is null)
        {
            return;
        }

        Widgets.TextMuted($"Scope: {scope.ListingsEndpoint}");
        ImGui.Checkbox("Include unreachable worlds", ref includeUnreachable);
        ImGui.Separator();

        if (loading)
        {
            Widgets.TextMuted("Loading listings...");
            return;
        }

        if (error is not null)
        {
            Widgets.TextDanger(error);
            return;
        }

        var visible = rows
            .Where(r => includeUnreachable || r.World?.Reachable == true)
            .OrderBy(r => r.Listing.PricePerUnit)
            .ThenBy(r => r.Listing.WorldName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (visible.Count == 0)
        {
            Widgets.TextMuted("No listings in reach for this item.");
            return;
        }

        const ImGuiTableFlags flags = ImGuiTableFlags.BordersInnerH
            | ImGuiTableFlags.RowBg
            | ImGuiTableFlags.ScrollY
            | ImGuiTableFlags.SizingFixedFit;

        if (ImGui.BeginTable("##ryutsu-price-list", 5, flags, new Vector2(-1, 240)))
        {
            ImGui.TableSetupColumn("World", ImGuiTableColumnFlags.WidthStretch);
            ImGui.TableSetupColumn("Unit", ImGuiTableColumnFlags.WidthFixed, 72);
            ImGui.TableSetupColumn("Qty", ImGuiTableColumnFlags.WidthFixed, 38);
            ImGui.TableSetupColumn("HQ", ImGuiTableColumnFlags.WidthFixed, 30);
            ImGui.TableSetupColumn("Seen", ImGuiTableColumnFlags.WidthFixed, 54);
            ImGui.TableHeadersRow();

            for (var index = 0; index < visible.Count; index++)
            {
                var (listing, world) = visible[index];
                ImGui.TableNextRow();
                ImGui.PushID(index);

                ImGui.TableNextColumn();
                ImGui.TextUnformatted(listing.WorldName ?? "?");
                if (world is not null && world.Travel != TravelKind.Here)
                {
                    ImGui.SameLine(0f, 4f);
                    Widgets.Badge(Widgets.TravelLabel(world.Travel), Widgets.TravelColor(world.Travel));
                }

                ImGui.TableNextColumn();
                ImGui.TextUnformatted(Widgets.Gil(listing.PricePerUnit));

                ImGui.TableNextColumn();
                ImGui.TextUnformatted(listing.Quantity.ToString("N0"));

                ImGui.TableNextColumn();
                if (listing.Hq)
                {
                    ImGui.TextColored(Theme.Visit, "HQ");
                }
                else
                {
                    Widgets.TextMuted("NQ");
                }

                ImGui.TableNextColumn();
                Widgets.TextMuted(FormatAge(listing.LastReviewTime));

                ImGui.PopID();
            }

            ImGui.EndTable();
        }

        ImGui.Separator();
        if (ImGui.Button("Open in Universalis"))
        {
            Util.OpenLink($"https://universalis.app/market/{itemId}");
        }

        ImGui.SameLine();
        if (ImGui.Button("Copy name"))
        {
            ImGui.SetClipboardText(itemName);
        }
    }

    private async Task LoadAsync()
    {
        loading = true;
        error = null;
        rows = [];

        var capturedScope = scope;
        if (capturedScope is null)
        {
            loading = false;
            return;
        }

        var capturedId = itemId;
        try
        {
            var market = await plugin.Universalis
                .GetMarketAsync(capturedScope.ListingsEndpoint, [capturedId], 50, CancellationToken.None);

            var listings = market.TryGetValue(capturedId, out var data) && data.Listings is not null
                ? data.Listings
                : [];

            _ = Svc.Framework.RunOnFrameworkThread(() =>
            {
                loading = false;

                if (capturedId != itemId)
                {
                    return;
                }

                rows = listings
                    .Select(listing => (listing, capturedScope.TryGetWorld(listing.WorldName, out var world) ? world : null))
                    .ToList();
            });
        }
        catch (Exception ex)
        {
            _ = Svc.Framework.RunOnFrameworkThread(() =>
            {
                error = ex.Message;
                loading = false;
            });
        }
    }

    private static string FormatAge(long unixSeconds)
    {
        if (unixSeconds <= 0)
        {
            return "-";
        }

        var age = DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeSeconds(unixSeconds);
        if (age.TotalMinutes < 1)
        {
            return "now";
        }

        if (age.TotalHours < 1)
        {
            return $"{(int)age.TotalMinutes}m";
        }

        if (age.TotalDays < 1)
        {
            return $"{(int)age.TotalHours}h";
        }

        return $"{(int)age.TotalDays}d";
    }
}
