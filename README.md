# Evercold Mammet

> [!NOTE]
> **AI disclosure:** This plugin was created with the use of AI (Anthropic's Claude).

A Dalamud plugin that checks your character against a list of things to get done before **Evercold** (patch 8.0). Early access starts 19 Feb 2027 and launch is 23 Feb 2027. It reads your game state and shows what's done and what's left. Every note says whether the advice comes from Square Enix, a written guide or the community.

`/evercold` opens the checklist. The server info bar shows a countdown to early access and how many items are left to do; click it to open the window. The servers close for maintenance before early access; no time has been announced, so finish a few days ahead.

## What it checks

| Section | Checks |
|---|---|
| Story | Dawntrail MSQ through Windborne (7.56): how many quests are left, which is next, and whether you have the level 100 combat job the 7.5 quests need |
| Ends at 8.0 | The login gift, PvP Series rewards not yet claimed (this series and the previous one), Crystalline Conflict season rewards, Crucible Rankings, Moogle Treasure Trove tomestones you still hold and when the event ends, and Keybound Brawler unlockables you haven't learned, with their MGC cost |
| Spend before 8.0 | Named tomestones you hold (Poetics and the named ones are being removed), and fishing bait (bait stops being an item, so don't buy more) |
| New jobs (Bastion, Zephyr) | Your best Fending and Aiming level 90 set against i660 (Augmented Credendum) and the Poetics it takes to fill the gaps, a combat job at 90, and Halone's Earring, which fills the ear slot of both sets if you hold it |
| Levels | Combat jobs (limited jobs aside), healers, crafters and gatherers at 100 |
| Bank launch-day EXP | When to pick up a Wondrous Tails journal so it lasts into early access, plus how many quests, leves and allied society dailies you're holding |
| Inventory | Free bag slots |
| Currencies | GC seals, bicolor gemstones, nuts and similar against their caps |

Bags, armoury chest, equipped gear, crystals and currency are counted. The saddlebag is counted once you've opened it this session; the PvP profile once it has loaded. Nothing is sent to the server.

See [SOURCES.md](SOURCES.md) for where each piece of advice comes from.

## Progress file

Tick **Save my progress to a file** to have the plugin write `progress-<character id>.json` to its config folder whenever something changes, for a page or script on your PC that follows along. It holds finished and accepted quests, open and cleared Dawntrail duties, flying unlocks, job levels, Dawntrail society reputation, tomestones, PvP series, Keybound Brawler, Wondrous Tails (stickers, and the 16 duties with whether each is done) and finished achievements. It's off by default and nothing is uploaded.

The game only loads your achievements when you open the Achievements window, and the plugin doesn't ask for them itself. Open that window once in a session to bring the list up to date; until then the file keeps the last list, with the time it was read.

## Language support

English game clients only, for now. Want another language? [Open an issue](https://github.com/RancourousIvory/EvercoldMammet/issues/new) and say which one you play in.

## Install

Evercold Mammet isn't in the official Dalamud plugin list. Add the custom repository for all Mammet plugins instead:

1. In game, type `/xlsettings` and open the **Experimental** tab.
2. Under **Custom Plugin Repositories**, paste this URL into an empty row, click **+**, tick **Enabled**, and **Save**:
   ```
   https://raw.githubusercontent.com/RancourousIvory/MammetPlugins/main/repo.json
   ```
3. Type `/xlplugins`, search for **Evercold Mammet** and install it. Updates arrive through the plugin installer like any other plugin.

Custom repositories aren't reviewed by the Dalamud team. Only add repositories you trust.

## Building from source

1. Build: `dotnet build -c Release` in `EvercoldMammet/` (needs the .NET 10 SDK and XIVLauncher installed).
2. In game: `/xlsettings` → **Experimental** → **Dev Plugin Locations** → add
   the full path to `EvercoldMammet\bin\Release\EvercoldMammet.dll` in your clone → Save.
3. `/xlplugins` → **Dev Tools** → **Installed Dev Plugins** → enable **Evercold Mammet**.

After a rebuild, disable and re-enable the plugin (or turn on auto-reload in the dev plugin list).

## Releasing

First add a `## <version>` section to [CHANGELOG.md](CHANGELOG.md) saying what changed for players. They see it in Dalamud's plugin installer, and a release without one fails.

Push a version tag such as `v0.1.0.0`. The Release workflow builds the plugin with that version, attaches `latest.zip` to a GitHub release, and updates `repo.json` on `main`. [MammetPlugins](https://github.com/RancourousIvory/MammetPlugins), the repository players install from, picks it up from there.

## Tests

```
dotnet build EvercoldMammet/EvercoldMammet.csproj
cd tests/PrepHarness && dotnet run
```

The harness builds every table from the installed game data (pass a different sqpack folder as the first argument, or set `FFXIV_SQPACK`). It checks that the fixed ids still mean what the code expects and runs the checklist on made-up characters. It exits 1 if any check fails.

## License

Evercold Mammet is licensed under the [GNU Affero General Public License v3.0](LICENSE).
