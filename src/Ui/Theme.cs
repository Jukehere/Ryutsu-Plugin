using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Ryutsu.Ui;

/// <summary>Colors and small helpers matching the website's indigo-on-neutral look.</summary>
internal static class Theme
{
    public static readonly Vector4 Accent = new(0.388f, 0.400f, 0.945f, 1.000f); // #6366F1
    public static readonly Vector4 AccentBright = new(0.647f, 0.706f, 0.988f, 1.000f); // #A5B4FC
    public static readonly Vector4 Here = new(0.235f, 0.745f, 0.420f, 1.000f); // green: you are here
    public static readonly Vector4 Visit = new(0.278f, 0.580f, 0.949f, 1.000f); // blue: world visit
    public static readonly Vector4 Cross = new(0.949f, 0.663f, 0.204f, 1.000f); // amber: DC travel
    public static readonly Vector4 Danger = new(0.898f, 0.325f, 0.325f, 1.000f);
    public static readonly Vector4 Muted = new(0.640f, 0.640f, 0.680f, 1.000f);
    public static readonly Vector4 Good = new(0.235f, 0.745f, 0.500f, 1.000f);

    /// <summary>Turns a "go to the market board" button indigo.</summary>
    public static void PushAccentButton()
    {
        ImGui.PushStyleColor(ImGuiCol.Button, Accent);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.470f, 0.480f, 0.980f, 1f));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, new Vector4(0.330f, 0.340f, 0.860f, 1f));
        ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1f, 1f, 1f, 1f));
    }

    public static void PopAccentButton() => ImGui.PopStyleColor(4);

    /// <summary>Pushes the style values that give the window its soft, rounded look.</summary>
    public static void PushRounded()
    {
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 5f);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, 6f);
        ImGui.PushStyleVar(ImGuiStyleVar.PopupRounding, 6f);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(7f, 4f));
    }

    public static void PopRounded() => ImGui.PopStyleVar(4);

    public static uint ToU32(Vector4 color) => ImGui.GetColorU32(color);
}
