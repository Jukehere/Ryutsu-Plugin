using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using ECommons.DalamudServices;
using Ryutsu.Core;

namespace Ryutsu.Ui;

internal sealed partial class MainWindow
{
    private int exchangeTableIndex;
    private ExchangeResult? exchangeResult;
    private bool exchangeLoading;
    private string? exchangeStatus;
    private int exchangeSortColumn = 5;
    private bool exchangeSortDescending = true;
    private ExchangeRow? exchangeCalcRow;
    private int exchangeCalcQuantity = 1;
    private bool exchangeCalcRequested;
    private CancellationTokenSource? exchangeCts;

    private static readonly string[] ExchangeSortLabels = ["Item", "Cost", "Price", "Sales/wk", "Qty/wk", "Gil per unit"];

    private void DrawExchange()
    {
        var tables = ExchangeData.Tables;

        if (exchangeResult is null && !exchangeLoading && exchangeStatus is null)
        {
            LoadExchange();
        }

        if (ImGui.Button("Refresh"))
        {
            LoadExchange();
        }

        ImGui.SameLine();
        ImGui.SetNextItemWidth(238f);
        var labels = tables.Select(t => t.Label).ToArray();
        if (ImGui.Combo("##exchange-currency", ref exchangeTableIndex, labels, labels.Length))
        {
            LoadExchange();
        }

        ImGui.SameLine();
        if (exchangeLoading)
        {
            Widgets.TextMuted("Loading market data...");
        }
        else if (exchangeResult?.Error is { } error)
        {
            Widgets.TextDanger(error);
        }
        else
        {
            Widgets.TextMuted($"scope: {plugin.Scope.ListingsEndpoint} - sales: {plugin.Scope.CurrentWorld}");
        }

        var table = tables[Math.Clamp(exchangeTableIndex, 0, tables.Count - 1)];
        DrawCurrencyIcon(table);

        var rows = exchangeResult?.Rows ?? [];
        if (rows.Count == 0)
        {
            Widgets.TextMuted(exchangeLoading ? string.Empty : "Load a currency to rank its rewards.");
            return;
        }

        DrawExchangeTable(table, rows);
        DrawExchangeCalculator(table);
    }

    private void DrawCurrencyIcon(CurrencyTable table)
    {
        if (table.CurrencyItemName is null)
        {
            return;
        }

        if (!ItemCatalog.TryResolve(table.CurrencyItemName, out var item, out _))
        {
            return;
        }

        ImGui.SameLine();
        Widgets.ItemIcon(item.Icon, false, 20f, table.Label);
    }

    private void DrawExchangeTable(CurrencyTable table, List<ExchangeRow> rows)
    {
        var sorted = SortExchangeRows(rows);

        const ImGuiTableFlags flags = ImGuiTableFlags.BordersInnerH
            | ImGuiTableFlags.RowBg
            | ImGuiTableFlags.SizingFixedFit
            | ImGuiTableFlags.ScrollY;

        if (!ImGui.BeginTable("##ryutsu-exchange", 6, flags, new Vector2(-1f, 260f)))
        {
            return;
        }

        ImGui.TableSetupColumn("Item", ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableSetupColumn("Cost", ImGuiTableColumnFlags.WidthFixed, 52f);
        ImGui.TableSetupColumn("Price", ImGuiTableColumnFlags.WidthFixed, 66f);
        ImGui.TableSetupColumn("Sales/wk", ImGuiTableColumnFlags.WidthFixed, 64f);
        ImGui.TableSetupColumn("Qty/wk", ImGuiTableColumnFlags.WidthFixed, 58f);
        ImGui.TableSetupColumn($"Gil/{table.Unit}", ImGuiTableColumnFlags.WidthFixed, 76f);

        ImGui.TableNextRow(ImGuiTableRowFlags.Headers);
        for (var column = 0; column < ExchangeSortLabels.Length; column++)
        {
            ImGui.TableSetColumnIndex(column);
            var label = ExchangeSortLabels[column];
            var mark = exchangeSortColumn == column ? (exchangeSortDescending ? " v" : " ^") : string.Empty;
            if (ImGui.Selectable($"{label}{mark}##sort{column}", false, ImGuiSelectableFlags.DontClosePopups))
            {
                if (exchangeSortColumn == column)
                {
                    exchangeSortDescending = !exchangeSortDescending;
                }
                else
                {
                    exchangeSortColumn = column;
                    exchangeSortDescending = true;
                }
            }
        }

        foreach (var row in sorted)
        {
            ImGui.PushID(row.RawName);
            ImGui.TableNextRow();

            ImGui.TableNextColumn();
            Widgets.ItemIcon(row.IconId, row.ListedHq, 18f, row.DisplayName);
            ImGui.SameLine(0f, 5f);
            if (ImGui.Selectable(row.DisplayName, false, ImGuiSelectableFlags.SpanAllColumns))
            {
                exchangeCalcRow = row;
                exchangeCalcQuantity = 1;
                exchangeCalcRequested = true;
            }

            if (row.Error is not null)
            {
                Widgets.TooltipOnHover($"Not priced: {row.Error}");
            }
            else
            {
                Widgets.TooltipOnHover("Click for a gil calculator");
            }

            ImGui.TableNextColumn();
            ImGui.TextUnformatted(row.Cost.ToString("N0"));

            ImGui.TableNextColumn();
            if (row.Error is not null)
            {
                Widgets.TextMuted("-");
            }
            else
            {
                ImGui.TextColored(Theme.Cross, Widgets.Gil(row.MinPrice));
            }

            ImGui.TableNextColumn();
            if (!row.HasHistory)
            {
                Widgets.TextMuted("-");
            }
            else
            {
                ImGui.TextUnformatted(row.WeeklySales.ToString("N0"));
            }

            ImGui.TableNextColumn();
            if (!row.HasHistory)
            {
                Widgets.TextMuted("-");
            }
            else
            {
                ImGui.TextUnformatted(row.QuantityPerWeek.ToString("N0"));
            }

            ImGui.TableNextColumn();
            if (row.Error is null && row.ValuePerUnit > 0)
            {
                ImGui.TextColored(Theme.Good, row.ValuePerUnit.ToString("F2"));
            }
            else
            {
                Widgets.TextMuted("-");
            }

            ImGui.PopID();
        }

        ImGui.EndTable();
    }

    private List<ExchangeRow> SortExchangeRows(List<ExchangeRow> rows)
    {
        var ordered = exchangeSortColumn switch
        {
            0 => OrderBy(rows, r => r.DisplayName),
            1 => OrderBy(rows, r => r.Cost),
            2 => OrderBy(rows, r => r.MinPrice),
            3 => OrderBy(rows, r => r.WeeklySales),
            4 => OrderBy(rows, r => r.QuantityPerWeek),
            _ => OrderBy(rows, r => r.ValuePerUnit),
        };

        return ordered.ToList();
    }

    private IOrderedEnumerable<ExchangeRow> OrderBy<TKey>(List<ExchangeRow> rows, Func<ExchangeRow, TKey> selector)
        => exchangeSortDescending ? rows.OrderByDescending(selector) : rows.OrderBy(selector);

    private void DrawExchangeCalculator(CurrencyTable table)
    {
        if (exchangeCalcRequested)
        {
            ImGui.OpenPopup("##ryutsu-exchange-calc");
            exchangeCalcRequested = false;
        }

        if (!ImGui.BeginPopup("##ryutsu-exchange-calc"))
        {
            return;
        }

        if (exchangeCalcRow is { } row)
        {
            ImGui.TextUnformatted(row.DisplayName);
            ImGui.TextDisabled($"{row.Cost:N0} {table.Unit}(s) each - cheapest {Widgets.Gil(row.MinPrice)} gil");

            ImGui.SetNextItemWidth(90f);
            ImGui.InputInt("Amount", ref exchangeCalcQuantity);
            exchangeCalcQuantity = Math.Clamp(exchangeCalcQuantity, 1, 999_999);

            var revenue = (long)exchangeCalcQuantity * row.MinPrice;
            var currency = (long)exchangeCalcQuantity * row.Cost;

            ImGui.TextUnformatted($"Sells for {Widgets.Gil(revenue)} gil");
            ImGui.TextDisabled($"Spends {currency:N0} {table.Unit}(s)");
            ImGui.TextColored(Theme.Good, $"{row.ValuePerUnit:F2} gil per {table.Unit}");
        }

        if (ImGui.Button("Close"))
        {
            ImGui.CloseCurrentPopup();
        }

        ImGui.EndPopup();
    }

    private void LoadExchange()
    {
        if (exchangeLoading)
        {
            return;
        }

        CancelExchange();

        plugin.RefreshScope();
        var table = ExchangeData.Tables[Math.Clamp(exchangeTableIndex, 0, ExchangeData.Tables.Count - 1)];
        var scope = plugin.Scope;

        exchangeLoading = true;
        exchangeStatus = null;
        exchangeResult = null;

        exchangeCts = new CancellationTokenSource();
        _ = LoadExchangeAsync(table, scope, exchangeCts.Token);
    }

    private async Task LoadExchangeAsync(CurrencyTable table, ServerScope scope, CancellationToken token)
    {
        try
        {
            var result = await plugin.ExchangeAnalyzer.LoadAsync(table, scope, token).ConfigureAwait(false);

            _ = Svc.Framework.RunOnFrameworkThread(() =>
            {
                if (token.IsCancellationRequested)
                {
                    return;
                }

                exchangeResult = result;
                exchangeLoading = false;
                exchangeStatus = $"{result.Rows.Count} entries";
            });
        }
        catch (OperationCanceledException)
        {
            _ = Svc.Framework.RunOnFrameworkThread(() => exchangeLoading = false);
        }
        catch (Exception ex)
        {
            Svc.Log.Warning(ex, "[Ryutsu] exchange load failed");
            _ = Svc.Framework.RunOnFrameworkThread(() =>
            {
                exchangeLoading = false;
                exchangeStatus = ex.Message;
            });
        }
    }

    private void CancelExchange()
    {
        try
        {
            exchangeCts?.Cancel();
            exchangeCts?.Dispose();
        }
        catch (ObjectDisposedException)
        {
            // already gone
        }

        exchangeCts = null;
        exchangeLoading = false;
    }
}
