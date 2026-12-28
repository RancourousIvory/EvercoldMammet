// Usage: PrepHarness [sqpack dir]   (or set FFXIV_SQPACK). Exits 1 if any check fails.
using System;
using System.Collections.Generic;
using System.Linq;
using EvercoldMammet;
using Lumina;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using Status = EvercoldMammet.Status;

var sqpack = args.Length > 0 ? args[0]
    : Environment.GetEnvironmentVariable("FFXIV_SQPACK") ?? @"C:\Program Files (x86)\SquareEnix\FINAL FANTASY XIV - A Realm Reborn\game\sqpack";
var gd = new GameData(sqpack);
var d = new PrepData(new LuminaSheets(gd));
var items = gd.GetExcelSheet<Item>()!;
var fails = 0;
void Check(bool ok, string what) { Console.WriteLine($"{(ok ? "   ok" : "!! FAIL")} {what}"); if (!ok) fails++; }
string Name(uint id) => items.GetRow(id).Name.ExtractText();

Check(d.Problems.Count == 0, "game data loads with no problems" + (d.Problems.Count > 0 ? ": " + string.Join("; ", d.Problems) : ""));

// Fixed ids still mean what the code says.
Check(gd.GetExcelSheet<Quest>()!.GetRow(PrepData.FinalDawntrailMsq).Name.ExtractText() == "Windborne", "quest 71014 is Windborne");
Check(d.DawntrailMsq.Count > 50 && d.DawntrailMsq[^1].RowId == PrepData.FinalDawntrailMsq, $"{d.DawntrailMsq.Count} Dawntrail MSQ quests, Windborne last");
Check(Name(PrepData.Mgc) == "MGC", "item 52322 is MGC");
Check(Name(PrepData.HalonesEarring) == "Halone's Earring", "item 52439 is Halone's Earring");

// Current named tomestones: found from the sheet, Poetics among them.
Console.WriteLine("   tomestones: " + string.Join(", ", d.Tomestones.Select(t => $"{t.Name} (cap {t.WeeklyCap})")));
Check(d.Tomestones.Any(t => t.Name.EndsWith("Poetics")) && d.Tomestones.Count is >= 2 and <= 6, "current tomestones include Poetics");

// Keybound shop, found by its currency.
Console.WriteLine($"   Keybound shop: {d.KeyboundShop.Count} items, {d.KeyboundShop.Count(e => e.Unlockable)} unlockable");
Check(d.KeyboundShop.Any(e => e.Name == "Magitek Scorpion Identification Key" && e.Cost == 430 && e.Unlockable), "Keybound shop has the Magitek Scorpion key at 430 MGC");
foreach (var e in d.KeyboundShop) Console.WriteLine($"     {(e.Unlockable ? "learn" : "     ")} {e.Name} ({e.Category}, {e.Cost} MGC)");
Check(d.KeyboundShop.Any(e => e.Name == "Keybound Coffer" && !e.Unlockable), "the Keybound Coffer isn't counted as something to learn");
Check(d.KeyboundShop.Any(e => e.Name == "Wind-up Barret" && e.Unlockable), "Keybound shop has Wind-up Barret");

// Login gift and Moogle Treasure Trove items.
Check(Name(PrepData.WrappedGift) == "Wrapped Gift", "item 51268 is Wrapped Gift");
Check(Name(PrepData.GoldChocoboFeather).Contains("Chocobo Feather"), $"item 12994 is Gold Chocobo Feather ({Name(PrepData.GoldChocoboFeather)})");
Console.WriteLine("   irregular tomestones: " + string.Join(", ", d.IrregularTomestones.Select(Name)));
Check(d.IrregularTomestones.Count is >= 1 and <= 3 && d.IrregularTomestones.All(id => Name(id).StartsWith("Irregular Tomestone of Astronomy")), "current irregular tomestones are the Astronomy ones");
Check(Name(d.PoeticsItem).EndsWith("Poetics") && d.PoeticsCap == 2000, "Poetics found, wallet holds 2,000");

// Leveling gear.
var fend = d.Gear.Values.Where(g => g.Set == GearSet.Fending).ToList();
var aim = d.Gear.Values.Where(g => g.Set == GearSet.Aiming).ToList();
Console.WriteLine($"   gear: {fend.Count} Fending, {aim.Count} Aiming");
Check(fend.Any(g => g.Name == "Augmented Credendum Circlet of Fending" && g.ItemLevel == 660 && g.LevelEquip == 90 && g.Slot == Slot.Head), "Augmented Credendum Circlet of Fending: Fending head, Lv 90, i660");
Check(aim.Any(g => g.Name.StartsWith("Augmented Credendum") && g.Name.EndsWith("of Aiming") && g.ItemLevel == 660), "Augmented Credendum of Aiming found");
Check(!d.Gear.Values.Any(g => g.Name.EndsWith("of Maiming") || g.Name.EndsWith("of Healing") || g.Name.EndsWith("of Casting")), "no Maiming, Healing or Casting gear counted");
foreach (var set in new[] { GearSet.Fending, GearSet.Aiming })
    foreach (var slot in Enum.GetValues<Slot>())
        Check(d.Gear.Values.Any(g => g.Set == set && g.Slot == slot && g.LevelEquip == 90 && g.ItemLevel >= 660), $"{set} {slot}: a level 90 piece at i660+ exists");

Check(d.Bait.Contains(items.First(i => i.Name.ExtractText() == "Versatile Lure").RowId) && d.Bait.Count > 50, $"{d.Bait.Count} bait items, Versatile Lure among them");
Check(d.Jobs.Count(j => j.Kind == JobKind.Crafter) == 8 && d.Jobs.Count(j => j.Kind == JobKind.Gatherer) == 3, "8 crafters, 3 gatherers");
Check(d.Jobs.Any(j => j.Abbreviation == "BRD") && !d.Jobs.Any(j => j.Abbreviation == "ARC"), "ARC and BRD counted once, as BRD");
Console.WriteLine("   combat: " + string.Join(" ", d.Jobs.Where(j => j.Kind == JobKind.Combat).Select(j => j.Abbreviation)));

var combat = d.Jobs.Where(j => j.Kind == JobKind.Combat).ToList();
Check(combat.Any(j => j.Abbreviation == "SMN") && combat.Count(j => j.Role == 4) == 4, "Summoner and all 4 healers (Scholar too) counted");
Check(!combat.Any(j => j.Abbreviation is "BLU" or "BST"), "limited jobs not counted");
Check(PrepData.LaunchDate.Contains("23"), $"launch shows as the 23rd in every time zone ({PrepData.LaunchDate})");

// Wondrous Tails timing: a journal picked up from this date lasts into early access.
Check(Checklist.JournalPickupFrom == new DateTime(2027, 2, 9, 8, 0, 0, DateTimeKind.Utc), $"journal pickup window opens {Checklist.JournalPickupFrom:yyyy-MM-dd HH:mm} UTC (Tue 9 Feb 2027)");

// A fresh character: everything still to do.
var now = new DateTime(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);
var poetics = d.Tomestones.First(t => t.Name.EndsWith("Poetics")).ItemId;
var fresh = new Snapshot { Level = _ => 0, ItemCount = id => id == poetics ? 1500 : 0, FreeBagSlots = 20, PvpLoaded = true, Series = 12, SeriesRank = 18, SeriesClaimed = 15 };
var c1 = Checklist.Build(d, fresh, now);
foreach (var i in c1) Console.WriteLine($"   [{i.Status}/{i.Source}] {i.Group} | {i.Title}");
Check(c1.Single(i => i.Title.StartsWith("Finish the Dawntrail story")).Status == Status.Todo, "fresh: story to do");
Check(c1.Single(i => i.Title.StartsWith("Spend your tomestones")).Title.Contains("1,500 Poetics"), "fresh: spend 1,500 Poetics");
Check(c1.Single(i => i.Title.StartsWith("PvP Series 12")).Title.Contains("levels 16–18"), "fresh: claim PvP levels 16–18");
Check(c1.Single(i => i.Title.StartsWith("Keybound Brawler")).Status == Status.Todo, "fresh: Keybound rewards to get");
Check(c1.Count(i => i.Title.StartsWith("Fending set") || i.Title.StartsWith("Aiming set")) == 2 && c1.Where(i => i.Title.Contains(" set for ")).All(i => i.Status == Status.Todo), "fresh: both leveling sets to do");

var story = c1.Single(i => i.Group == Checklist.Story);
Check(story.Lines.Any(l => l.Contains("level 100")), "fresh: story notes the level 100 job the 7.5 quests need");
Check(c1.Single(i => i.Title.StartsWith("Moogle Treasure Trove")).Status == Status.Info, "fresh: Treasure Trove shown with its end date");
Check(c1.Any(i => i.Title.StartsWith("Login gift")) && c1.Any(i => i.Title.StartsWith("Crystalline Conflict")) && c1.Any(i => i.Title.StartsWith("Crucible Rankings")), "fresh: login gift, Crystalline Conflict and Crucible notes shown");
var emptyFending = Checklist.BestSet(d, fresh, GearSet.Fending, 90);
Check(Checklist.PoeticsToFinish(d, emptyFending, GearSet.Fending) == 3455 && Checklist.PoeticsToFinish(d, Checklist.BestSet(d, fresh, GearSet.Aiming, 90), GearSet.Aiming) == 3455, "an empty leveling set costs 3,455 Poetics (two rings)");
Check(c1.Single(i => i.Title.StartsWith("Fending set")).Lines.Any(l => l.Contains("3,455") && l.Contains("1,500") && l.Contains("2,000")), "fresh: Fending set shows the Poetics needed, held and the wallet cap");
var trove = new Snapshot { ItemCount = id => id == d.IrregularTomestones[^1] ? 40 : 0 };
Check(Checklist.Build(d, trove, now).Single(i => i.Title.StartsWith("Moogle Treasure Trove")) is { Status: Status.Todo } mt && mt.Title.Contains("spend 40"), "Treasure Trove: 40 irregular tomestones to spend");
Check(Checklist.Build(d, trove, new DateTime(2027, 1, 20, 0, 0, 0, DateTimeKind.Utc)).Single(i => i.Title.StartsWith("Moogle Treasure Trove")).Title.Contains("exchange your 40"), "after the event: leftover irregular tomestones to exchange");
Check(!Checklist.Build(d, fresh, new DateTime(2027, 1, 20, 0, 0, 0, DateTimeKind.Utc)).Any(i => i.Title.StartsWith("Moogle Treasure Trove")), "after the event with none held: no Treasure Trove line");

// Halone's Earring fills the ear slot of both sets and comes off the Poetics totals.
var earring = new Snapshot { ItemCount = id => id == PrepData.HalonesEarring ? 1 : 0 };
foreach (var set in new[] { GearSet.Fending, GearSet.Aiming })
{
    var withEarring = Checklist.BestSet(d, earring, set, 90);
    Check(withEarring.Single(p => p.Slot == Slot.Ears).Ready && withEarring.Count(p => p.Ready) == 1, $"{set}: Halone's Earring fills the ear slot only");
    Check(Checklist.PoeticsToFinish(d, withEarring, set) == 3455 - 280, $"{set}: the earring takes 280 Poetics off the set (3,175)");
}
var c3 = Checklist.Build(d, earring, now).Single(i => i.Title.StartsWith("Fending set"));
Check(c3.Title.Contains("1/10") && c3.Lines.Any(l => l.StartsWith("Ears: Halone's Earring")) && c3.Lines.Any(l => l.Contains("Level 100 set: 1/10")), "earring: Fending set shows 1/10 with the earring in the ear slot");

// A prepared character: a full Credendum Fending set (two different rings), story done, tomestones spent.
var credFending = fend.Where(g => g.Name.StartsWith("Augmented Credendum") && g.LevelEquip == 90).ToList();
var rings = fend.Where(g => g.Slot == Slot.Ring && g.LevelEquip == 90 && g.ItemLevel >= 660).Take(2).ToList();
var held = credFending.Select(g => g.ItemId).Concat(rings.Select(g => g.ItemId)).Distinct().ToArray();
var ready = new Snapshot
{
    QuestDone = id => id == PrepData.FinalDawntrailMsq, HeldGear = held, ItemCount = id => held.Contains(id) ? 1 : 0,
    Level = _ => 100, FreeBagSlots = 60, HasJournal = true, Stickers = 9, JournalExpiresUtc = new DateTime(2027, 2, 23, 8, 0, 0, DateTimeKind.Utc),
};
var c2 = Checklist.Build(d, ready, now);
var fendItem = c2.Single(i => i.Title.StartsWith("Fending set"));
Console.WriteLine("   " + fendItem.Title + "\n     " + string.Join("\n     ", fendItem.Lines));
Check(fendItem.Status == Status.Done, "ready: Fending leveling set complete");
Check(!fendItem.Lines.Any(l => l.StartsWith("Poetics to fill")), "ready: no Poetics line on a finished set");
Check(!c2.Single(i => i.Group == Checklist.Story).Lines.Any(), "ready: no level 100 note once the story is done");
Check(c2.Single(i => i.Group == Checklist.Story).Status == Status.Done, "ready: story done");
Check(c2.Single(i => i.Title.StartsWith("Named tomestones")).Status == Status.Done, "ready: no tomestones left");
Check(c2.Single(i => i.Title.StartsWith("Wondrous Tails")).Status == Status.Done, "ready: a full journal lasts into early access");

Check(ready.Level(0) == 100 && c2.Single(i => i.Title.StartsWith("Combat jobs")).Status == Status.Done, "ready: every combat job at 100 is done");
var learned = new Snapshot { ItemUnlocked = id => d.KeyboundShop.Any(e => e.ItemId == id && e.Unlockable) };
Check(Checklist.Build(d, learned, now).Single(i => i.Title.StartsWith("Keybound Brawler")).Status == Status.Done, "Keybound is done once every reward is learned");

// Wondrous Tails by date and journal held.
PrepItem Tails(DateTime at, DateTime? expires, int stickers = 0) =>
    Checklist.Build(d, new Snapshot { HasJournal = expires != null, JournalExpiresUtc = expires, Stickers = stickers }, at).Single(i => i.Title.StartsWith("Wondrous Tails"));
DateTime Utc(int month, int day, int hour) => new(2027, month, day, hour, 0, 0, DateTimeKind.Utc);
Check(Tails(Utc(2, 10, 12), Utc(2, 16, 8)).Lines.Any(l => l.StartsWith("Hand in the journal you hold first")), "pickup week with an old journal: hand it in first");
Check(Tails(Utc(2, 10, 12), null).Lines.Any(l => l.StartsWith("Best picked up before")), "pickup week: shows when the window closes");
Check(Tails(Utc(2, 17, 12), null).Lines.Any(l => l.StartsWith("Picked up this week")), "last week: the next journal waits for the reset");
Check(!Tails(now, now.AddDays(-1)).Lines.Any(l => l.Length > 0), "an expired journal counts as none");
Check(Tails(Utc(2, 19, 12), Utc(2, 23, 8), 9) is { Status: Status.Todo } t && t.Title.Contains("hand in"), "early access: hand in the banked journal");
Check(Checklist.Build(d, fresh, Utc(2, 19, 12)).All(i => i.Group is Checklist.Story or Checklist.Bank), "early access: passed deadlines are gone");

// One ring held once can't fill both ring slots.
var oneRing = new Snapshot { HeldGear = [rings[0].ItemId], ItemCount = id => id == rings[0].ItemId ? 1 : 0 };
Check(Checklist.BestSet(d, oneRing, GearSet.Fending, 90).Count(p => p.Slot == Slot.Ring && p.Item != null) == 1, "one ring fills one ring slot");

Console.WriteLine(fails == 0 ? "\nAll checks passed." : $"\n{fails} check(s) failed.");
return fails == 0 ? 0 : 1;

sealed class LuminaSheets(GameData gd) : ISheets
{
    public ExcelSheet<T> Sheet<T>() where T : struct, IExcelRow<T> => gd.GetExcelSheet<T>()!;
    public ExcelSheet<RawRow> Raw(string name) => gd.Excel.GetSheet<RawRow>(name: name);
}
