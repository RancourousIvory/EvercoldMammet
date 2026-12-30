using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using Lumina.Excel.Sheets;
using Achievement = Lumina.Excel.Sheets.Achievement;
using InstanceContent = Lumina.Excel.Sheets.InstanceContent;

namespace EvercoldMammet;

/// <summary>
/// Writes progress-&lt;character id&gt;.json to the plugin's config folder, for a local page or script that wants to follow
/// along. Off unless the player turns it on. Only ids and numbers, only on this PC, and only when something changed.
/// Runs on the framework thread; the file is about 60 KB.
/// </summary>
public sealed class ProgressExport(PrepData data)
{
    private static readonly byte[] Societies = [18, 19, 20]; // Pelupelu, Mamool Ja, Yok Huy

    private readonly uint[] quests = Plugin.DataManager.GetExcelSheet<Quest>()
        .Where(q => q.RowId > 65536 && !q.IsRepeatable && q.Name.ByteLength > 0).Select(q => q.RowId).ToArray();

    // Instanced duties in Dawntrail areas (instance content only; field operations and quest battles are followed by quest).
    private readonly uint[] duties = Plugin.DataManager.GetExcelSheet<ContentFinderCondition>()
        .Where(c => c.ContentLinkType == 1 && c.TerritoryType.ValueNullable?.ExVersion.RowId == PrepData.DawntrailExpansion)
        .Select(c => c.Content.RowId).Distinct().ToArray();

    private readonly Achievement[] achievements = Plugin.DataManager.GetExcelSheet<Achievement>()
        .Where(a => a.RowId > 0 && a.Name.ByteLength > 0).ToArray();

    private readonly SavedAchievements savedAchievements = new();
    private string last = "";

    public unsafe void Write(Snapshot s)
    {
        var ps = PlayerState.Instance();
        var qm = QuestManager.Instance();
        if (ps == null || qm == null || ps->ContentId == 0)
            return;
        var dir = Plugin.PluginInterface.ConfigDirectory.FullName;
        var path = Path.Combine(dir, $"progress-{ps->ContentId}.json");
        // Never asks the server for the list; it is there once the player has opened the Achievements window.
        var finished = savedAchievements.Update(ps->ContentId, path, Plugin.UnlockState.IsAchievementListLoaded
            ? achievements.Where(a => Plugin.UnlockState.IsAchievementComplete(a)).Select(a => a.RowId).ToArray() : null, DateTime.UtcNow);
        var instances = Plugin.DataManager.GetExcelSheet<InstanceContent>();
        var societies = new Dictionary<string, object>();
        foreach (var id in Societies)
            societies[id.ToString()] = new { rank = (int)ps->GetBeastTribeRank(id), rep = (int)ps->GetBeastTribeCurrentReputation(id), need = (int)ps->GetBeastTribeNeededReputation(id) };
        var body = new
        {
            done = quests.Where(q => QuestManager.IsQuestComplete(q)).ToArray(),
            accepted = quests.Where(q => qm->IsQuestAccepted(q)).ToArray(),
            open = duties.Where(d => instances.TryGetRow(d, out var row) && Plugin.UnlockState.IsInstanceContentUnlocked(row)).ToArray(),
            cleared = duties.Where(d => UIState.IsInstanceContentCompleted(d)).ToArray(),
            fly = Plugin.DataManager.GetExcelSheet<AetherCurrentCompFlgSet>()
                .Where(a => a.Territory.ValueNullable?.ExVersion.RowId == PrepData.DawntrailExpansion && Plugin.UnlockState.IsAetherCurrentCompFlgSetUnlocked(a))
                .Select(a => a.RowId).ToArray(),
            levels = data.Jobs.ToDictionary(j => j.Abbreviation, j => s.Level(j.ExpArrayIndex)),
            societies,
            allowances = (int)qm->GetBeastTribeAllowance(),
            tomes = data.Tomestones.ToDictionary(t => t.Name.Replace("Allagan Tomestone of ", ""), t => s.ItemCount(t.ItemId)),
            pvp = s.PvpLoaded ? new { series = s.Series, rank = s.SeriesRank, claimed = s.SeriesClaimed, previousLeft = Math.Max(0, s.PreviousSeriesRank - s.PreviousSeriesClaimed) } : null,
            brawler = new
            {
                have = s.ItemCount(PrepData.Mgc),
                left = data.KeyboundShop.Where(e => e.Unlockable && !s.ItemUnlocked(e.ItemId)).Select(e => new { name = e.Name, cost = e.Cost }).ToArray(),
            },
            journal = s.HasJournal ? new { stickers = s.Stickers, expires = s.JournalExpiresUtc, duties = JournalDuties(ps) } : null,
            achievements = finished == null ? null : new { done = finished.Done, read = finished.Read },
        };
        var json = JsonSerializer.Serialize(body);
        if (json == last)
            return;
        Directory.CreateDirectory(dir);
        File.WriteAllText(path + ".tmp", json);
        File.Move(path + ".tmp", path, true);
        last = json;
    }

    /// <summary>
    /// The journal's 16 duties in its own order. "duty" is the instance content id when the entry is one duty, and null
    /// for a group such as "Dungeons (Lv. 100)". A claimable duty is done but its sticker hasn't been taken.
    /// </summary>
    private static unsafe object[] JournalDuties(PlayerState* ps)
    {
        var sheet = Plugin.DataManager.GetExcelSheet<WeeklyBingoOrderData>();
        var instances = Plugin.DataManager.GetExcelSheet<InstanceContent>();
        var list = new List<object>();
        for (var i = 0; i < ps->WeeklyBingoOrderData.Length; i++)
        {
            uint id = ps->WeeklyBingoOrderData[i];
            var name = "";
            uint? duty = null;
            if (sheet.TryGetRow(id, out var row))
            {
                if (row.Type == 0 && instances.TryGetRow(row.Data.RowId, out var instance))
                {
                    duty = row.Data.RowId;
                    name = instance.ContentFinderCondition.ValueNullable?.Name.ExtractText() ?? "";
                }
                else
                    name = row.Text.ValueNullable?.Description.ExtractText() ?? "";
            }
            var state = ps->GetWeeklyBingoTaskStatus(i) switch
            {
                PlayerState.WeeklyBingoTaskStatus.Claimable => "claimable",
                PlayerState.WeeklyBingoTaskStatus.Claimed => "claimed",
                _ => "open",
            };
            list.Add(new { id, name, duty, state });
        }
        return list.ToArray();
    }
}
