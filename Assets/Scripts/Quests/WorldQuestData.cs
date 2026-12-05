using System;

namespace RailwayRenaissance.Quests
{
    // The quest content as it is written in Resources/Quests/world_quests.json. Plain fields only, so that JsonUtility reads it and
    // writers can edit the file without touching code. Every id that ends up in the record is built by WorldQuests, except choice
    // options, whose ids are written out in full so that the visual novel and later chapters can read them by name.
    [Serializable]
    public sealed class WorldQuestFile
    {
        public WorldDirectorDef director = new WorldDirectorDef();
        public WorldQuestDef[] quests = new WorldQuestDef[0];
    }

    // The day: how long it lasts, how many daily quests it brings, where one can wait for time to pass.
    // User 12/5: a day of 24–30 minutes with ways to speed it up; the daily count varies but never drops below a floor;
    // failures cost the day's reward, nothing permanent.
    [Serializable]
    public sealed class WorldDirectorDef
    {
        public float dayMinutes = 27f;   // one 3D day in real minutes while walking the world
        public int minPerDay = 2;        // the floor: a day never brings fewer daily quests than this
        public int maxPerDay = 4;        // the count is drawn between the two each day (one fewer while a story quest runs, not below 1)
        public int routineMax = 1;       // at most this many with source "routine", unless needed to reach the floor
        public float waitUntil = 21.5f;  // waiting stops here: the night is closed on the duty-room sofa
        public WorldSpotDef[] waitSpots = new WorldSpotDef[0];   // benches where one can wait an hour or until the next part of the day
    }

    // When the day planner may pick a daily quest: the world changes first and the quest answers it. A field left at its default
    // does not filter.
    [Serializable]
    public sealed class WorldConditionDef
    {
        public int minDay;
        public int trainConditionBelow;         // 0 = any
        public int trustBelow;                  // 0 = any
        public int decayGradeAtLeast = -1;      // GameData.DecayGrade, 0..3
        public int politicalTierAtLeast = -1;   // GameData.PoliticalTier, 0..4
        public float sandAtLeast = -1f;         // sand-energy penetration at Wufeng, 0..1
    }

    [Serializable]
    public sealed class WorldQuestDef
    {
        public string id = "";
        public string title = "";
        public string giver = "";              // who asked, shown in the notebook
        public string source = "";             // story / person / operations / event / order / regulator / rival / found
        public string desc = "";
        public string scene = "wufeng";        // the 3D scene that starts it ("" = any)
        public string repeat = "once";         // once | daily
        public bool autoStart = true;          // starts as soon as its scene is walked and its conditions hold (daily quests: the planner)
        public string mechanic = "";           // what the player does (patrol, delivery, ritual…): one of each a day, not two days running
        public int weight = 1;                 // the planner's odds
        public string order = "";              // freight / urgent / story: bound to an open order of that type, completed with it
        public WorldConditionDef conditions = new WorldConditionDef();
        public string[] requires = new string[0];   // records that must exist before it can start
        public string[] excludes = new string[0];   // records that keep it from starting
        public int rewardMoney, rewardTrust;
        public WorldObjectiveDef[] objectives = new WorldObjectiveDef[0];
        public WorldChoiceDef[] choices = new WorldChoiceDef[0];
        public WorldEndingDef[] endings = new WorldEndingDef[0];
        public WorldSpotDef[] spots = new WorldSpotDef[0];
    }

    [Serializable]
    public sealed class WorldObjectiveDef
    {
        public string id = "";
        public string kind = "Interact";       // see WorldQuests.Kind
        public string key = "";                // anchor / spot id, station id, choice id … matched against reports
        public string text = "";               // the objective line on the HUD
        public string say = "";                // a line shown when it is done (dialogue, a call on the phone)
        public string marker = "";             // spot or anchor the HUD star points at ("" = key)
        public string[] after = new string[0]; // objectives that must be settled first
        public string[] when = new string[0];  // records this objective needs before it applies at all (branches)
        public string before = "";             // if that objective is settled first, this one is missed
        public bool optional;
        public float tolerance;                // Stop: metres from the mark; Timing: share of the sweep from the centre
        public string goodSay = "";            // said instead of `say` when the result is within tolerance
        public string missSay = "";            // said when it is missed
    }

    [Serializable]
    public sealed class WorldChoiceDef
    {
        public string id = "";
        public string speaker = "";
        public float seconds = 12f;
        public int timeoutOption;              // the option taken when the time runs out
        public WorldOptionDef[] options = new WorldOptionDef[0];
    }

    [Serializable]
    public sealed class WorldOptionDef
    {
        public string id = "";                 // written to the record as it stands
        public string word = "";               // two to four characters
    }

    [Serializable]
    public sealed class WorldEndingDef
    {
        public string id = "";
        public string title = "";
        public string text = "";
        public string[] when = new string[0];    // records (or quest-relative ids, see WorldQuests.Resolve) that must all exist
        public string[] unless = new string[0];  // none of these may exist
    }

    // A place the quest adds to the world while it runs: an interaction anchor made at run time, so scenes need no rebuild.
    [Serializable]
    public sealed class WorldSpotDef
    {
        public string id = "";
        public string title = "";
        public string subtitle = "";
        public string kind = "QuestSpot";      // QuestSpot / Telephone / SignalLever / CrossingGate
        public string place = "";              // anchor:<anchorId> | signal:wufeng | signal:chashan | gate:wufeng | track
        public float s, lateral, height;       // place = track (corridor metres, metres along Right, metres up); gate uses lateral too;
                                               // for an anchor place, where to go when the scene has no such anchor (lateral 0 = nowhere)
        public float ox, oy, oz;               // offset from the anchor / signal, in its own axes
        public float radius = 2.2f;
        public bool mouseFriendly = true;
        public string showWhen = "";           // only while this objective is ready ("" = while the quest runs)
    }
}
