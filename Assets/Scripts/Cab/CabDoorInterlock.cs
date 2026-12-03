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
        public static void CloseAll() { for (int i = doors.Count - 1; i >= 0; i--) if (doors[i] != null && doors[i].isActiveAndEnabled) doors[i].MoveTo(0f); }
        // Hardcore driving leaves the "doors closed" loop to the driver: traction is allowed with a door open, with one warning per
        // departure. Every other mode keeps the interlock.
        public static bool Hardcore { get { var e = CabEngineState.ActiveInstance; var d = e != null && Application.isPlaying ? e.GetComponent<CabDrivingModeDirector>() : null; return d != null && d.Mode == DriveMode.Hardcore; } }
        public static string TractionBlockReason => AnySideDoorOpen && !Hardcore ? "牵引闭锁：有车门未关闭" : null;
        static bool warned;
        // the single reminder in hardcore, given when traction is added with a door still open; re-armed once every door is shut
        public static string HardcoreReminder()
        {
            if (!AnySideDoorOpen) { warned = false; return null; }
            if (!Hardcore || warned) return null;
            warned = true; return "【提醒】有车门未关闭，仍在起步（硬核驾驶不拦截）";
        }
    }
}
