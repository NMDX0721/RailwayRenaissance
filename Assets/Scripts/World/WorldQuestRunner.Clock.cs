using System.Collections.Generic;
using RailwayRenaissance.Quests;
using RailwayRenaissance.UI.Interact;
using UnityEngine;

namespace RailwayRenaissance.World
{
    // The 3D day: once the player is on foot the sky runs on its own, one day in `director.dayMinutes` real minutes (27 by default).
    // To speed it up, sit on a platform bench (director.waitSpots) and wait an hour or until the next part of the day; the sky runs
    // forward fast while the player sits. Waiting stops at `director.waitUntil` (21:30): the night is closed on the duty-room sofa,
    // which is what turns GameData's day.
    public sealed partial class WorldQuestRunner
    {
        static readonly (float hour, string word)[] DayParts = { (6.5f, "早班"), (9.5f, "上午"), (12.5f, "午后"), (17f, "傍晚"), (20f, "入夜") };
        const float WaitHoursPerSecond = 3f;

        bool clockStarted, waiting;
        float waitTo;

        void StartClock()
        {
            if (clockStarted || bridge.Atmosphere == null) return;
            clockStarted = true;
            bridge.Atmosphere.SetAutoAdvance(true, Mathf.Max(1f, WorldQuests.Director.dayMinutes));
        }

        // a bench was used: offer an hour, the next part of the day, or nothing
        bool TryWait(CorridorInteractableAnchor a)
        {
            if (a == null || !a.anchorId.StartsWith("wait_", System.StringComparison.Ordinal)) return false;
            var atmos = bridge.Atmosphere; if (atmos == null) return true;
            float now = atmos.Hour, limit = WorldQuests.Director.waitUntil;
            if (now >= limit - .1f || now < 5f) { Say("候车长椅", "天已经黑了，回值班室沙发结算今天吧。"); return true; }

            var targets = new List<float>(); var options = new List<ChoiceOption>();
            targets.Add(Mathf.Min(now + 1f, limit)); options.Add(new ChoiceOption { word = "等一小时" });
            foreach (var (hour, word) in DayParts)
                if (hour > now + 1.05f && hour <= limit) { targets.Add(hour); options.Add(new ChoiceOption { word = "等到" + word }); break; }
            options.Add(new ChoiceOption { word = "不等了" });
            ChoiceCard.Show("坐在长椅上，要等多久？（现在 " + Clock(now) + "）", options, 15f, index =>
            {
                if (index < 0 || index >= targets.Count) return;
                waitTo = targets[index]; waiting = true; Busy = true;
            });
            return true;
        }

        void UpdateWait(float dt)
        {
            if (!waiting) return;
            var atmos = bridge.Atmosphere;
            if (atmos == null || !bridge.IsWorldWalking) { EndWait(); return; }
            atmos.AutoAdvance = false;
            float h = Mathf.MoveTowards(atmos.Hour, waitTo, WaitHoursPerSecond * dt);
            atmos.SetHour(h);
            if (h >= waitTo - .001f) { EndWait(); Say("候车长椅", "坐了一会儿，已经 " + Clock(h) + " 了。"); }
        }

        void EndWait()
        {
            waiting = false; Busy = false;
            if (bridge.Atmosphere != null) bridge.Atmosphere.AutoAdvance = true;
        }

        static string Clock(float h) { int m = Mathf.FloorToInt(Mathf.Repeat(h, 24f) * 60f); return (m / 60).ToString("00") + ":" + (m % 60).ToString("00"); }
    }
}
