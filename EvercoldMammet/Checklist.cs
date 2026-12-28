using System;
using System.Collections.Generic;
using System.Linq;

namespace EvercoldMammet;

public enum Status { Todo, Done, Info }

/// <summary>How much to trust a line: Square Enix said it, a guide site said it, or it's a community tip.</summary>
public enum Source { Official, Guide, Community }

public sealed record PrepItem(string Group, string Title, Status Status, Source Source, string Why, IReadOnlyList<string> Lines)
{
    public static PrepItem Of(string group, string title, Status status, Source source, string why, params string[] lines) =>
        new(group, title, status, source, why, lines);
}

/// <summary>
/// One slot of a leveling set: the best piece you hold for it (null when none). ExpEarring marks the ear slot when
/// you hold Halone's Earring, which you'd wear there while leveling whatever else you own.
/// </summary>
public sealed record SlotPick(Slot Slot, GearItem? Item, bool ExpEarring = false)
{
    /// <summary>Nothing to buy for this slot: the EXP earring, or a piece at the level 90 target.</summary>
    public bool Ready => ExpEarring || Item?.ItemLevel >= PrepData.Level90Target;
}

/// <summary>
/// The Evercold preparation checklist, worked out from game data and a snapshot of the character. Pure, so the
/// harness runs it on made-up characters. Each item names its source; see SOURCES.md for the links.
/// </summary>
public static class Checklist
{
    public const string Story = "Story";
    public const string Ending = "Ends at 8.0";
    public const string Spend = "Spend before 8.0";
    public const string NewJobs = "New jobs (Bastion, Zephyr)";
    public const string Levels = "Levels";
    public const string Bank = "Bank launch-day EXP";
    public const string Bags = "Inventory";
    public const string Money = "Currencies";

    public static readonly string[] Groups = [Story, Ending, Spend, NewJobs, Levels, Bank, Bags, Money];

    public static List<PrepItem> Build(PrepData d, Snapshot s, DateTime nowUtc)
    {
        // Once early access opens the deadlines have passed; what's left is the story gate and handing in what was banked.
        if (nowUtc >= PrepData.EarlyAccessUtc)
            return [Msq(d, s), WondrousTails(s, nowUtc), Banked(s)];

        var list = new List<PrepItem>();
        list.Add(Msq(d, s));
        list.Add(LoginGift(s));
        list.AddRange(Pvp(s));
        list.Add(CrystallineConflict());
        list.Add(Crucible());
        if (MoogleTrove(d, s, nowUtc) is { } trove)
            list.Add(trove);
        list.Add(Keybound(d, s));
        list.Add(Tomestones(d, s));
        list.Add(Bait(d, s));
        list.Add(LevelingSet(d, s, GearSet.Fending, "Bastion (tank)"));
        list.Add(LevelingSet(d, s, GearSet.Aiming, "Zephyr (physical ranged)"));
        list.Add(Unlock(d, s));
        list.Add(Earring(d, s));
        list.AddRange(JobLevels(d, s));
        list.Add(WondrousTails(s, nowUtc));
        list.Add(Banked(s));
        list.Add(FreeSlots(s));
        list.Add(Currencies(d, s));
        return list;
    }

    private static PrepItem Msq(PrepData d, Snapshot s)
    {
        if (s.QuestDone(PrepData.FinalDawntrailMsq))
            return PrepItem.Of(Story, "Dawntrail story finished (Windborne)", Status.Done, Source.Guide,
                "Early access needs Dawntrail registered and \"certain quests\" completed (official product page). Windborne (7.56) is the last Dawntrail main scenario quest (guide).");
        var left = d.DawntrailMsq.Where(q => !s.QuestDone(q.RowId)).ToList();
        var next = left.FirstOrDefault();
        var lines = new List<string>();
        if (next != null)
        {
            lines.Add($"Next: {next.Name}");
            lines.Add($"Last: {d.DawntrailMsq[^1].Name}");
        }
        var best = BestCombatLevel(d, s);
        if (best < 100)
            lines.Add($"The 7.5 story (In Fate's Footsteps) needs a combat job at level 100: your highest is {best}.");
        return PrepItem.Of(Story, $"Finish the Dawntrail story: {left.Count} of {d.DawntrailMsq.Count} quests left", Status.Todo, Source.Guide,
            "Early access needs \"certain quests\" completed (official, not named). Evercold continues from Windborne, the last 7.56 quest (guide). " +
            "The first 7.5 quest, In Fate's Footsteps, needs a Disciple of War or Magic at level 100, limited jobs aside, and Dawntrail registered (official campaign page). " +
            "Tales of Adventure: Winter's Prelude, sold until 8.0, skips 6.1 through 7.4 but not 7.5 or 7.56. It needs Endwalker done and a combat job at level 90, " +
            "and can't be used once Into the Mist (7.4) is complete (official).",
            lines.ToArray());
    }

    private static int BestCombatLevel(PrepData d, Snapshot s) =>
        d.Jobs.Where(j => j.Kind == JobKind.Combat).Select(j => s.Level(j.ExpArrayIndex)).DefaultIfEmpty(0).Max();

    private static PrepItem LoginGift(Snapshot s) =>
        PrepItem.Of(Ending, "Login gift: 10 Wrapped Gifts and 5 Gold Chocobo Feathers on every character", Status.Info, Source.Official,
            "Sent by moogle delivery to every character on an account that had game time on or after 17 Aug 2026 and didn't qualify for the free login campaign. " +
            "Each character has to log in before the 8.0 maintenance begins (official campaign page). Wrapped Gifts open into a random item; " +
            "feathers are traded to a Calamity Salvager.",
            $"This character holds {s.ItemCount(PrepData.WrappedGift):N0} Wrapped Gifts and {s.ItemCount(PrepData.GoldChocoboFeather):N0} Gold Chocobo Feathers. Check the moogle delivery if you expected more.",
            "Log in on your other characters too.");

    private static PrepItem CrystallineConflict() =>
        PrepItem.Of(Ending, "Crystalline Conflict: claim last season's tier rewards", Status.Info, Source.Official,
            "\"Tier rewards for Season Twenty-one must be claimed before the end of Season Twenty-two\" (7.58 patch notes). Bronze tier or higher: " +
            "Seasonal Quartermaster, Wolves' Den Pier (X:4.9 Y:5.7). No end date for Season Twenty-two has been given. The plugin can't see whether you've claimed them.");

    private static PrepItem Crucible() =>
        PrepItem.Of(Ending, "Crucible Rankings: Season Two ends at the 8.0 maintenance", Status.Info, Source.Guide,
            "The top 300 on each physical data center are rewarded by moogle delivery; one guide names the Tourmaline Golem mount. You need the Third Degree, " +
            "\"Participate in rankings\" ticked, and attempts made on your Home World. Check your score with Lauda, Central Shroud (X:21.9 Y:22.8) (guides). The plugin can't read your rank.");

    /// <summary>The Moogle Treasure Trove: null once it has ended and nothing is left to exchange.</summary>
    private static PrepItem? MoogleTrove(PrepData d, Snapshot s, DateTime nowUtc)
    {
        var held = d.IrregularTomestones.Select(id => (id, n: s.ItemCount(id))).Where(x => x.n > 0).ToList();
        var total = held.Sum(x => x.n);
        var lines = held.Select(x => $"{d.ItemNames.GetValueOrDefault(x.id, $"item {x.id}")}: {x.n:N0}").ToArray();
        const string leftovers = " Rewards for unfinished week 6 objectives of the First Hunt can be redeemed from an itinerant moogle in Limsa Lominsa, " +
                                 "New Gridania or Ul'dah until the 8.0 maintenance starts (official, 7.58 patch notes).";
        if (nowUtc < PrepData.MoogleTroveEndUtc)
            return PrepItem.Of(Ending,
                total > 0 ? $"Moogle Treasure Trove: spend {total:N0} irregular tomestones, event ends {Local(PrepData.MoogleTroveEndUtc)}"
                    : $"Moogle Treasure Trove ends {Local(PrepData.MoogleTroveEndUtc)}",
                total > 0 ? Status.Todo : Status.Info, Source.Guide,
                "The Second Hunt for Astronomy stops giving irregular tomestones on 11 Jan 2027, 11:59 p.m. PST (guides). One guide says they can be exchanged until Patch 8.1; spend them sooner to be safe." + leftovers,
                lines);
        return total == 0 ? null
            : PrepItem.Of(Ending, $"Moogle Treasure Trove: exchange your {total:N0} irregular tomestones", Status.Todo, Source.Guide,
                "The event has ended. One guide says irregular tomestones can still be exchanged with an itinerant moogle until Patch 8.1; don't count on longer." + leftovers,
                lines);
    }

    private static IEnumerable<PrepItem> Pvp(Snapshot s)
    {
        if (!s.PvpLoaded)
        {
            yield return PrepItem.Of(Ending, "PvP series: open your PvP profile once to read it", Status.Info, Source.Guide,
                "The current PvP series runs until 8.0, and the previous series' unclaimed rewards can only be claimed until it ends (7.56 patch notes, via guide).");
            yield break;
        }
        var unclaimed = s.SeriesRank - s.SeriesClaimed;
        yield return PrepItem.Of(Ending,
            unclaimed > 0 ? $"PvP Series {s.Series}: claim rewards for levels {s.SeriesClaimed + 1}–{s.SeriesRank}" : $"PvP Series {s.Series}: level {s.SeriesRank}, everything claimed",
            unclaimed > 0 ? Status.Todo : Status.Info, Source.Guide,
            "The series ends with 8.0. Series EXP also comes from Frontline and casual Crystalline Conflict (guide). Claim at Character > PvP Profile > Series Malmstones.");
        var prev = s.PreviousSeriesRank - s.PreviousSeriesClaimed;
        if (prev > 0)
            yield return PrepItem.Of(Ending, $"Previous PvP series: rewards for levels {s.PreviousSeriesClaimed + 1}–{s.PreviousSeriesRank} unclaimed",
                Status.Todo, Source.Guide, "Last series' rewards can be claimed only until the current series ends at 8.0 (guide, citing the 7.56 notes).");
    }

    private static PrepItem Keybound(PrepData d, Snapshot s)
    {
        var unlockables = d.KeyboundShop.Where(e => e.Unlockable).ToList();
        var missing = unlockables.Where(e => !s.ItemUnlocked(e.ItemId)).ToList();
        var outfit = d.KeyboundShop.Where(e => !e.Unlockable && IsWearable(e.Category)).ToList();
        var outfitHeld = outfit.Count(e => s.ItemCount(e.ItemId) > 0);
        var mgc = s.ItemCount(PrepData.Mgc);
        var need = missing.Sum(e => e.Cost);
        var lines = missing.Select(e => $"{e.Name} ({e.Category}, {e.Cost:N0} MGC)").ToList();
        foreach (var e in d.KeyboundShop.Where(e => !e.Unlockable && !IsWearable(e.Category)))
            lines.Add($"Also sold, not counted: {e.Name} ({e.Cost:N0} MGC)");
        if (outfit.Count > 0)
            lines.Add($"Outfit pieces held in bags or armoury: {outfitHeld}/{outfit.Count} (the armoire and glamour dresser aren't counted)");
        return PrepItem.Of(Ending,
            missing.Count == 0 ? "Keybound Brawler: every unlockable reward learned" : $"Keybound Brawler: {missing.Count} rewards left, {need:N0} MGC (you have {mgc:N0})",
            missing.Count == 0 ? Status.Done : Status.Todo, Source.Guide,
            "The Gold Saucer typing activity runs until 8.0 and may return later at irregular times (guide). Unlock: level 15, Gold Saucer, then \"Keyward Bound\" from the Catlike Mammet.",
            lines.ToArray());
    }

    private static bool IsWearable(string category) =>
        category is "Head" or "Body" or "Hands" or "Legs" or "Feet" or "Earrings" or "Necklace" or "Bracelets" or "Ring";

    private static PrepItem Tomestones(PrepData d, Snapshot s)
    {
        var held = d.Tomestones.Select(t => (t, n: s.ItemCount(t.ItemId))).Where(x => x.n > 0).ToList();
        return PrepItem.Of(Spend,
            held.Count == 0 ? "Named tomestones: none held" : "Spend your tomestones: " + string.Join(", ", held.Select(x => $"{x.n:N0} {Short(x.t.Name)}")),
            held.Count == 0 ? Status.Done : Status.Todo, Source.Official,
            "\"Allagan tomestones of poetics will be removed\" and \"the separate named varieties … will no longer exist\" (Fan Festival 2026 Q&A). " +
            "Allagan tomestones stay as one general currency, earned alongside weekly Adventurer Activity points that can't be saved for the next week (Q&A). " +
            "What happens to amounts you hold hasn't been announced, so spending them is the safe choice. Augmented Credendum (i660, from Cihanti in Radz-at-Han) is a Poetics buy that also makes a leveling set for the new jobs.");
    }

    private static string Short(string tomestone) => tomestone.Replace("Allagan Tomestone of ", "");

    private static PrepItem Bait(PrepData d, Snapshot s)
    {
        var kinds = d.Bait.Select(id => (id, n: s.ItemCount(id))).Where(x => x.n > 0).ToList();
        return PrepItem.Of(Spend,
            kinds.Count == 0 ? "Fishing bait: none held" : $"Fishing bait: {kinds.Count} kinds, {kinds.Sum(x => x.n):N0} pieces held. Don't buy more",
            Status.Info, Source.Official,
            "In 8.0 bait stops being an item: you get it from NPCs for gil, by leveling Fisher or from quests, and use it indefinitely, and \"the bait you currently possess will be collected by a certain NPC and exchanged for gil or scrips\" (Fan Festival 2026 Q&A)."
            + (s.SaddlebagRead ? "" : " Saddlebag not counted: open it once to include it."));
    }

    /// <summary>The best piece held for each slot of a set (two rings), up to a level.</summary>
    public static List<SlotPick> BestSet(PrepData d, Snapshot s, GearSet set, int maxLevel)
    {
        var held = s.HeldGear.Where(d.Gear.ContainsKey).Select(id => d.Gear[id])
            .Where(g => g.Set == set && g.LevelEquip <= maxLevel)
            .OrderByDescending(g => g.ItemLevel).ToList();
        var picks = new List<SlotPick>();
        foreach (var slot in Enum.GetValues<Slot>())
        {
            var options = held.Where(g => g.Slot == slot).ToList();
            if (slot == Slot.Ring)
            {
                // Two rings: the same ring twice only if you hold two.
                var first = options.FirstOrDefault();
                var second = first == null ? null : options.FirstOrDefault(g => g.ItemId != first.ItemId)
                    ?? (s.ItemCount(first.ItemId) > 1 ? first : null);
                picks.Add(new SlotPick(slot, first));
                picks.Add(new SlotPick(slot, second));
            }
            else
                picks.Add(new SlotPick(slot, options.FirstOrDefault(), slot == Slot.Ears && s.ItemCount(PrepData.HalonesEarring) > 0));
        }
        return picks;
    }

    private static PrepItem LevelingSet(PrepData d, Snapshot s, GearSet set, string job)
    {
        var picks = BestSet(d, s, set, 90);
        var good = picks.Count(p => p.Ready);
        var lines = picks.Select(p => $"{p.Slot}: {(p.ExpEarring ? "Halone's Earring (+30% EXP to level 100)" : p.Item == null ? "none" : $"{p.Item.Name} (i{p.Item.ItemLevel}, Lv {p.Item.LevelEquip})")}").ToList();
        var top = BestSet(d, s, set, 100);
        var at100 = top.Where(p => p.ExpEarring || p.Item?.LevelEquip == 100).ToList();
        var lowest = at100.Where(p => !p.ExpEarring).Select(p => p.Item!.ItemLevel).DefaultIfEmpty(0).Min();
        lines.Add(at100.Count == top.Count
            ? $"Level 100 set: all {top.Count} slots, lowest i{lowest}"
            : $"Level 100 set: {at100.Count}/{top.Count} slots");
        if (PoeticsToFinish(d, picks, set) is { } cost && cost > 0)
        {
            var have = s.ItemCount(d.PoeticsItem);
            lines.Add($"Poetics to fill the {picks.Count - good} slots below i{PrepData.Level90Target}: {cost:N0} (you hold {have:N0}"
                      + (cost > d.PoeticsCap ? $"; the wallet holds {d.PoeticsCap:N0}, so buy as you earn)" : ")"));
        }
        return PrepItem.Of(NewJobs, $"{set} set for {job}: {good}/{picks.Count} slots at i{PrepData.Level90Target}+ (level 90)",
            good == picks.Count ? Status.Done : Status.Todo, Source.Guide,
            $"The new jobs are expected to start at level 90 (guides; not yet official). Augmented Credendum of {set} (i{PrepData.Level90Target}, Poetics, from Cihanti in Radz-at-Han) is the best level 90 gear. " +
            "Bastion is a tank and Zephyr physical ranged (official); that they wear Fending and Aiming is the usual pattern, not announced. Both can only be played in Evolved Mode (official). Bags, armoury and equipped gear are counted. " +
            "Halone's Earring, if you hold it, fills the ear slot: its attributes scale with your level and its EXP bonus lasts to level 100 (official).",
            lines.ToArray());
    }

    /// <summary>Poetics needed to buy the shop's level 90 piece for every slot below the target (the ring isn't unique, so two are counted); null when a price is missing.</summary>
    public static int? PoeticsToFinish(PrepData d, List<SlotPick> picks, GearSet set)
    {
        var total = 0;
        foreach (var p in picks.Where(p => !p.Ready))
        {
            var price = d.Gear.Values.Where(g => g.Set == set && g.Slot == p.Slot && g.LevelEquip == 90 && g.ItemLevel == PrepData.Level90Target && d.PoeticsCost.ContainsKey(g.ItemId))
                .Select(g => (int?)d.PoeticsCost[g.ItemId]).FirstOrDefault();
            if (price == null)
                return null;
            total += price.Value;
        }
        return total;
    }

    private static PrepItem Unlock(PrepData d, Snapshot s)
    {
        var best = BestCombatLevel(d, s);
        return PrepItem.Of(NewJobs, best >= 90 ? $"A combat job at level 90 or higher (highest {best})" : $"Get a combat job to level 90 (highest {best})",
            best >= 90 ? Status.Done : Status.Todo, Source.Guide,
            "A guide says the new jobs need another combat job at level 90, like past level-starting jobs. Not yet official.");
    }

    private static PrepItem Earring(PrepData d, Snapshot s) =>
        s.ItemCount(PrepData.HalonesEarring) > 0
            ? PrepItem.Of(NewJobs, "Halone's Earring (pre-order bonus) in your gear", Status.Done, Source.Official,
                "+30% EXP from defeating enemies, levels 1 to 100, Disciples of War and Magic only (official product page).")
            : PrepItem.Of(NewJobs, "Halone's Earring: not held", Status.Info, Source.Official,
                "Pre-order bonus: +30% EXP from defeating enemies, levels 1–100, on Disciples of War and Magic (official). Mog Station pre-orders register automatically; retailer codes are registered on the Mog Station. Check your armoury and the moogle letters if you pre-ordered.");

    private static IEnumerable<PrepItem> JobLevels(PrepData d, Snapshot s)
    {
        foreach (var (kind, name, source, why) in new[]
                 {
                     (JobKind.Combat, "Combat jobs", Source.Guide, "Every combat job at the cap, limited jobs aside, earns the Outrunner mount (achievement \"A Life of Adventure VI\", guide). Healers will be in short supply in queues with a new tank and DPS arriving (community)."),
                     (JobKind.Crafter, "Crafters", Source.Guide, "Crafters and gatherers at 100 can start on 8.0 recipes and nodes right away (guide)."),
                     (JobKind.Gatherer, "Gatherers", Source.Guide, "Crafters and gatherers at 100 can start on 8.0 recipes and nodes right away (guide)."),
                 })
        {
            var jobs = d.Jobs.Where(j => j.Kind == kind).Select(j => (j, lvl: s.Level(j.ExpArrayIndex))).ToList();
            var capped = jobs.Count(x => x.lvl >= s.LevelCap);
            var lines = jobs.Where(x => x.lvl < s.LevelCap).OrderByDescending(x => x.lvl).Select(x => $"{x.j.Abbreviation} {(x.lvl == 0 ? "not unlocked" : x.lvl)}").ToList();
            if (kind == JobKind.Combat)
            {
                var healers = jobs.Where(x => x.j.Role == 4).ToList();
                lines.Insert(0, $"Healers at {s.LevelCap}: {healers.Count(x => x.lvl >= s.LevelCap)}/{healers.Count}");
            }
            yield return PrepItem.Of(Levels, $"{name} at {s.LevelCap}: {capped}/{jobs.Count}", capped == jobs.Count ? Status.Done : Status.Info, source, why, lines.ToArray());
        }
    }

    /// <summary>The Tuesday 08:00 UTC weekly reset at or before a time.</summary>
    public static DateTime WeekStart(DateTime utc)
    {
        var day = utc.Date;
        var back = ((int)day.DayOfWeek - (int)DayOfWeek.Tuesday + 7) % 7;
        var start = day.AddDays(-back).AddHours(8);
        return start > utc ? start.AddDays(-7) : start;
    }

    /// <summary>The first day a journal picked up still lasts into early access (one week before the last reset before it).</summary>
    public static DateTime JournalPickupFrom => WeekStart(PrepData.EarlyAccessUtc).AddDays(-7);

    private static PrepItem WondrousTails(Snapshot s, DateTime nowUtc)
    {
        var from = JournalPickupFrom;
        var lastReset = WeekStart(PrepData.EarlyAccessUtc);
        const string why = "A completed Wondrous Tails journal gives half a level of EXP on the job you hand it in on. A journal lasts until the reset after next, " +
                           "so one picked up in the right week and finished can be handed in when early access opens, then a new one picked up (community).";
        // An expired journal can't be handed in any more, so it counts as none.
        var expires = s.HasJournal && s.JournalExpiresUtc is { } e && e > nowUtc ? e : (DateTime?)null;
        if (nowUtc >= PrepData.EarlyAccessUtc)
            return expires is { } last
                ? PrepItem.Of(Bank, $"Wondrous Tails: hand in your journal before {Local(last)} ({s.Stickers}/9 stickers)", Status.Todo, Source.Community, why)
                : PrepItem.Of(Bank, "Wondrous Tails: no banked journal to hand in", Status.Info, Source.Community, why);
        if (expires > PrepData.EarlyAccessUtc)
            return PrepItem.Of(Bank, $"Wondrous Tails: {s.Stickers}/9 stickers, lasts into early access (expires {Local(expires.Value)})",
                s.Stickers >= 9 ? Status.Done : Status.Todo, Source.Community, why);
        if (nowUtc < from)
            return PrepItem.Of(Bank, $"Wondrous Tails: pick up a journal after the reset on {Local(from)} and finish it before the 8.0 maintenance", Status.Info, Source.Community, why,
                expires is { } held ? $"Your current journal expires {Local(held)}: hand it in before then." : "");
        return PrepItem.Of(Bank, "Wondrous Tails: pick up a journal now and finish it before the 8.0 maintenance", Status.Todo, Source.Community, why,
            expires is { } old ? $"Hand in the journal you hold first: it expires {Local(old)}, before early access." : "",
            nowUtc < lastReset
                ? $"Best picked up before {Local(lastReset)}: then you can take a new one as soon as early access opens."
                : $"Picked up this week, it still lasts into early access, but the next one has to wait for the reset on {Local(lastReset.AddDays(7))}.");
    }

    /// <summary>A moment in the player's own time zone, like the dates in the window header.</summary>
    private static string Local(DateTime utc) => utc.ToLocalTime().ToString("ddd d MMM, HH:mm");

    private static PrepItem Banked(Snapshot s) =>
        PrepItem.Of(Bank, $"Banked turn-ins: {s.AcceptedQuests}/30 quests, {s.AcceptedLeves} leves, {s.AcceptedSocietyQuests} allied society quests",
            Status.Info, Source.Community,
            "Quests, battle leves and allied society dailies can be finished now and handed in when 8.0 opens, for EXP on the job you hand them in on " +
            "(society quests only on the job that accepted them, so not on the new jobs). Weekly challenge log entries and hunt marks work the same way (community).");

    private static PrepItem FreeSlots(Snapshot s) =>
        PrepItem.Of(Bags, $"Bag space: {s.FreeBagSlots}/140 slots free", s.FreeBagSlots >= 35 ? Status.Done : Status.Todo, Source.Guide,
            "Clear duplicates, sell or desynthesize, and move job gear into the armoire (7.5 lets job gear go there; dyes can be consolidated at the Calamity Salvager). Launch week fills bags fast (guide, community).");

    private static PrepItem Currencies(PrepData d, Snapshot s)
    {
        var lines = new List<string>();
        if (s.GrandCompany != 0 && s.CompanySealCap > 0)
            lines.Add($"Grand Company seals: {s.CompanySeals:N0}/{s.CompanySealCap:N0}");
        foreach (var c in d.Currencies.Where(c => !PrepData.SealItem.ContainsValue(c.ItemId)))
            lines.Add($"{c.Name}: {s.ItemCount(c.ItemId):N0}{(c.Cap > 1 ? $"/{c.Cap:N0}" : "")}");
        return PrepItem.Of(Money, "Currencies worth topping up", Status.Info, Source.Community,
            "New items usually join the seal, nut and gemstone shops at an expansion, and aetheryte tickets save gil while you travel (community; nothing announced for 8.0).",
            lines.ToArray());
    }
}
