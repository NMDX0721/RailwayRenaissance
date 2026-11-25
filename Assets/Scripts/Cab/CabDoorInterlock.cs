using System.Collections.Generic;
using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Door interlock of the consist: the exterior side doors are locked above SpeedLockKmh (they cannot be opened and an open one is closed by the train),
    // and traction cannot be added while any side door is open ("door closed" loop). Gangway doors between cars stay usable in motion.
    public static class CabDoorInterlock
    {
        public const float SpeedLockKmh = 3f;
        static readonly List<CabSideDoor> doors = new List<CabSideDoor>();
        public static void Register(CabSideDoor d) { if (d != null && !doors.Contains(d)) doors.Add(d); }
        public static void Unregister(CabSideDoor d) { doors.Remove(d); }
        public static float SpeedOverrideKmh = -1f;   // review/test hook: >= 0 replaces the engine speed
        public static float SpeedKmh { get { if (SpeedOverrideKmh >= 0f) return SpeedOverrideKmh; var e = CabEngineState.ActiveInstance; return e != null && Application.isPlaying ? Mathf.Abs(e.CurrentSpeedKmh) : 0f; } }
        public static bool SpeedLocked => SpeedKmh > SpeedLockKmh;
        public static bool AnySideDoorOpen
        {
            get { for (int i = doors.Count - 1; i >= 0; i--) { var d = doors[i]; if (d == null) { doors.RemoveAt(i); continue; } if (d.isActiveAndEnabled && d.OpenFraction > .02f) return true; } return false; }
        }
        public static string TractionBlockReason => AnySideDoorOpen ? "牵引闭锁：有车门未关闭" : null;
    }
}
