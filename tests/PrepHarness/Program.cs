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
Check(d.KeyboundShop.Any(e => e.Name == "Wind-up Barret" && e.Unlockable), "Keybound shop has Wind-up Barret");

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
Check(c2.Single(i => i.Group == Checklist.Story).Status == Status.Done, "ready: story done");
Check(c2.Single(i => i.Title.StartsWith("Named tomestones")).Status == Status.Done, "ready: no tomestones left");
Check(c2.Single(i => i.Title.StartsWith("Wondrous Tails")).Status == Status.Done, "ready: a full journal lasts into early access");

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
