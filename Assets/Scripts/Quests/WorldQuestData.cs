using System;

namespace RailwayRenaissance.Quests
{
    // The quest content as it is written in Resources/Quests/world_quests.json. Plain fields only, so that JsonUtility reads it and
    // writers can edit the file without touching code. Every id that ends up in the record is built by WorldQuests, except choice
    // options, whose ids are written out in full so that the visual novel and later chapters can read them by name.
    [Serializable]
    public sealed class WorldQuestFile
    {
        public WorldQuestDef[] quests = new WorldQuestDef[0];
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
        public bool autoStart = true;          // starts as soon as its scene is walked and its conditions hold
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
