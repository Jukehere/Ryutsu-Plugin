using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using ECommons.DalamudServices;
using Ryutsu.Core;

namespace Ryutsu.Ui;

internal static class Widgets
{
    private static readonly Vector2 BadgePadding = new(5f, 1f);

    public static void TextMuted(string text)
    {
        ImGui.TextColored(Theme.Muted, text);
    }

    public static void TextGood(string text)
    {
        ImGui.TextColored(Theme.Good, text);
    }

    public static void TextDanger(string text)
    {
        ImGui.TextColored(Theme.Danger, text);
    }

    /// <summary>Draws a game item icon; falls back to a neutral swatch if the texture is unavailable.</summary>
    public static void ItemIcon(uint iconId, bool hq, float size, string? tooltip = null)
    {
        var drawn = false;
        if (iconId != 0)
        {
            try
            {
                var texture = Svc.Texture.GetFromGameIcon(new GameIconLookup(iconId, itemHq: hq)).GetWrapOrEmpty();
                if (texture is { Width: > 0 })
                {
                    ImGui.Image(texture.Handle, new Vector2(size, size));
                    drawn = true;
                }
            }
            catch (Exception ex)
            {
                Svc.Log.Debug(ex, "[Ryutsu] icon draw failed");
            }
        }

        if (!drawn)
        {
            var drawList = ImGui.GetWindowDrawList();
            var origin = ImGui.GetCursorScreenPos();
            drawList.AddRectFilled(origin, origin + new Vector2(size, size), Theme.ToU32(Theme.Muted), 3f);
            ImGui.Dummy(new Vector2(size, size));
        }

        if (tooltip is not null && ImGui.IsItemHovered())
        {
            ImGui.BeginTooltip();
            ImGui.TextUnformatted(tooltip);
            ImGui.EndTooltip();
        }
    }

    /// <summary>A small pill-shaped label, like the travel-kind chips on the website.</summary>
    public static void Badge(string text, Vector4 color, string? tooltip = null)
    {
        var drawList = ImGui.GetWindowDrawList();
        var textSize = ImGui.CalcTextSize(text);
        var origin = ImGui.GetCursorScreenPos();
        var padding = new Vector2(BadgePadding.X * 2f, BadgePadding.Y * 2f);
        var boxMin = origin + new Vector2(0f, 1f);
        var boxMax = boxMin + textSize + padding;
        drawList.AddRectFilled(boxMin, boxMax, Theme.ToU32(color with { W = 0.22f }), 4f);
        drawList.AddRect(boxMin, boxMax, Theme.ToU32(color with { W = 0.65f }), 4f);
        drawList.AddText(boxMin + BadgePadding, Theme.ToU32(color), text);
        ImGui.Dummy(textSize + padding + new Vector2(0f, 1f));

        if (tooltip is not null && ImGui.IsItemHovered())
        {
            ImGui.BeginTooltip();
            ImGui.TextUnformatted(tooltip);
            ImGui.EndTooltip();
        }
    }

    public static void SectionHeader(string title, string? hint = null)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.AccentBright);
        ImGui.TextUnformatted(title);
        ImGui.PopStyleColor();
        if (hint is not null)
        {
            ImGui.SameLine();
            TextMuted(hint);
        }

        ImGui.Separator();
    }

    public static string TravelLabel(TravelKind kind) => kind switch
    {
        TravelKind.Here => "here",
        TravelKind.WorldVisit => "visit",
        TravelKind.DataCenterTravel => "DC travel",
        _ => "unreachable",
    };

    public static Vector4 TravelColor(TravelKind kind) => kind switch
    {
        TravelKind.Here => Theme.Here,
        TravelKind.WorldVisit => Theme.Visit,
        TravelKind.DataCenterTravel => Theme.Cross,
        _ => Theme.Muted,
    };

    public static string TravelTooltip(TravelKind kind) => kind switch
    {
        TravelKind.Here => "You are already on this world.",
        TravelKind.WorldVisit => "Same data center: a normal World Visit is enough.",
        TravelKind.DataCenterTravel => "Different data center in your region. Needs Data Center Travel and a relog, so Lifestream's \"Allow Data Center Travel\" option has to be on.",
        _ => "Not reachable from this character.",
    };

    public static string Gil(long value) => value.ToString("N0");

    public static void TooltipOnHover(string text)
    {
        if (!ImGui.IsItemHovered())
        {
            return;
        }

        ImGui.BeginTooltip();
        ImGui.PushTextWrapPos(ImGui.GetFontSize() * 22f);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
        ImGui.EndTooltip();
    }

    public static void CopyToClipboard(string text)
    {
        ImGui.SetClipboardText(text);
    }
}
