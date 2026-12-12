using System;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Ryutsu.Core;

namespace Ryutsu.Ui;

internal sealed partial class MainWindow
{
    private string newListName = string.Empty;
    private bool listsPopupRequested;
    private bool helpPopupRequested;

    private void DrawListsButton()
    {
        if (ImGui.Button("Lists"))
        {
            listsPopupRequested = true;
        }

        Widgets.TooltipOnHover("Save and load shopping lists");
    }

    private void DrawHelpButton()
    {
        if (ImGui.Button("?"))
        {
            helpPopupRequested = true;
        }

        Widgets.TooltipOnHover("How Ryutsu works");
    }

    private void DrawPopupWindows()
    {
        DrawListsPopup();
        DrawHelpPopup();
    }

    private void DrawListsPopup()
    {
        if (listsPopupRequested)
        {
            ImGui.OpenPopup("##ryutsu-lists");
            listsPopupRequested = false;
        }

        if (!ImGui.BeginPopup("##ryutsu-lists"))
        {
            return;
        }

        Widgets.SectionHeader("Saved lists");

        ImGui.SetNextItemWidth(170f);
        ImGui.InputText("##list-name", ref newListName, 64);
        ImGui.SameLine();
        if (ImGui.Button("Save current"))
        {
            SaveCurrentList();
        }

        ImGui.Separator();

        if (Plugin.Config.SavedLists.Count == 0)
        {
            Widgets.TextMuted("No saved lists yet.");
        }

        foreach (var list in Plugin.Config.SavedLists.ToList())
        {
            ImGui.PushID(list.Name);

            if (ImGui.SmallButton("Load"))
            {
                LoadList(list);
                ImGui.PopID();
                break;
            }

            ImGui.SameLine();
            ImGui.TextUnformatted(list.Name);
            ImGui.SameLine();
            if (ImGui.SmallButton("Delete"))
            {
                Plugin.Config.SavedLists.Remove(list);
                plugin.SaveConfig();
            }

            ImGui.PopID();
        }

        ImGui.EndPopup();
    }

    private void DrawHelpPopup()
    {
        if (helpPopupRequested)
        {
            ImGui.OpenPopup("##ryutsu-help");
            helpPopupRequested = false;
        }

        if (!ImGui.BeginPopup("##ryutsu-help"))
        {
            return;
        }

        ImGui.PushTextWrapPos(ImGui.GetFontSize() * 26f);

        Widgets.SectionHeader("How Ryutsu works");
        ImGui.TextUnformatted(
            "1. Paste your shopping list, one item per line.\n" +
            "2. Pick NQ or HQ, then press Search.\n" +
            "3. Ryutsu reads your character's world, works out which worlds you can reach, " +
            "and picks the cheapest reachable listing for every item.\n" +
            "4. The route groups those listings by world and gives every stop a Lifestream " +
            "button that changes world and opens that world's market board.");

        ImGui.Spacing();
        Widgets.SectionHeader("List formats");
        ImGui.TextUnformatted("4x Claro Walnut Lumber\n- 10 Hoptrap Leaf\n8 x Effervescent Water\n5 Ra'Kaznar Ingot\nTitanium Gold Nugget");

        ImGui.Spacing();
        Widgets.SectionHeader("Scope");
        ImGui.TextUnformatted(
            "This data center = your World Visit set.\n" +
            "Whole region = adds Data Center Travel worlds your character may visit.\n" +
            "Worlds you cannot reach are never picked, even when they are cheaper.");

        ImGui.Spacing();
        Widgets.SectionHeader("Data");
        ImGui.TextUnformatted("Prices and sales come from Universalis. Items come from your game data, not a web service.");

        ImGui.PopTextWrapPos();

        if (ImGui.Button("Close"))
        {
            ImGui.CloseCurrentPopup();
        }

        ImGui.EndPopup();
    }

    private void SaveCurrentList()
    {
        var name = newListName.Trim();
        if (name.Length == 0)
        {
            SetStatus("Give the list a name first.", true);
            return;
        }

        if (string.IsNullOrWhiteSpace(queryText))
        {
            SetStatus("There is nothing to save yet.", true);
            return;
        }

        var existing = Plugin.Config.SavedLists
            .FirstOrDefault(list => list.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

        if (existing is null)
        {
            existing = new SavedList { Name = name };
            Plugin.Config.SavedLists.Add(existing);
        }

        existing.Text = queryText;
        existing.HqOnly = hqOnly;
        existing.ScopeMode = plugin.Scope.Mode;
        plugin.SaveConfig();
        SetStatus($"Saved \"{name}\".", false);
    }

    private void LoadList(SavedList list)
    {
        queryText = list.Text;
        hqOnly = list.HqOnly;

        Plugin.Config.HqOnly = hqOnly;
        Plugin.Config.ScopeMode = list.ScopeMode;
        plugin.SaveConfig();
        plugin.RefreshScope();

        quotes = [];
        route = null;
        stepsDone.Clear();
        SetStatus($"Loaded \"{list.Name}\".", false);

        ImGui.CloseCurrentPopup();

        if (!string.IsNullOrWhiteSpace(queryText))
        {
            StartSearch();
        }
    }
}
