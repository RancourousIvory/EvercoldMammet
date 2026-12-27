using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Command;
using Dalamud.Game.Gui.Dtr;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace EvercoldMammet;

public sealed class Plugin : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static ICondition Condition { get; private set; } = null!;
    [PluginService] internal static IDtrBar DtrBar { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;
    [PluginService] internal static IUnlockState UnlockState { get; private set; } = null!;
    [PluginService] internal static IGameInventory GameInventory { get; private set; } = null!;

    private const string Command = "/evercold";

    /// <summary>Catches what no event reported (PvP profile loading, a journal sticker, the saddlebag opening).</summary>
    private static readonly TimeSpan FallbackInterval = TimeSpan.FromSeconds(30);

    /// <summary>Inventory events come in bursts; wait this long after the first before reading.</summary>
    private static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(500);

    public Configuration Config { get; }
    public PrepData Data { get; }
    public GameState State { get; }
    public List<PrepItem> Items { get; private set; } = new();

    private readonly WindowSystem windows = new("EvercoldMammet");
    private readonly MainWindow mainWindow;
    private readonly IDtrBarEntry dtrEntry;
    private DateTime? pendingSince = DateTime.MinValue;
    private DateTime lastRead = DateTime.MinValue;
    private bool readFailed;
    private readonly ProgressExport export;
    private bool exportFailed;
    private long dtrMinute;
    private List<PrepItem>? dtrItems;

    public Plugin()
    {
        Config = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        Data = new PrepData(new DalamudSheets(DataManager));
        State = new GameState(Data);
        export = new ProgressExport(Data);
        foreach (var p in Data.Problems)
            Log.Warning($"Evercold Mammet: {p}");
        Log.Information($"Evercold Mammet: {Data.DawntrailMsq.Count} Dawntrail MSQ quests, {Data.Gear.Count} leveling pieces, {Data.KeyboundShop.Count} Keybound items");

        mainWindow = new MainWindow(this);
        windows.AddWindow(mainWindow);
        CommandManager.AddHandler(Command, new CommandInfo(OnCommand) { HelpMessage = "Open Evercold Mammet, the checklist for getting ready for Evercold (8.0)." });

        dtrEntry = DtrBar.Get("Evercold Mammet");
        dtrEntry.OnClick = _ => mainWindow.Toggle();

        PluginInterface.UiBuilder.Draw += windows.Draw;
        PluginInterface.UiBuilder.OpenMainUi += OpenWindow;
        PluginInterface.UiBuilder.OpenConfigUi += OpenWindow;
        Framework.Update += OnUpdate;
        ClientState.Login += Request;
        ClientState.Logout += OnLogout;
        ClientState.LevelChanged += OnLevelChanged;
        UnlockState.Unlock += OnUnlock;
        GameInventory.InventoryChanged += OnInventoryChanged;
        Condition.ConditionChange += OnConditionChange;
    }

    public void Dispose()
    {
        Condition.ConditionChange -= OnConditionChange;
        GameInventory.InventoryChanged -= OnInventoryChanged;
        UnlockState.Unlock -= OnUnlock;
        ClientState.LevelChanged -= OnLevelChanged;
        ClientState.Logout -= OnLogout;
        ClientState.Login -= Request;
        Framework.Update -= OnUpdate;
        PluginInterface.UiBuilder.Draw -= windows.Draw;
        PluginInterface.UiBuilder.OpenMainUi -= OpenWindow;
        PluginInterface.UiBuilder.OpenConfigUi -= OpenWindow;
        CommandManager.RemoveHandler(Command);
        dtrEntry.Remove();
        windows.RemoveAllWindows();
        Config.Save();
    }

    public void Request() => pendingSince ??= DateTime.UtcNow;
    private void OpenWindow() => mainWindow.IsOpen = true;

    private void OnLogout(int type, int code)
    {
        State.Clear();
        Items = new();
    }

    private void OnLevelChanged(uint classJobId, uint level) => Request();
    private void OnUnlock(Lumina.Excel.RowRef rowRef) => Request();
    private void OnInventoryChanged(IReadOnlyCollection<Dalamud.Game.Inventory.InventoryEventArgTypes.InventoryEventArgs> events) => Request();

    /// <summary>Quests complete at the end of a quest event or cutscene; Dalamud has no quest-complete event.</summary>
    private void OnConditionChange(ConditionFlag flag, bool value)
    {
        if (!value && flag is ConditionFlag.OccupiedInQuestEvent or ConditionFlag.OccupiedInCutSceneEvent
                or ConditionFlag.WatchingCutscene or ConditionFlag.OccupiedInEvent or ConditionFlag.BoundByDuty)
            Request();
    }

    private void OnUpdate(IFramework framework)
    {
        if (!ClientState.IsLoggedIn)
        {
            dtrEntry.Shown = false;
            return;
        }
        var now = DateTime.UtcNow;
        var due = pendingSince is { } since && now - since >= Debounce
                  || now - lastRead >= FallbackInterval
                  || mainWindow.IsOpen && now - lastRead >= TimeSpan.FromSeconds(5);
        if (due)
        {
            lastRead = now;
            pendingSince = null;
            try
            {
                if (State.Read())
                {
                    Items = Checklist.Build(Data, State.Snapshot, now);
                    Export();
                }
                else
                    Request(); // bags still loading: try again shortly instead of at the next fallback
                readFailed = false;
            }
            catch (Exception e)
            {
                if (!readFailed)
                    Log.Error(e, "Failed to read character state");
                readFailed = true;
            }
        }

        UpdateServerInfoBar(now);
    }

    /// <summary>A failure here must not stop the checklist.</summary>
    private void Export()
    {
        if (!Config.ExportProgress)
            return;
        try
        {
            export.Write(State.Snapshot);
            exportFailed = false;
        }
        catch (Exception e)
        {
            if (!exportFailed)
                Log.Error(e, "Failed to write the progress file");
            exportFailed = true;
        }
    }

    /// <summary>Rebuilds the entry's text only after a read or when the minute changes, not every frame.</summary>
    private void UpdateServerInfoBar(DateTime now)
    {
        var shown = Config.ShowServerInfoBar && now < PrepData.LaunchUtc;
        if (dtrEntry.Shown != shown)
            dtrEntry.Shown = shown;
        var minute = now.Ticks / TimeSpan.TicksPerMinute;
        if (!shown || minute == dtrMinute && ReferenceEquals(dtrItems, Items))
            return;
        dtrMinute = minute;
        dtrItems = Items;
        var todo = Items.Where(i => i.Status == Status.Todo).ToList();
        dtrEntry.Text = $"Evercold {Countdown(PrepData.EarlyAccessUtc - now)}" + (todo.Count > 0 ? $" · {todo.Count} to do" : "");
        dtrEntry.Tooltip = $"Early access {PrepData.EarlyAccessUtc.ToLocalTime():ddd d MMM, HH:mm}\nLaunch {PrepData.LaunchDate}"
                           + (now < PrepData.EarlyAccessUtc ? "\nServers close for maintenance before early access" : "")
                           + (todo.Count > 0 ? "\n" + string.Join("\n", todo.Take(5).Select(i => "• " + i.Title)) : "")
                           + "\nClick: open Evercold Mammet";
    }

    public static string Countdown(TimeSpan left) =>
        left <= TimeSpan.Zero ? "is here" : left.TotalDays >= 2 ? $"in {(int)left.TotalDays}d" : left.TotalHours >= 1 ? $"in {(int)left.TotalHours}h" : $"in {Math.Max(1, (int)left.TotalMinutes)}m";

    private void OnCommand(string command, string args) => mainWindow.Toggle();
}
