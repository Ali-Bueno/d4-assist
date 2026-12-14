using D4Memory.Ui;

namespace D4Assist.Game;

/// <summary>
/// One dungeon session's memory access — opened on dungeon entry, closed on exit (GameSession). Lets tests
/// supply a fake instead of touching the real process (production: LiveDungeonSessionReader).
/// </summary>
public interface IDungeonSessionReader : IDisposable
{
    /// <summary>Null when the position can no longer be read (process likely exited) — GameSession then leaves the dungeon.</summary>
    PlayerState? ReadPlayer();

    /// <summary>Null when the static scene route is unavailable for this build/session — caller falls back to a full scan.</summary>
    IReadOnlyList<TileState>? ReadTilesViaRoute();

    /// <summary>Placed actors; null when the actor pool route is unavailable for this build/session.</summary>
    IReadOnlyList<ActorState>? ReadActors();

    /// <summary>The expensive full CScene heap scan; called at most once per entry, plus on demand.</summary>
    IReadOnlyList<TileState> ReadTilesViaFullScan();

    /// <summary>The dialogue menu and the playing conversations; null when unknown for this build or unreadable.</summary>
    ConversationSnapshot? ReadConversation() => null;

    /// <summary>Names of the open watched menu screens; null while they are not located or unreadable.</summary>
    IReadOnlyList<string>? ReadMenus() => null;

    /// <summary>True while an in-engine cinematic plays; null while the player's state is unreadable.</summary>
    bool? ReadCinematic() => null;

    /// <summary>The player's life; null while unreadable.</summary>
    PlayerLife? ReadLife() => null;

    /// <summary>The player's level and the experience left to the next one; null while unreadable.</summary>
    PlayerExperience? ReadExperience() => null;

    /// <summary>The places the active quests' current phases name, as of the last actor read; null when unknown.</summary>
    IReadOnlyList<QuestPlace>? ReadQuestPlaces() => null;

    /// <summary>How often a followed quest moved on from a known phase in this session (ActiveQuests.PhaseChanges).</summary>
    int QuestPhaseChanges => 0;

    /// <summary>Every actor the game's map marks; null while the marker list isn't found.</summary>
    IReadOnlyList<MarkedActor>? ReadMapMarkers() => null;

    /// <summary>The actor SNOs the active quests' current phases name outright, as of the last actor read; null when unknown.</summary>
    IReadOnlySet<int>? ReadQuestActorSnos() => null;

    /// <summary>The quests whose objects are the player's (ActiveQuests.Owned: followed now or found in progress here); null when
    /// quests aren't read.</summary>
    IReadOnlyList<int>? ReadOwnedQuests() => null;

    /// <summary>No quest's step is here and a followed one's is shown in another world (ActiveQuests.StepElsewhere).</summary>
    bool QuestStepElsewhere => false;

    /// <summary>The level areas the current quest steps wait for the player to enter (ActiveQuests.AwaitedLevelAreas).</summary>
    IReadOnlySet<int> AwaitedLevelAreas => new HashSet<int>();

    /// <summary>True while a current quest step counts waves of kills (ActiveQuests.StepCountsWaves).</summary>
    bool QuestStepCountsWaves => false;

    /// <summary>The phase of each of <paramref name="quests"/> (quest SNO → its phase UIDs) whose {quest, phase} pair the module data
    /// holds: one scan, on the caller's thread. A pair at phase 0 is left out (a stray one, QuestPhaseLocator.Pick). Null when
    /// quests aren't read.</summary>
    IReadOnlyDictionary<int, uint>? FindQuestPhases(IReadOnlyDictionary<int, IReadOnlySet<uint>> quests) => null;

    /// <summary>The LevelArea SNOs of the local player's activated waypoints among <paramref name="waypointLevelAreas"/>, in
    /// activation order; null when unreadable.</summary>
    IReadOnlyList<int>? ReadActivatedWaypoints(IReadOnlySet<int> waypointLevelAreas) => null;

    /// <summary>The world map's center and zoom; null when unreadable. Meaningful while the map is open.</summary>
    MapView? ReadMapView() => null;

    /// <summary>The bounty pins of the quests the open world map holds, and their ends (MapBountyTableReader); slow, so off the poll threads.</summary>
    MapBounties? ReadMapBounties(IReadOnlySet<int> quests, MapBountyScanMemory memory) => null;

    /// <summary>Where the map pins these quests of the journal (QuestPinReader); slow, so off the poll threads.</summary>
    IReadOnlyList<QuestPin>? ReadQuestPins(IReadOnlySet<int> quests) => null;

    /// <summary>The session's world states, {WorldState SNO → value}; null when unreadable.</summary>
    IReadOnlyDictionary<int, int>? ReadWorldStates() => null;

    /// <summary>The game's world tier (eWorldTier: 0 Normal … 3 Penitent, 4 Torment 1 …, WorldTierReader); null when unreadable.</summary>
    int? ReadWorldTier() => null;

    /// <summary>The quest SNOs the local character has completed (CompletedQuestsReader); null when unreadable.</summary>
    IReadOnlySet<int>? ReadCompletedQuests() => null;

    /// <summary>Whether the difficulty statue's menu is open (WorldTierMenuReader; no screen of the registry); null when unreadable.</summary>
    bool? ReadWorldTierMenuOpen() => null;

    /// <summary>The local player's amount of each currency, indexed by eCurrencyType (CurrencyReader); null when unreadable.</summary>
    IReadOnlyList<long>? ReadCurrencies() => null;
}

/// <summary>Opening a session failed with the game running: no access to the process, no game module, or no player record.
/// Thrown in place of a plain InvalidOperationException, which means the game is not running.</summary>
public sealed class GameUnreadableException(string message) : InvalidOperationException(message);
