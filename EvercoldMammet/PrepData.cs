using System;
using System.Collections.Generic;
using System.Linq;
using Lumina.Excel;
using Lumina.Excel.Sheets;

namespace EvercoldMammet;

public interface ISheets
{
    ExcelSheet<T> Sheet<T>() where T : struct, IExcelRow<T>;

    /// <summary>A sheet by name, untyped: for columns Lumina's generated structs may not name yet (a new job).</summary>
    ExcelSheet<RawRow> Raw(string name);
}

#if !EVERCOLD_HARNESS
public sealed class DalamudSheets(Dalamud.Plugin.Services.IDataManager data) : ISheets
{
    public ExcelSheet<T> Sheet<T>() where T : struct, IExcelRow<T> => data.GetExcelSheet<T>();
    public ExcelSheet<RawRow> Raw(string name) => data.Excel.GetSheet<RawRow>(name: name);
}
#endif

/// <summary>A class or job with its own level.</summary>
public sealed record JobInfo(uint ClassJobId, int ExpArrayIndex, string Abbreviation, JobKind Kind, int Role);

public enum JobKind { Combat, Crafter, Gatherer }

/// <summary>Gear a new job could start in: the tank (Fending) and physical ranged (Aiming) sets.</summary>
public enum GearSet { Fending, Aiming }

/// <summary>The ten armour slots a leveling set fills (rings twice).</summary>
public enum Slot { Head, Body, Hands, Legs, Feet, Ears, Neck, Wrists, Ring }

public sealed record GearItem(uint ItemId, string Name, GearSet Set, Slot Slot, int LevelEquip, int ItemLevel);

public sealed record Tomestone(uint ItemId, string Name, int WeeklyCap);

public sealed record ShopEntry(uint ItemId, string Name, string Category, int Cost, bool Unlockable);

public sealed record MsqQuest(uint RowId, string Name);

public sealed record CurrencyInfo(uint ItemId, string Name, int Cap);

/// <summary>
/// Everything Evercold Mammet needs from the game data, read once. Nothing here is a hand-typed list of item names:
/// rows are found by their properties (tomestone sheet, the Keybound shop's currency, job categories), and the few
/// fixed ids below are checked by the harness against the names they should have.
/// </summary>
public sealed class PrepData
{
    /// <summary>Early access: Friday 19 February 2027, about 1:00 a.m. PST (official product page).</summary>
    public static readonly DateTime EarlyAccessUtc = new(2027, 2, 19, 9, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// Release: Tuesday 23 February 2027 (official). No hour was announced, so this assumes the early access hour.
    /// Show it with <see cref="LaunchDate"/>, which never shifts the day to the player's time zone.
    /// </summary>
    public static readonly DateTime LaunchUtc = new(2027, 2, 23, 9, 0, 0, DateTimeKind.Utc);

    public static string LaunchDate => LaunchUtc.ToString("ddd d MMM");

    /// <summary>ItemAction type of coffers and other containers: used from the bags, but nothing you learn.</summary>
    private const uint ContainerAction = 4647;

    /// <summary>"Windborne" (Patch 7.56): the last Dawntrail main scenario quest as of 7.58.</summary>
    public const uint FinalDawntrailMsq = 71014;

    /// <summary>MGC: the Keybound Brawler currency (Manderville Gold Saucer Credits).</summary>
    public const uint Mgc = 52322;

    /// <summary>Halone's Earring: the Evercold pre-order bonus (+30% EXP, levels 1-100, Disciples of War or Magic).</summary>
    public const uint HalonesEarring = 52439;

    /// <summary>Item level of Augmented Credendum, the best level 90 gear (Poetics, from Cihanti in Radz-at-Han).</summary>
    public const int Level90Target = 660;

    /// <summary>Fishing tackle (ItemUICategory 33): bait. In 8.0 bait stops being an item.</summary>
    public const uint FishingTackleCategory = 33;

    /// <summary>Wrapped Gift and Gold Chocobo Feather: the Road to Evercold login gift (10 and 5 per character).</summary>
    public const uint WrappedGift = 51268;
    public const uint GoldChocoboFeather = 12994;

    /// <summary>The Poetics row of the Tomestones sheet: what a tomestone shop's cost column holds in place of an item id.</summary>
    private const uint PoeticsTomestone = 1;

    /// <summary>
    /// Moogle Treasure Trove, the Second Hunt for Astronomy: ends Monday 11 January 2027, 11:59 p.m. PST (guides,
    /// citing the event notice).
    /// </summary>
    public static readonly DateTime MoogleTroveEndUtc = new(2027, 1, 12, 7, 59, 0, DateTimeKind.Utc);

    /// <summary>Dawntrail.</summary>
    public const uint DawntrailExpansion = 5;

    public List<MsqQuest> DawntrailMsq { get; } = new();
    public List<Tomestone> Tomestones { get; } = new();
    public List<ShopEntry> KeyboundShop { get; } = new();
    public Dictionary<uint, GearItem> Gear { get; } = new();
    public List<JobInfo> Jobs { get; } = new();
    public HashSet<uint> Bait { get; } = new();
    public List<CurrencyInfo> Currencies { get; } = new();
    public Dictionary<uint, string> ItemNames { get; } = new();
    public List<string> Problems { get; } = new();

    /// <summary>Allagan Tomestone of Poetics, and how many the wallet holds.</summary>
    public uint PoeticsItem { get; private set; }
    public int PoeticsCap { get; private set; }

    /// <summary>Price in Poetics of the leveling gear a Poetics shop sells, by item id.</summary>
    public Dictionary<uint, int> PoeticsCost { get; } = new();

    /// <summary>The current Moogle Treasure Trove's irregular tomestones (the newest kind, in each of its parts).</summary>
    public List<uint> IrregularTomestones { get; } = new();

    /// <summary>Grand Company seals by Grand Company (1 Maelstrom, 2 Twin Adder, 3 Immortal Flames).</summary>
    public static readonly Dictionary<int, uint> SealItem = new() { [1] = 20, [2] = 21, [3] = 22 };

    /// <summary>Currencies the community suggests capping before an expansion (not official advice).</summary>
    private static readonly uint[] TipCurrencies = [27, 10307, 26533, 26807, 25, 36656];

    public PrepData(ISheets sheets)
    {
        var items = sheets.Sheet<Item>();
        string Name(uint id) => items.TryGetRow(id, out var r) ? r.Name.ExtractText() : $"item {id}";

        LoadMsq(sheets);
        LoadJobs(sheets);

        foreach (var t in sheets.Sheet<TomestonesItem>())
            if (t.Tomestones.RowId != 0 && t.Item.RowId != 0)
                Tomestones.Add(new Tomestone(t.Item.RowId, Name(t.Item.RowId), t.Tomestones.ValueNullable?.WeeklyLimit ?? 0));
        if (Tomestones.Count == 0)
            Problems.Add("No current tomestones found in TomestonesItem");
        foreach (var t in sheets.Sheet<TomestonesItem>())
            if (t.Tomestones.RowId == PoeticsTomestone && items.TryGetRow(t.Item.RowId, out var poetics))
            {
                PoeticsItem = poetics.RowId;
                PoeticsCap = (int)poetics.StackSize;
            }
        if (PoeticsItem == 0)
            Problems.Add("Allagan Tomestone of Poetics not found in TomestonesItem");

        // The Keybound Brawler shop: the special shop whose prices are in MGC.
        foreach (var s in sheets.Sheet<SpecialShop>())
        {
            var entries = s.Item.Where(e => e.ItemCosts.Any(c => c.ItemCost.RowId == Mgc)).ToList();
            if (entries.Count == 0)
                continue;
            foreach (var e in entries)
            {
                var cost = (int)e.ItemCosts.First(c => c.ItemCost.RowId == Mgc).CurrencyCost;
                foreach (var r in e.ReceiveItems.Where(r => r.Item.RowId != 0))
                    if (items.TryGetRow(r.Item.RowId, out var it))
                        KeyboundShop.Add(new ShopEntry(it.RowId, it.Name.ExtractText(), it.ItemUICategory.ValueNullable?.Name.ExtractText() ?? "",
                            cost, it.ItemAction.RowId != 0 && it.ItemAction.ValueNullable?.Action.RowId != ContainerAction));
            }
        }
        if (KeyboundShop.Count == 0)
            Problems.Add("Keybound Brawler shop (prices in MGC) not found");

        LoadGear(sheets, items);

        // Poetics prices of that gear: tomestone shops (currency type 4) name the tomestone by its Tomestones row.
        foreach (var s in sheets.Sheet<SpecialShop>())
        {
            if (s.UseCurrencyType != 4)
                continue;
            foreach (var e in s.Item)
            {
                var costs = e.ItemCosts.Where(c => c.CurrencyCost != 0).ToList();
                if (costs.Count != 1 || costs[0].ItemCost.RowId != PoeticsTomestone)
                    continue;
                foreach (var r in e.ReceiveItems.Where(r => Gear.ContainsKey(r.Item.RowId)))
                    PoeticsCost[r.Item.RowId] = (int)costs[0].CurrencyCost;
            }
        }
        if (!Gear.Values.Any(g => g.ItemLevel == Level90Target && g.LevelEquip == 90 && PoeticsCost.ContainsKey(g.ItemId)))
            Problems.Add("No Poetics price found for the level 90 leveling gear");

        // The newest irregular tomestone and its other parts ("... of Astronomy I", "... II").
        var irregular = items.Where(i => i.Name.ExtractText().StartsWith("Irregular Tomestone", StringComparison.Ordinal)).ToList();
        if (irregular.Count == 0)
            Problems.Add("No irregular tomestones found");
        else
        {
            var stem = irregular.MaxBy(i => i.RowId).Name.ExtractText().TrimEnd('I', 'V', 'X').TrimEnd();
            foreach (var i in irregular.Where(i => i.Name.ExtractText().StartsWith(stem, StringComparison.Ordinal)))
                IrregularTomestones.Add(i.RowId);
        }

        foreach (var it in items)
            if (it.ItemUICategory.RowId == FishingTackleCategory && it.Name.ExtractText().Length > 0)
                Bait.Add(it.RowId);

        foreach (var id in TipCurrencies.Concat(SealItem.Values))
            if (items.TryGetRow(id, out var it))
                Currencies.Add(new CurrencyInfo(id, it.Name.ExtractText(), (int)it.StackSize));

        foreach (var id in new[] { Mgc, HalonesEarring, WrappedGift, GoldChocoboFeather }.Concat(IrregularTomestones))
            ItemNames[id] = Name(id);
        foreach (var e in KeyboundShop)
            ItemNames[e.ItemId] = e.Name;
    }

    private void LoadMsq(ISheets sheets)
    {
        foreach (var q in sheets.Sheet<Quest>())
        {
            if (q.Expansion.RowId != DawntrailExpansion || q.Name.ExtractText().Length == 0)
                continue;
            var section = q.JournalGenre.ValueNullable?.JournalCategory.ValueNullable?.JournalSection.ValueNullable?.Name.ExtractText() ?? "";
            if (section.StartsWith("Main Scenario", StringComparison.Ordinal))
                DawntrailMsq.Add(new MsqQuest(q.RowId, q.Name.ExtractText()));
        }
        DawntrailMsq.Sort((a, b) => a.RowId.CompareTo(b.RowId));
        if (!DawntrailMsq.Any(q => q.RowId == FinalDawntrailMsq))
            Problems.Add($"Quest {FinalDawntrailMsq} (Windborne) is not a Dawntrail main scenario quest any more");
    }

    private void LoadJobs(ISheets sheets)
    {
        foreach (var c in sheets.Sheet<ClassJob>())
        {
            if (c.RowId == 0 || c.ExpArrayIndex < 0 || c.Abbreviation.ExtractText().Length == 0)
                continue;
            var kind = c.ClassJobCategory.RowId switch
            {
                30 or 31 => JobKind.Combat,
                33 => JobKind.Crafter,
                32 => JobKind.Gatherer,
                _ => (JobKind?)null,
            };
            // Limited jobs (Blue Mage, Beastmaster) have their own caps and don't count toward "every combat job".
            if (kind == null || c.IsLimitedJob)
                continue;
            // A class is listed as its job (ARC and BRD share a level; list BRD). SMN and SCH share one too, but are both jobs.
            if (kind == JobKind.Combat && c.JobIndex == 0 && sheets.Sheet<ClassJob>().Any(j => j.RowId != c.RowId && j.ExpArrayIndex == c.ExpArrayIndex && j.JobIndex > 0))
                continue;
            Jobs.Add(new JobInfo(c.RowId, c.ExpArrayIndex, c.Abbreviation.ExtractText(), kind.Value, c.Role));
        }
    }

    /// <summary>
    /// Tank (Fending) and physical ranged (Aiming) armour. A category counts when every job it allows is in that role
    /// and it allows every job of that role, read by column from ClassJobCategory (column = ClassJob row + 1), so a job
    /// added later is still counted. Bastion is a tank and Zephyr physical ranged (official); that they will wear these
    /// categories is the usual pattern for a new job, not something announced. Accessories are wider: Aiming earrings,
    /// necklaces, bracelets and rings are shared with the Dexterity melee jobs (Ninja, Viper), so for those slots a
    /// category counts when it allows every physical ranged job and only jobs with the same main stat.
    /// </summary>
    private void LoadGear(ISheets sheets, ExcelSheet<Item> items)
    {
        var jobs = sheets.Sheet<ClassJob>().Where(c => c.RowId != 0).ToList();
        var raw = sheets.Raw("ClassJobCategory");
        var cols = raw.Columns.Count;
        bool Physical(ClassJob c) => c.ClassJobCategory.RowId == 30;
        var tanks = jobs.Where(c => c.Role == 1 && Physical(c)).Select(c => c.RowId).ToHashSet();
        var ranged = jobs.Where(c => c.Role == 3 && Physical(c)).Select(c => c.RowId).ToHashSet();
        var jobsOnly = jobs.Where(c => c.JobIndex > 0).Select(c => c.RowId).ToHashSet();
        var rangedStat = jobs.Where(c => ranged.Contains(c.RowId)).Select(c => c.PrimaryStat).Distinct().ToList();
        var sameStat = rangedStat.Count == 1
            ? jobs.Where(c => c.PrimaryStat == rangedStat[0] && Physical(c)).Select(c => c.RowId).ToHashSet()
            : ranged;
        var cache = new Dictionary<(uint, bool), GearSet?>();
        GearSet? SetOf(uint category, bool accessory)
        {
            if (cache.TryGetValue((category, accessory), out var s))
                return s;
            HashSet<uint> allowed = new();
            if (raw.TryGetRow(category, out var row))
                foreach (var c in jobs.Where(c => c.RowId + 1 < cols))
                    if (row.ReadBoolColumn((int)c.RowId + 1))
                        allowed.Add(c.RowId);
            s = allowed.Count == 0 ? null
                : allowed.IsSubsetOf(tanks) && tanks.Where(jobsOnly.Contains).All(allowed.Contains) ? GearSet.Fending
                : allowed.IsSubsetOf(accessory ? sameStat : ranged) && ranged.Where(jobsOnly.Contains).All(allowed.Contains) ? GearSet.Aiming
                : null;
            return cache[(category, accessory)] = s;
        }

        foreach (var it in items)
        {
            if (it.LevelEquip < 1 || it.LevelEquip > 100 || it.EquipSlotCategory.ValueNullable is not { } slot)
                continue;
            Slot? which = slot.Head > 0 ? Slot.Head : slot.Body > 0 ? Slot.Body : slot.Gloves > 0 ? Slot.Hands
                : slot.Legs > 0 ? Slot.Legs : slot.Feet > 0 ? Slot.Feet : slot.Ears > 0 ? Slot.Ears
                : slot.Neck > 0 ? Slot.Neck : slot.Wrists > 0 ? Slot.Wrists : slot.FingerL > 0 || slot.FingerR > 0 ? Slot.Ring
                : null;
            if (which == null || SetOf(it.ClassJobCategory.RowId, which >= Slot.Ears) is not { } set)
                continue;
            Gear[it.RowId] = new GearItem(it.RowId, it.Name.ExtractText(), set, which.Value, it.LevelEquip, (int)it.LevelItem.RowId);
        }
        if (!Gear.Values.Any(g => g.Set == GearSet.Fending) || !Gear.Values.Any(g => g.Set == GearSet.Aiming))
            Problems.Add("No Fending or Aiming gear found: the job categories changed");
    }
}
