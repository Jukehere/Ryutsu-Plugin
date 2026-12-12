using System;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using ECommons;
using ECommons.Configuration;
using ECommons.DalamudServices;
using ECommons.GameHelpers;
using Ryutsu.Core;
using Ryutsu.Ipc;
using Ryutsu.Ui;

namespace Ryutsu;

public sealed class Plugin : IDalamudPlugin
{
    internal const string CommandName = "/ryutsu";
    internal const string ShortCommandName = "/ryu";

    internal static Plugin P { get; private set; } = null!;
    internal static Configuration Config { get; private set; } = null!;

    public string Name => "Ryutsu";

    private readonly WindowSystem windowSystem = new("Ryutsu");
    private readonly MainWindow mainWindow;

    private DateTime nextScopeCheck;

    internal UniversalIs Universalis { get; }
    internal PriceScanner Scanner { get; }
    internal ExchangeAnalyzer ExchangeAnalyzer { get; }
    internal LifestreamIpc Lifestream { get; }
    internal ServerScope Scope { get; private set; }
    internal PriceListWindow PriceListWindow { get; }

    public Plugin(IDalamudPluginInterface pi)
    {
        P = this;
        ECommonsMain.Init(pi, this);

        Config = EzConfig.Init<Configuration>();

        Universalis = new UniversalIs(pi.Manifest.AssemblyVersion?.ToString() ?? "dev");
        Scanner = new PriceScanner(Universalis);
        ExchangeAnalyzer = new ExchangeAnalyzer(Universalis);
        Lifestream = new LifestreamIpc();

        // Dalamud builds plugins off the main thread, so the character cannot be read here.
        // The framework update below fills this in on the first frame.
        Scope = ServerScope.Empty("Waiting for your character...");

        PriceListWindow = new PriceListWindow(this);
        mainWindow = new MainWindow(this);
        windowSystem.AddWindow(PriceListWindow);
        windowSystem.AddWindow(mainWindow);

        var command = new CommandInfo(OnCommand) { HelpMessage = "Toggle the Ryutsu window. '/ryutsu <item>' prefills the list." };
        Svc.Commands.AddHandler(CommandName, command);
        Svc.Commands.AddHandler(ShortCommandName, command);

        Svc.PluginInterface.UiBuilder.Draw += windowSystem.Draw;
        Svc.PluginInterface.UiBuilder.OpenMainUi += OpenMainUi;
        Svc.PluginInterface.UiBuilder.OpenConfigUi += OpenMainUi;
        Svc.Framework.Update += OnFrameworkUpdate;

        Svc.Log.Information("[Ryutsu] loaded");
    }

    internal void RefreshScope() => Scope = ServerScope.Build(Config.ScopeMode, Lifestream);

    internal void SaveConfig() => EzConfig.Save();

    /// <summary>Keeps the reachable-world list in sync with the character, on the main thread.</summary>
    private void OnFrameworkUpdate(IFramework framework)
    {
        var now = DateTime.UtcNow;
        if (now < nextScopeCheck)
        {
            return;
        }

        nextScopeCheck = now.AddMilliseconds(500);

        try
        {
            if (!Player.Available)
            {
                return;
            }

            var currentWorld = Player.CurrentWorldName;
            if (Scope.Ready && Scope.CurrentWorld.Equals(currentWorld, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            RefreshScope();
            if (Scope.Ready)
            {
                Svc.Log.Information($"[Ryutsu] {Scope.ShopWorlds.Count} shoppable worlds from {Scope.CurrentWorld} ({Scope.CurrentDataCenter})");
            }
            else
            {
                Svc.Log.Warning($"[Ryutsu] could not read character: {Scope.Problem}");
            }
        }
        catch (Exception ex)
        {
            Svc.Log.Error(ex, "[Ryutsu] scope refresh failed");
        }
    }

    private void OnCommand(string command, string args)
    {
        if (!string.IsNullOrWhiteSpace(args))
        {
            mainWindow.AppendToQuery(args);
        }

        mainWindow.Toggle();
    }

    private void OpenMainUi() => mainWindow.IsOpen = true;

    public void Dispose()
    {
        Svc.Framework.Update -= OnFrameworkUpdate;

        Svc.Commands.RemoveHandler(CommandName);
        Svc.Commands.RemoveHandler(ShortCommandName);

        Svc.PluginInterface.UiBuilder.Draw -= windowSystem.Draw;
        Svc.PluginInterface.UiBuilder.OpenMainUi -= OpenMainUi;
        Svc.PluginInterface.UiBuilder.OpenConfigUi -= OpenMainUi;

        mainWindow.Dispose();
        windowSystem.RemoveAllWindows();
        Universalis.Dispose();

        EzConfig.Save();
        ECommonsMain.Dispose();
        P = null!;
    }
}
