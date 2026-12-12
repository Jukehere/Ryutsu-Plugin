using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using ECommons.DalamudServices;
using Ryutsu.Core;

namespace Ryutsu.Ui;

internal sealed partial class MainWindow : Window
{
    private const int MaxLines = ShoppingListParser.MaxLines;

    private readonly Plugin plugin;
    private readonly Dictionary<string, bool> stepsDone = new(StringComparer.OrdinalIgnoreCase);

    private string queryText;
    private bool hqOnly;
    private bool searching;
    private string? status;
    private bool statusIsError;

    private List<ItemQuote> quotes = [];
    private RouteResult? route;

    /// <summary>World the current prices were fetched for, so a world change can refresh them.</summary>
    private string quotesWorld = string.Empty;

    private CancellationTokenSource? searchCts;

    public MainWindow(Plugin plugin)
        : base("Ryutsu###ryutsu-main")
    {
        this.plugin = plugin;
        queryText = Plugin.Config.LastQuery;
        hqOnly = Plugin.Config.HqOnly;
        Size = new Vector2(480, 560);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(430, 360),
            MaximumSize = new Vector2(1400, 1600),
        };
    }

    public void AppendToQuery(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        queryText = string.IsNullOrWhiteSpace(queryText) ? text : $"{queryText.TrimEnd()}\n{text}";
    }

    public override void Draw()
    {
        plugin.Lifestream.Tick();
        MaybeFollowWorldChange();

        DrawHeader();
        if (!plugin.Scope.Ready)
        {
            ImGui.Separator();
            Widgets.TextDanger(plugin.Scope.Problem);
            Widgets.TextMuted("Ryutsu needs a logged-in character to know which worlds you can shop on.");
            return;
        }

        DrawListEditor();
        DrawStatus();

        ImGui.Separator();
        if (ImGui.BeginTabBar("##ryutsu-tabs"))
        {
            if (ImGui.BeginTabItem("Router"))
            {
                DrawResults();
                DrawRoute();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("Exchange"))
            {
                DrawExchange();
                ImGui.EndTabItem();
            }

            ImGui.EndTabBar();
        }

        DrawPopupWindows();
    }

    public override void OnClose()
    {
        Plugin.Config.LastQuery = queryText;
        Plugin.Config.HqOnly = hqOnly;
        plugin.SaveConfig();
        CancelSearch();
        base.OnClose();
    }

    /// <summary>
    /// Prices are tied to "which world am I standing on", so after a world change they are
    /// re-fetched. The reachable-world list itself is kept fresh by the plugin.
    /// </summary>
    private void MaybeFollowWorldChange()
    {
        try
        {
            if (!ECommons.GameHelpers.Player.Available)
            {
                return;
            }

            if (!plugin.Scope.Ready)
            {
                plugin.RefreshScope();
                return;
            }

            var currentWorld = ECommons.GameHelpers.Player.CurrentWorldName;
            if (string.IsNullOrEmpty(currentWorld))
            {
                return;
            }

            if (string.Equals(quotesWorld, currentWorld, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (quotes.Count == 0)
            {
                quotesWorld = currentWorld;
                return;
            }

            CancelSearch();
            StartSearch();
        }
        catch (Exception ex)
        {
            Svc.Log.Error(ex, "[Ryutsu] world tracking failed");
        }
    }

    private void DrawHeader()
    {
        var scope = plugin.Scope;
        if (!scope.Ready)
        {
            Widgets.TextDanger(scope.Problem);
            return;
        }

        ImGui.TextColored(Theme.AccentBright, scope.CurrentWorld);
        ImGui.SameLine(0f, 6f);
        Widgets.TextMuted($"{scope.CurrentDataCenter} - {scope.RegionLabel}");

        if (!scope.HomeWorld.Equals(scope.CurrentWorld, StringComparison.OrdinalIgnoreCase))
        {
            Widgets.TextMuted($"Home: {scope.HomeWorld} ({scope.HomeDataCenter})");
        }

        var mode = (int)scope.Mode;
        ImGui.SetNextItemWidth(148f);
        if (ImGui.Combo("Shop on", ref mode, ["This data center", "Whole region"], 2))
        {
            Plugin.Config.ScopeMode = (ScopeMode)mode;
            plugin.SaveConfig();
            plugin.RefreshScope();
            if (quotes.Count > 0)
            {
                CancelSearch();
                StartSearch();
            }
        }

        ImGui.SameLine();
        Widgets.TextMuted($"{scope.ShopWorlds.Count} worlds");
        ImGui.SameLine();
        if (ImGui.SmallButton("Refresh"))
        {
            plugin.RefreshScope();
        }

        Widgets.TooltipOnHover("Re-reads your character's world. Use this after a world change.");

        if (!plugin.Lifestream.Loaded)
        {
            Widgets.TextMuted("Lifestream not detected - travel buttons stay disabled.");
        }

        ImGui.Separator();
    }

    private void DrawListEditor()
    {
        ImGui.SetNextItemWidth(-1f);
        ImGui.InputTextMultiline("##ryutsu-input", ref queryText, 8192, new Vector2(-1f, 68f));
        var inputFocused = ImGui.IsItemFocused();
        Widgets.TooltipOnHover("One item per line: \"4x Claro Walnut Lumber\", \"- 10 Hoptrap Leaf\", \"8 x Effervescent Water\" or just \"Titanium Gold Nugget\". Ctrl+Enter searches.");

        if (inputFocused && ImGui.GetIO().KeyCtrl && ImGui.IsKeyPressed(ImGuiKey.Enter))
        {
            StartSearch();
        }

        if (ImGui.Button("Paste"))
        {
            var clipboard = ImGui.GetClipboardText();
            if (!string.IsNullOrWhiteSpace(clipboard))
            {
                queryText = clipboard;
            }
        }

        ImGui.SameLine();
        if (ImGui.Button("Clear"))
        {
            queryText = string.Empty;
            quotes = [];
            route = null;
            stepsDone.Clear();
            SetStatus(null);
        }

        ImGui.SameLine(0f, 12f);
        DrawQualityToggle();

        ImGui.SameLine();
        if (searching)
        {
            ImGui.BeginDisabled();
        }

        Theme.PushAccentButton();
        var search = ImGui.Button("Search", new Vector2(84f, 0f));
        Theme.PopAccentButton();

        if (searching)
        {
            ImGui.EndDisabled();
        }

        if (search)
        {
            StartSearch();
        }

        ImGui.SameLine(0f, 10f);
        DrawListsButton();
        ImGui.SameLine(0f, 3f);
        DrawHelpButton();

        ImGui.SameLine();
        Widgets.TextMuted($"{CountLines(queryText)}/{MaxLines}");
    }

    private static int CountLines(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return 0;
        }

        return text.Split('\n').Count(line => !string.IsNullOrWhiteSpace(line));
    }

    private void DrawQualityToggle()
    {
        if (ToggleChip("NQ", !hqOnly))
        {
            SetQuality(false);
        }

        ImGui.SameLine(0f, 3f);
        if (ToggleChip("HQ", hqOnly))
        {
            SetQuality(true);
        }
    }

    private bool ToggleChip(string label, bool active)
    {
        if (active)
        {
            ImGui.PushStyleColor(ImGuiCol.Button, Theme.Accent);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Theme.Accent);
            ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1f, 1f, 1f, 1f));
        }

        var clicked = ImGui.Button(label, new Vector2(34f, 0f));

        if (active)
        {
            ImGui.PopStyleColor(3);
        }

        return clicked;
    }

    private void SetQuality(bool hq)
    {
        if (hqOnly == hq)
        {
            return;
        }

        hqOnly = hq;
        Plugin.Config.HqOnly = hq;
        plugin.SaveConfig();

        if (quotes.Count > 0)
        {
            CancelSearch();
            StartSearch();
        }
    }

    private void DrawStatus()
    {
        if (status is null)
        {
            return;
        }

        if (statusIsError)
        {
            Widgets.TextDanger(status);
        }
        else
        {
            Widgets.TextMuted(status);
        }
    }

    private void SetStatus(string? message, bool isError = false)
    {
        status = message;
        statusIsError = isError;
    }

    private void DrawResults()
    {
        if (quotes.Count == 0)
        {
            Widgets.TextMuted("Paste a list and press Search to compare prices on worlds you can reach.");
            return;
        }

        var priced = quotes.Where(q => q.Error is null).ToList();

        const ImGuiTableFlags flags = ImGuiTableFlags.BordersInnerH
            | ImGuiTableFlags.RowBg
            | ImGuiTableFlags.SizingFixedFit
            | ImGuiTableFlags.ScrollY;

        if (ImGui.BeginTable("##ryutsu-results", 6, flags, new Vector2(-1f, Math.Min(210f, 34f + (quotes.Count * 26f)))))
        {
            ImGui.TableSetupColumn("Item", ImGuiTableColumnFlags.WidthStretch);
            ImGui.TableSetupColumn("Qty", ImGuiTableColumnFlags.WidthFixed, 36f);
            ImGui.TableSetupColumn("World", ImGuiTableColumnFlags.WidthFixed, 116f);
            ImGui.TableSetupColumn("Unit", ImGuiTableColumnFlags.WidthFixed, 68f);
            ImGui.TableSetupColumn("Total", ImGuiTableColumnFlags.WidthFixed, 76f);
            ImGui.TableSetupColumn("##open", ImGuiTableColumnFlags.WidthFixed, 24f);
            ImGui.TableHeadersRow();

            foreach (var quote in quotes)
            {
                DrawResultRow(quote);
            }

            ImGui.EndTable();
        }

        ImGui.Spacing();
        if (priced.Count > 0)
        {
            Widgets.TextMuted($"{priced.Count} of {quotes.Count} items priced.");
        }

        ImGui.SameLine();
        ImGui.BeginDisabled(route is null);
        if (ImGui.Button("Plan route"))
        {
            route = RoutePlanner.Build(quotes);
        }

        ImGui.EndDisabled();
    }

    private void DrawResultRow(ItemQuote quote)
    {
        ImGui.PushID($"{quote.Item.RawName}#{quote.Item.Quantity}#{quote.Item.ItemId}");

        ImGui.TableNextRow();

        ImGui.TableNextColumn();
        Widgets.ItemIcon(quote.Item.IconId, quote.ListedHq, 20f, quote.Item.DisplayName);
        ImGui.SameLine(0f, 6f);
        ImGui.TextUnformatted(quote.Item.DisplayName);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Click to copy the item name");
            if (ImGui.IsItemClicked())
            {
                ImGui.SetClipboardText(quote.Item.DisplayName);
                SetStatus($"Copied \"{quote.Item.DisplayName}\".", false);
            }
        }

        if (quote.QualityFallback)
        {
            ImGui.SameLine(0f, 5f);
            Widgets.Badge(quote.ListedHq ? "HQ only" : "NQ only", Theme.Cross, "The requested quality had no listings, so the other quality was used.");
        }

        if (quote.LowStock)
        {
            ImGui.SameLine(0f, 5f);
            Widgets.Badge($"x{quote.StackQuantity}", Theme.Cross, $"The cheapest listing only has {quote.StackQuantity} of the {quote.Quantity} you want.");
        }

        if (quote.Error is not null)
        {
            ImGui.SameLine(0f, 5f);
            Widgets.Badge(quote.Error, Theme.Danger, $"This item could not be priced: {quote.Error}");
        }

        ImGui.TableNextColumn();
        ImGui.TextUnformatted(quote.Quantity.ToString("N0"));

        ImGui.TableNextColumn();
        if (quote.Error is not null)
        {
            Widgets.TextMuted("-");
        }
        else
        {
            ImGui.TextUnformatted(quote.World);
            ImGui.SameLine(0f, 4f);
            Widgets.Badge(Widgets.TravelLabel(quote.Travel), Widgets.TravelColor(quote.Travel), Widgets.TravelTooltip(quote.Travel));
        }

        ImGui.TableNextColumn();
        if (quote.Error is not null)
        {
            Widgets.TextMuted("-");
        }
        else
        {
            ImGui.TextColored(Theme.Cross, Widgets.Gil(quote.UnitPrice));
        }

        ImGui.TableNextColumn();
        if (quote.Error is not null)
        {
            Widgets.TextMuted("-");
        }
        else
        {
            ImGui.TextUnformatted(Widgets.Gil(quote.Total));
        }

        ImGui.TableNextColumn();
        if (quote.Item.Resolved && quote.Item.ItemId != 0)
        {
            if (ImGui.SmallButton("..."))
            {
                plugin.PriceListWindow.ShowFor(quote.Item.ItemId, quote.Item.DisplayName, plugin.Scope);
            }

            Widgets.TooltipOnHover("Show every listing for this item");
        }

        ImGui.PopID();
    }

    private void DrawRoute()
    {
        ImGui.Separator();

        if (route is null || route.Steps.Count == 0)
        {
            Widgets.TextMuted("No route yet.");
            return;
        }

        Widgets.SectionHeader("Route", $"{route.Steps.Count} stop(s)");

        const ImGuiTableFlags flags = ImGuiTableFlags.BordersInnerH
            | ImGuiTableFlags.RowBg
            | ImGuiTableFlags.SizingFixedFit;

        if (ImGui.BeginTable("##ryutsu-route", 5, flags))
        {
            ImGui.TableSetupColumn("##done", ImGuiTableColumnFlags.WidthFixed, 24f);
            ImGui.TableSetupColumn("World", ImGuiTableColumnFlags.WidthStretch);
            ImGui.TableSetupColumn("Items", ImGuiTableColumnFlags.WidthFixed, 132f);
            ImGui.TableSetupColumn("Gil", ImGuiTableColumnFlags.WidthFixed, 72f);
            ImGui.TableSetupColumn("##travel", ImGuiTableColumnFlags.WidthFixed, 62f);
            ImGui.TableHeadersRow();

            foreach (var step in route.Steps)
            {
                DrawRouteRow(step);
            }

            ImGui.EndTable();
        }

        ImGui.Spacing();
        ImGui.TextUnformatted("Total");
        ImGui.SameLine(0f, 6f);
        ImGui.TextColored(Theme.Cross, $"{Widgets.Gil(route.Total)} gil");

        if (route.HomeBaseline is { } baseline)
        {
            ImGui.SameLine(0f, 12f);
            Widgets.TextMuted($"home {Widgets.Gil(baseline)}");

            if (route.Savings is { } savings && savings > 0)
            {
                ImGui.SameLine(0f, 8f);
                Widgets.TextGood($"saves {Widgets.Gil(savings)}");
            }
        }

        ImGui.SameLine(0f, 12f);
        if (ImGui.SmallButton("Reset progress"))
        {
            stepsDone.Clear();
        }

        if (plugin.Lifestream.TravelPending)
        {
            ImGui.SameLine(0f, 12f);
            Widgets.TextMuted(plugin.Lifestream.IsBusy ? "Lifestream is travelling..." : "Waiting for Lifestream...");
        }
    }

    private void DrawRouteRow(RouteStep step)
    {
        ImGui.PushID(step.World);
        ImGui.TableNextRow();

        var done = stepsDone.TryGetValue(step.World, out var stored) && stored;

        ImGui.TableNextColumn();
        if (ImGui.Checkbox("##done", ref done))
        {
            stepsDone[step.World] = done;
        }

        ImGui.TableNextColumn();
        if (done)
        {
            Widgets.TextMuted(step.World);
        }
        else
        {
            ImGui.TextUnformatted(step.World);
        }

        ImGui.SameLine(0f, 5f);
        Widgets.Badge(Widgets.TravelLabel(step.Travel), Widgets.TravelColor(step.Travel), Widgets.TravelTooltip(step.Travel));

        ImGui.TableNextColumn();
        var shownIcons = Math.Min(step.Quotes.Count, 6);
        for (var index = 0; index < shownIcons; index++)
        {
            if (index > 0)
            {
                ImGui.SameLine(0f, 2f);
            }

            var quote = step.Quotes[index];
            Widgets.ItemIcon(quote.Item.IconId, quote.ListedHq, 18f, $"{quote.Quantity}x {quote.Item.DisplayName}");
        }

        if (step.Quotes.Count > shownIcons)
        {
            ImGui.SameLine(0f, 4f);
            Widgets.TextMuted($"+{step.Quotes.Count - shownIcons}");
        }

        ImGui.TableNextColumn();
        ImGui.TextColored(Theme.Cross, Widgets.Gil(step.Subtotal));

        ImGui.TableNextColumn();
        DrawTravelButton(step);

        ImGui.PopID();
    }

    private void DrawTravelButton(RouteStep step)
    {
        var lifestream = plugin.Lifestream;
        var reason = lifestream.UnavailableReason();
        if (reason is null && step.Travel == TravelKind.Unreachable)
        {
            reason = "Not reachable from this character.";
        }

        if (reason is null && lifestream.IsBusy)
        {
            reason = "Lifestream is busy with another task.";
        }

        if (reason is not null)
        {
            ImGui.BeginDisabled();
        }

        Theme.PushAccentButton();
        var clicked = ImGui.Button("Market", new Vector2(-1f, 0f));
        Theme.PopAccentButton();

        if (reason is not null)
        {
            ImGui.EndDisabled();
        }

        if (reason is not null)
        {
            Widgets.TooltipOnHover(reason);
        }
        else
        {
            Widgets.TooltipOnHover($"Lifestream: change to {step.World} and open its market board.");
        }

        if (!clicked)
        {
            return;
        }

        var error = lifestream.TravelToMarketBoard(step.World, plugin.Scope.CurrentWorld);
        SetStatus(error ?? $"Travelling to {step.World} and opening the market board...", error is not null);
    }

    private void StartSearch()
    {
        if (searching)
        {
            return;
        }

        var parsed = ShoppingListParser.Parse(queryText);
        if (parsed.Count == 0)
        {
            SetStatus("Paste at least one item first.", true);
            return;
        }

        ItemCatalog.WarmUp();

        foreach (var item in parsed)
        {
            if (ItemCatalog.TryResolve(item.RawName, out var row, out var error))
            {
                item.Resolved = true;
                item.ItemId = row.RowId;
                item.IconId = row.Icon;
                item.Untradable = row.IsUntradable;
                var resolvedName = row.Name.ToString();
                item.DisplayName = string.IsNullOrWhiteSpace(resolvedName) ? item.RawName : resolvedName;
            }
            else
            {
                item.ResolveError = error ?? "not found";
                item.DisplayName = item.RawName;
            }
        }

        plugin.RefreshScope();
        if (!plugin.Scope.Ready)
        {
            SetStatus(plugin.Scope.Problem, true);
            return;
        }

        // Mark before fetching so a failed scan cannot re-trigger itself every frame.
        quotesWorld = plugin.Scope.CurrentWorld;

        quotes = [];
        route = null;
        stepsDone.Clear();

        // Drop any in-flight scan first; CancelSearch() also clears the busy flag it owns.
        CancelSearch();
        searchCts = new CancellationTokenSource();
        searching = true;
        SetStatus($"Fetching {parsed.Count} item(s) on {plugin.Scope.ListingsEndpoint}...");
        _ = RunSearchAsync(parsed, hqOnly, plugin.Scope, searchCts.Token);
    }

    private async Task RunSearchAsync(List<ShoppingItem> parsed, bool hq, ServerScope scope, CancellationToken token)
    {
        try
        {
            var result = await plugin.Scanner.ScanAsync(parsed, scope, hq, token).ConfigureAwait(false);
            var built = RoutePlanner.Build(result);

            _ = Svc.Framework.RunOnFrameworkThread(() =>
            {
                if (token.IsCancellationRequested)
                {
                    return;
                }

                quotes = result;
                route = built;
                searching = false;

                var failed = result.Count(q => q.Error is not null);
                SetStatus(failed == 0
                    ? $"Priced {result.Count} item(s) across {built.Steps.Count} world(s)."
                    : $"{failed} of {result.Count} item(s) could not be priced; see the rows marked in red.");

                Plugin.Config.LastQuery = queryText;
                plugin.SaveConfig();
            });
        }
        catch (OperationCanceledException)
        {
            _ = Svc.Framework.RunOnFrameworkThread(() => searching = false);
        }
        catch (Exception ex)
        {
            Svc.Log.Warning(ex, "[Ryutsu] price scan failed");
            _ = Svc.Framework.RunOnFrameworkThread(() =>
            {
                searching = false;
                SetStatus(ex.Message, true);
            });
        }
    }

    private void CancelSearch()
    {
        try
        {
            searchCts?.Cancel();
            searchCts?.Dispose();
        }
        catch (ObjectDisposedException)
        {
            // already disposed
        }

        searchCts = null;
        searching = false;
    }

    public void Dispose()
    {
        CancelSearch();
        CancelExchange();
    }
}
