using System;
using System.Collections.Generic;
using System.Linq;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using Lumina.Excel.Sheets;

namespace EvercoldMammet;

/// <summary>
/// Reads what the checklist needs from game memory into a <see cref="Snapshot"/>. Read only: nothing is sent to the
/// server. The saddlebag is only counted once it has been opened this session; the PvP profile once it has loaded.
/// </summary>
public sealed unsafe class GameState
{
    private static readonly InventoryType[] Bags =
        [InventoryType.Inventory1, InventoryType.Inventory2, InventoryType.Inventory3, InventoryType.Inventory4];

    private static readonly InventoryType[] Other =
    [
        InventoryType.EquippedItems, InventoryType.Currency, InventoryType.Crystals,
        InventoryType.ArmoryMainHand, InventoryType.ArmoryOffHand, InventoryType.ArmoryHead, InventoryType.ArmoryBody,
        InventoryType.ArmoryHands, InventoryType.ArmoryLegs, InventoryType.ArmoryFeets, InventoryType.ArmoryEar,
        InventoryType.ArmoryNeck, InventoryType.ArmoryWrist, InventoryType.ArmoryRings,
    ];

    private static readonly InventoryType[] Saddlebag =
        [InventoryType.SaddleBag1, InventoryType.SaddleBag2, InventoryType.PremiumSaddleBag1, InventoryType.PremiumSaddleBag2];

    private readonly PrepData data;
    private readonly uint[] unlockables;

    public bool Valid { get; private set; }
    public Snapshot Snapshot { get; private set; } = new();

    public GameState(PrepData data)
    {
        this.data = data;
        unlockables = data.KeyboundShop.Where(e => e.Unlockable).Select(e => e.ItemId).ToArray();
    }

    /// <summary>Forget the character (logout), so its checklist isn't shown for the next one.</summary>
    public void Clear()
    {
        Valid = false;
        Snapshot = new Snapshot();
    }

    /// <summary>False when there is nothing to read yet: no character, or its bags are still loading after login.</summary>
    public bool Read()
    {
        var ps = PlayerState.Instance();
        var inv = InventoryManager.Instance();
        var qm = QuestManager.Instance();
        if (ps == null || ps->ContentId == 0 || inv == null || qm == null)
        {
            Valid = false;
            return false;
        }

        bool Loaded(InventoryType type)
        {
            var c = inv->GetInventoryContainer(type);
            return c != null && c->IsLoaded;
        }
        // Reading now would call tomestones spent and the bags full. Keep the last good read and try again.
        if (!Bags.All(Loaded) || !Loaded(InventoryType.Currency))
            return false;

        var counts = new Dictionary<uint, int>();
        var free = 0;
        void Count(InventoryType type, bool bag)
        {
            var c = inv->GetInventoryContainer(type);
            if (c == null || !c->IsLoaded)
                return;
            for (var i = 0; i < c->Size; i++)
            {
                var slot = c->GetInventorySlot(i);
                if (slot == null)
                    continue;
                var id = slot->GetBaseItemId();
                if (id == 0)
                {
                    if (bag) free++;
                    continue;
                }
                counts[id] = counts.GetValueOrDefault(id) + (int)slot->GetQuantity();
            }
        }
        foreach (var t in Bags) Count(t, true);
        foreach (var t in Other) Count(t, false);
        var saddlebagRead = false;
        foreach (var t in Saddlebag)
        {
            saddlebagRead |= Loaded(t);
            Count(t, false);
        }

        var done = new HashSet<uint>();
        foreach (var q in data.DawntrailMsq)
            if (QuestManager.IsQuestComplete(q.RowId))
                done.Add(q.RowId);

        var items = Plugin.DataManager.GetExcelSheet<Item>();
        var unlocked = new HashSet<uint>();
        foreach (var id in unlockables)
            if (items.TryGetRow(id, out var row) && Plugin.UnlockState.IsItemUnlocked(row))
                unlocked.Add(id);

        var levels = new Dictionary<int, int>();
        foreach (var j in data.Jobs)
            if (j.ExpArrayIndex >= 0 && j.ExpArrayIndex < ps->ClassJobLevels.Length)
                levels[j.ExpArrayIndex] = ps->ClassJobLevels[j.ExpArrayIndex];

        var gc = (int)ps->GrandCompany;
        var pvp = PvPProfile.Instance();
        var pvpLoaded = pvp != null && pvp->IsLoaded;

        var society = 0;
        foreach (var w in qm->DailyQuests)
            if (w.QuestId != 0 && !w.IsCompleted)
                society++;

        DateTime? expires = null;
        if (ps->HasWeeklyBingoJournal)
            expires = DateTimeOffset.FromUnixTimeSeconds(ps->GetWeeklyBingoExpireUnixTimestamp()).UtcDateTime;

        Snapshot = new Snapshot
        {
            QuestDone = done.Contains,
            ItemCount = id => counts.GetValueOrDefault(id),
            ItemUnlocked = unlocked.Contains,
            Level = i => levels.GetValueOrDefault(i),
            LevelCap = 100,
            GrandCompany = gc,
            CompanySeals = gc == 0 ? 0 : (int)inv->GetCompanySeals((byte)gc),
            CompanySealCap = gc == 0 ? 0 : (int)inv->GetMaxCompanySeals((byte)gc),
            PvpLoaded = pvpLoaded,
            Series = pvpLoaded ? pvp->Series : 0,
            SeriesRank = pvpLoaded ? pvp->SeriesCurrentRank : 0,
            SeriesClaimed = pvpLoaded ? pvp->SeriesClaimedRank : 0,
            PreviousSeriesRank = pvpLoaded ? pvp->PreviousSeriesRank : 0,
            PreviousSeriesClaimed = pvpLoaded ? pvp->PreviousSeriesClaimedRank : 0,
            HasJournal = ps->HasWeeklyBingoJournal,
            Stickers = ps->HasWeeklyBingoJournal ? ps->WeeklyBingoNumPlacedStickers : 0,
            JournalExpiresUtc = expires,
            AcceptedQuests = qm->NumAcceptedQuests,
            AcceptedLeves = qm->NumAcceptedLeveQuests,
            AcceptedSocietyQuests = society,
            FreeBagSlots = free,
            HeldGear = counts.Keys.Where(data.Gear.ContainsKey).ToArray(),
            SaddlebagRead = saddlebagRead,
        };
        Valid = true;
        return true;
    }
}
