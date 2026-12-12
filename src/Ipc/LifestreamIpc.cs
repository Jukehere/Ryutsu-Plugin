using System;
using System.Linq;
using Dalamud.Plugin.Ipc;
using ECommons.DalamudServices;

namespace Ryutsu.Ipc;

/// <summary>
/// Lifestream IPC. <c>Lifestream.ExecuteCommand</c> runs the normal <c>/li</c> parser, so
/// <c>"&lt;world&gt; mb"</c> changes world and then walks to Ul'dah's market board — the same
/// path Lifestream itself uses for <c>/li &lt;world&gt; mb</c>.
/// </summary>
internal sealed class LifestreamIpc
{
    private readonly ICallGateSubscriber<string, object>? executeCommand;
    private readonly ICallGateSubscriber<bool>? isBusy;
    private readonly ICallGateSubscriber<string, bool>? canVisitSameDc;
    private readonly ICallGateSubscriber<string, bool>? canVisitCrossDc;

    private DateTime travelRequestedAt = DateTime.MinValue;
    private bool travelPending;

    public LifestreamIpc()
    {
        try
        {
            executeCommand = Svc.PluginInterface.GetIpcSubscriber<string, object>("Lifestream.ExecuteCommand");
            isBusy = Svc.PluginInterface.GetIpcSubscriber<bool>("Lifestream.IsBusy");
            canVisitSameDc = Svc.PluginInterface.GetIpcSubscriber<string, bool>("Lifestream.CanVisitSameDC");
            canVisitCrossDc = Svc.PluginInterface.GetIpcSubscriber<string, bool>("Lifestream.CanVisitCrossDC");
        }
        catch (Exception ex)
        {
            Svc.Log.Warning(ex, "[Ryutsu] could not bind Lifestream IPC");
        }
    }

    public bool Installed => IsPluginInstalled("Lifestream", out _);

    public bool Loaded => IsPluginInstalled("Lifestream", out var loaded) && loaded;

    public bool CanTravel => Loaded && executeCommand?.HasAction == true;

    public bool IsBusy
    {
        get
        {
            try
            {
                return isBusy?.InvokeFunc() == true;
            }
            catch
            {
                return false;
            }
        }
    }

    public bool TravelPending => travelPending;

    public string? UnavailableReason()
    {
        if (!Installed)
        {
            return "Lifestream is not installed.";
        }

        return !Loaded ? "Lifestream is installed but not enabled." : null;
    }

    /// <summary>Asks Lifestream directly; null when the gate is unavailable.</summary>
    public bool? CanVisitSameDataCenter(string world) => InvokeGate(canVisitSameDc, world);

    /// <summary>Asks Lifestream directly; null when the gate is unavailable.</summary>
    public bool? CanVisitCrossDataCenter(string world) => InvokeGate(canVisitCrossDc, world);

    /// <summary>
    /// Sends Lifestream to <paramref name="world"/> and to that world's market board.
    /// Returns null on success, otherwise a short user-facing reason.
    /// </summary>
    public string? TravelToMarketBoard(string world, string currentWorld)
    {
        if (!Loaded)
        {
            return UnavailableReason() ?? "Lifestream is not available.";
        }

        if (executeCommand?.HasAction != true)
        {
            return "Lifestream's command IPC is not ready.";
        }

        var onWorldAlready = world.Equals(currentWorld, StringComparison.OrdinalIgnoreCase);
        var command = onWorldAlready ? "mb" : $"{world} mb";

        try
        {
            executeCommand.InvokeAction(command);
            travelRequestedAt = DateTime.UtcNow;
            travelPending = true;
            Svc.Log.Information($"[Ryutsu] Lifestream: /li {command}");
            return null;
        }
        catch (Exception ex)
        {
            Svc.Log.Warning(ex, "[Ryutsu] Lifestream IPC call failed");
            return "Lifestream rejected the travel request (see /xllog).";
        }
    }

    /// <summary>Clears the pending flag once Lifestream has started and finished a task.</summary>
    public void Tick()
    {
        if (!travelPending)
        {
            return;
        }

        var elapsed = DateTime.UtcNow - travelRequestedAt;
        if (elapsed > TimeSpan.FromMinutes(3))
        {
            travelPending = false;
            return;
        }

        // Lifestream raises IsBusy while it works; once we see it busy and then idle, we are done.
        if (elapsed > TimeSpan.FromSeconds(2) && !IsBusy)
        {
            travelPending = false;
        }
    }

    private static bool? InvokeGate(ICallGateSubscriber<string, bool>? gate, string argument)
    {
        if (gate?.HasFunction != true)
        {
            return null;
        }

        try
        {
            return gate.InvokeFunc(argument);
        }
        catch
        {
            return null;
        }
    }

    private static bool IsPluginInstalled(string internalName, out bool loaded)
    {
        loaded = false;
        try
        {
            var plugin = Svc.PluginInterface.InstalledPlugins
                .FirstOrDefault(p => p.InternalName.Equals(internalName, StringComparison.OrdinalIgnoreCase));
            if (plugin is null)
            {
                return false;
            }

            loaded = plugin.IsLoaded;
            return true;
        }
        catch
        {
            return false;
        }
    }
}
