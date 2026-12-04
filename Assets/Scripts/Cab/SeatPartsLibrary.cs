using System;
using System.Collections.Generic;
using UnityEngine;

namespace RailwayRenaissance.Cab
{
    public enum SeatPart { Tray, Armrest, Shell, Frame }

    // The seat meshes cut into what stays and what moves (made by the editor step SeatPartsBuild from the placed model).
    public sealed class SeatPartsLibrary : ScriptableObject
    {
        [Serializable] public struct Split { public SeatPart kind; public Mesh source, still, moving; }
        public List<Split> splits = new List<Split>();

        public bool Find(Mesh source, out Split split)
        {
            foreach (var s in splits) if (s.source == source) { split = s; return true; }
            split = default; return false;
        }
    }
}
