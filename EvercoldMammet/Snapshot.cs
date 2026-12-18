using System;
using System.Collections.Generic;

namespace EvercoldMammet;

/// <summary>
/// What the checklist needs to know about the character, as plain values: GameState fills it in game, the harness
/// makes them up.
/// </summary>
public sealed class Snapshot
{
    public Func<uint, bool> QuestDone { get; init; } = _ => false;

    /// <summary>Held count of an item: bags, armoury chest, equipped, crystals/currency and the saddlebag if opened.</summary>
    public Func<uint, int> ItemCount { get; init; } = _ => 0;

    /// <summary>Whether an unlockable item (mount, minion, emote, orchestrion roll…) is already learned.</summary>
    public Func<uint, bool> ItemUnlocked { get; init; } = _ => false;

    /// <summary>Level by ExpArrayIndex.</summary>
    public Func<int, int> Level { get; init; } = _ => 0;

    public int LevelCap { get; init; } = 100;
    public int GrandCompany { get; init; }
    public int CompanySeals { get; init; }
    public int CompanySealCap { get; init; }

    // PvP series (PvPProfile). Ranks are the series level; claimed = rewards collected up to that level.
    public bool PvpLoaded { get; init; }
    public int Series { get; init; }
    public int SeriesRank { get; init; }
    public int SeriesClaimed { get; init; }
    public int PreviousSeriesRank { get; init; }
    public int PreviousSeriesClaimed { get; init; }

    // Wondrous Tails.
    public bool HasJournal { get; init; }
    public int Stickers { get; init; }
    public DateTime? JournalExpiresUtc { get; init; }

    // Banked launch-day EXP.
    public int AcceptedQuests { get; init; }
    public int AcceptedLeves { get; init; }
    public int AcceptedSocietyQuests { get; init; }

    /// <summary>Empty slots in the four bag pages (140 in all).</summary>
    public int FreeBagSlots { get; init; }

    /// <summary>Distinct gear items held, by item id (for the leveling sets).</summary>
    public IReadOnlyCollection<uint> HeldGear { get; init; } = Array.Empty<uint>();

    /// <summary>Whether the saddlebag was readable (it is only loaded once opened this session).</summary>
    public bool SaddlebagRead { get; init; }
}
