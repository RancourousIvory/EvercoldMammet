using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace EvercoldMammet;

/// <summary>Finished achievement ids, and when the game's list was last read (first read of a session, or a change).</summary>
public sealed record AchievementList(uint[] Done, DateTime Read);

/// <summary>
/// Keeps a character's last known achievements. The game only has the list once the Achievements window has been opened
/// in a session, so until then the list already in the character's progress file stands.
/// </summary>
public sealed class SavedAchievements
{
    private ulong character;
    private bool readThisSession;
    private AchievementList? list;

    /// <param name="loaded">The finished ids in sheet order, or null while the game hasn't loaded its list.</param>
    public AchievementList? Update(ulong contentId, string path, uint[]? loaded, DateTime now)
    {
        if (contentId != character)
        {
            // Set only once the file was read: if it is locked, this throws and the next pass tries again, rather than
            // writing a file without the achievements.
            list = FromFile(path);
            character = contentId;
            readThisSession = false;
        }
        if (loaded == null)
            readThisSession = false; // logged out and in again: the next list is a new read
        else if (!readThisSession || list == null || !list.Done.SequenceEqual(loaded))
        {
            list = new AchievementList(loaded, now);
            readThisSession = true;
        }
        return list;
    }

    private static AchievementList? FromFile(string path)
    {
        if (!File.Exists(path))
            return null;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (!doc.RootElement.TryGetProperty("achievements", out var a) || a.ValueKind != JsonValueKind.Object)
                return null;
            return new AchievementList(a.GetProperty("done").EnumerateArray().Select(e => e.GetUInt32()).ToArray(), a.GetProperty("read").GetDateTime());
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException or System.Collections.Generic.KeyNotFoundException)
        {
            return null; // not a file we can use; it is about to be replaced
        }
    }
}
