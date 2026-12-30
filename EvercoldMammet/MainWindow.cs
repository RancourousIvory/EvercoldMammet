using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using RancourousIvory.Theme;

namespace EvercoldMammet;

/// <summary>The checklist, grouped by section, with a countdown and where each piece of advice comes from.</summary>
public sealed class MainWindow : ThemedWindow
{
    private static readonly Vector4 Green = MammetTheme.Good;
    private static readonly Vector4 Amber = MammetTheme.Warn;
    private static readonly Vector4 Grey = MammetTheme.Muted;
    private static readonly Vector4 Blue = MammetTheme.Info;

    private readonly Plugin plugin;

    public MainWindow(Plugin plugin) : base("Evercold Mammet###EvercoldMammetMain")
    {
        this.plugin = plugin;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(480, 300), MaximumSize = new Vector2(2000, 2000) };
        Size = new Vector2(640, 720);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void Draw()
    {
        var now = DateTime.UtcNow;
        ImGui.TextColored(Blue, $"Early access {Plugin.Countdown(PrepData.EarlyAccessUtc - now)}");
        ImGui.SameLine();
        ImGui.TextColored(Grey, $"({PrepData.EarlyAccessUtc.ToLocalTime():ddd d MMM, HH:mm})   Launch {Plugin.Countdown(PrepData.LaunchUtc - now)} ({PrepData.LaunchDate})");
        Wrapped(Grey, now < PrepData.EarlyAccessUtc
            ? "The servers close for maintenance before early access. No time is announced yet (Dawntrail's took about two days), so don't leave things for the last days."
            : "Early access has started, so the preparation list is over. Hand in what you banked.");

        var c = plugin.Config;
        var changed = ImGui.Checkbox("Hide done", ref c.HideDone);
        ImGui.SameLine();
        changed |= ImGui.Checkbox("Show why", ref c.ShowWhy);
        ImGui.SameLine();
        changed |= ImGui.Checkbox("Countdown in server info bar", ref c.ShowServerInfoBar);
        var export = ImGui.Checkbox("Save my progress to a file", ref c.ExportProgress);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("For a page or script on this PC that follows your progress: finished quests, duties, levels, reputation,\nWondrous Tails, achievements and a few currencies. Written to this plugin's config folder when something changes.\nAchievements update once you open the Achievements window. Nothing is uploaded.");
        if (export)
            plugin.Request();
        if (changed || export)
            c.Save();

        var items = plugin.Items;
        if (!plugin.State.Valid || items.Count == 0)
        {
            ImGui.TextColored(Grey, "Log in to a character to build the checklist.");
            return;
        }
        var todo = items.Count(i => i.Status == Status.Todo);
        var done = items.Count(i => i.Status == Status.Done);
        ImGui.TextUnformatted($"{todo} to do, {done} done, {items.Count - todo - done} notes");
        ImGui.Separator();

        ImGui.BeginChild("list");
        foreach (var group in Checklist.Groups)
        {
            var inGroup = items.Where(i => i.Group == group && !(c.HideDone && i.Status == Status.Done)).ToList();
            if (inGroup.Count == 0)
                continue;
            var open = inGroup.Count(i => i.Status == Status.Todo);
            if (!ImGui.CollapsingHeader($"{group}{(open > 0 ? $"  ({open} to do)" : "")}###{group}", ImGuiTreeNodeFlags.DefaultOpen))
                continue;
            foreach (var item in inGroup)
                DrawItem(item, c.ShowWhy);
        }
        if (plugin.Data.Problems.Count > 0)
        {
            ImGui.Spacing();
            ImGui.TextColored(Amber, "Game data didn't match what this plugin expects (after a patch?):");
            foreach (var p in plugin.Data.Problems)
                Bullet(p);
        }
        ImGui.Spacing();
        Wrapped(Grey, "Official = Square Enix (site, Letter, Fan Festival Q&A). Guide = written guides. Community = videos and players.\n" +
                                "Evercold details not yet announced are marked as guesses in each note. Nothing here is sent to the server.");
        ImGui.EndChild();
    }

    private static void DrawItem(PrepItem item, bool showWhy)
    {
        var (mark, colour) = item.Status switch
        {
            Status.Done => ("[done]", Green),
            Status.Todo => ("[to do]", Amber),
            _ => ("[note]", Grey),
        };
        ImGui.TextColored(colour, mark);
        ImGui.SameLine();
        ImGui.TextWrapped(item.Title);
        ImGui.Indent();
        foreach (var line in item.Lines.Where(l => l.Length > 0))
            Bullet(line);
        if (showWhy)
        {
            Wrapped(Grey, $"{item.Why} [{item.Source}]");
        }
        ImGui.Unindent();
        ImGui.Spacing();
    }

    private static void Wrapped(Vector4 colour, string text)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, colour);
        ImGui.TextWrapped(text);
        ImGui.PopStyleColor();
    }

    /// <summary>A bullet whose text wraps; ImGui's own BulletText runs off the edge of a narrow window.</summary>
    private static void Bullet(string text)
    {
        ImGui.Bullet();
        ImGui.TextWrapped(text);
    }
}
