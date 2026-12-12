using System;
using System.Collections.Generic;
using System.Linq;
using ECommons.DalamudServices;
using ECommons.ExcelServices;
using ECommons.GameHelpers;
using Ryutsu.Ipc;

namespace Ryutsu.Core;

public enum ScopeMode
{
    /// <summary>Worlds of the data center the character is currently standing in (World Visit).</summary>
    ThisDataCenter,

    /// <summary>Every reachable world in the region (World Visit + Data Center Travel).</summary>
    WholeRegion,
}

/// <summary>
/// Reads the character's world and turns it into the list of worlds the character can
/// actually travel to and buy from, so prices from unreachable worlds never win.
/// </summary>
internal sealed class ServerScope
{
    private readonly Dictionary<string, WorldEntry> byName = new(StringComparer.OrdinalIgnoreCase);

    public bool Ready { get; private set; }
    public string Problem { get; private set; } = string.Empty;

    public string CurrentWorld { get; private set; } = string.Empty;
    public string HomeWorld { get; private set; } = string.Empty;
    public string CurrentDataCenter { get; private set; } = string.Empty;
    public string HomeDataCenter { get; private set; } = string.Empty;

    public uint CurrentDataCenterId { get; private set; }
    public uint CurrentRegionId { get; private set; }
    public string RegionEndpoint { get; private set; } = string.Empty;
    public string RegionLabel { get; private set; } = string.Empty;

    public ScopeMode Mode { get; private set; } = ScopeMode.ThisDataCenter;

    public IReadOnlyList<WorldEntry> ShopWorlds { get; private set; } = [];

    /// <summary>Universalis scope used for price queries (a data center name or a region name).</summary>
    public string ListingsEndpoint
    {
        get
        {
            if (Mode == ScopeMode.WholeRegion && RegionEndpoint.Length > 0)
            {
                return RegionEndpoint;
            }

            return CurrentDataCenter;
        }
    }

    /// <summary>A scope that has not read the character yet; safe to create off the main thread.</summary>
    public static ServerScope Empty(string problem) => new() { Problem = problem };

    public static ServerScope Build(ScopeMode mode, LifestreamIpc lifestream)
    {
        var scope = new ServerScope { Mode = mode };

        if (!Player.Available)
        {
            scope.Problem = "Not logged in.";
            return scope;
        }

        var currentWorldRef = Player.CurrentWorld;
        if (!currentWorldRef.IsValid || currentWorldRef.ValueNullable is not { } currentWorld)
        {
            scope.Problem = "Character world unknown.";
            return scope;
        }

        if (currentWorld.DataCenter.ValueNullable is not { } currentDc)
        {
            scope.Problem = "Data center unknown.";
            return scope;
        }

        var homeWorldRef = Player.HomeWorld;
        var homeWorld = homeWorldRef.ValueNullable;
        var homeDc = homeWorld?.DataCenter.ValueNullable;

        scope.CurrentWorld = currentWorld.Name.ToString();
        scope.CurrentDataCenter = currentDc.Name.ToString();
        scope.CurrentDataCenterId = currentDc.RowId;
        scope.CurrentRegionId = currentDc.Region.RowId;

        scope.HomeWorld = homeWorld?.Name.ToString() ?? scope.CurrentWorld;
        scope.HomeDataCenter = homeDc?.Name.ToString() ?? scope.CurrentDataCenter;

        scope.RegionEndpoint = RegionToEndpoint(scope.CurrentRegionId);
        scope.RegionLabel = RegionToLabel(scope.CurrentRegionId);

        if (scope.RegionEndpoint.Length == 0)
        {
            scope.Problem = "This client's region has no Universalis market data.";
            return scope;
        }

        var sheet = Svc.Data.GetExcelSheet<Lumina.Excel.Sheets.World>();
        if (sheet is null)
        {
            scope.Problem = "World sheet unavailable.";
            return scope;
        }

        var all = new List<WorldEntry>();
        foreach (var world in sheet)
        {
            if (!world.IsPublic())
            {
                continue;
            }

            var region = (uint)world.GetRegion();
            if (region == 0)
            {
                continue;
            }

            if (world.DataCenter.ValueNullable is not { } dc)
            {
                continue;
            }

            var name = world.Name.ToString();
            if (name.Length == 0)
            {
                continue;
            }

            var travel = scope.Classify(name, dc.RowId, region, lifestream);
            var entry = new WorldEntry(
                world.RowId,
                name,
                dc.Name.ToString(),
                dc.RowId,
                region,
                travel,
                name.Equals(scope.HomeWorld, StringComparison.OrdinalIgnoreCase));

            all.Add(entry);
            scope.byName[name] = entry;
        }

        scope.ShopWorlds = all
            .Where(w => w.Reachable)
            .Where(w => mode == ScopeMode.WholeRegion
                ? w.RegionId == scope.CurrentRegionId
                : w.DataCenterId == scope.CurrentDataCenterId)
            .OrderBy(w => w.Travel)
            .ThenBy(w => w.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        scope.Ready = true;
        return scope;
    }

    public bool TryGetWorld(string? name, out WorldEntry entry)
    {
        if (!string.IsNullOrEmpty(name) && byName.TryGetValue(name, out var found))
        {
            entry = found;
            return true;
        }

        entry = null!;
        return false;
    }

    /// <summary>True when a listing on this world is inside the selected shopping scope.</summary>
    public bool IsShopWorld(string? worldName) => TryGetWorld(worldName, out _);

    public bool IsHomeWorld(string? worldName) =>
        !string.IsNullOrEmpty(worldName) && worldName.Equals(HomeWorld, StringComparison.OrdinalIgnoreCase);

    private TravelKind Classify(string worldName, uint dataCenterId, uint regionId, LifestreamIpc lifestream)
    {
        if (worldName.Equals(CurrentWorld, StringComparison.OrdinalIgnoreCase))
        {
            return TravelKind.Here;
        }

        if (dataCenterId == CurrentDataCenterId)
        {
            return TravelKind.WorldVisit;
        }

        // Cross-region travel does not exist, so those worlds can never be shopped.
        if (regionId != CurrentRegionId)
        {
            return TravelKind.Unreachable;
        }

        var cross = lifestream.CanVisitCrossDataCenter(worldName);
        if (cross == true)
        {
            return TravelKind.DataCenterTravel;
        }

        var same = lifestream.CanVisitSameDataCenter(worldName);
        if (same == true)
        {
            return TravelKind.WorldVisit;
        }

        if (cross == false && same == false)
        {
            return TravelKind.Unreachable;
        }

        return TravelKind.DataCenterTravel;
    }

    private static string RegionToEndpoint(uint regionId) => regionId switch
    {
        1 => "Japan",
        2 => "North-America",
        3 => "Europe",
        4 => "Oceania",
        _ => string.Empty,
    };

    private static string RegionToLabel(uint regionId) => regionId switch
    {
        1 => "Japan",
        2 => "North America",
        3 => "Europe",
        4 => "Oceania",
        _ => "unknown",
    };
}
