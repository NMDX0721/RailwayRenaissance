using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Rubbish life-cycle of the washroom: a clean-up crew empties the bin before departure, but only if a cleaner was on duty and did not slip up.
    // Passengers leave litter at each stop (bin first, the floor once the bin is heaped). The player can pick floor litter up and bin it, or call the cleaner.
    public sealed class WashroomLitter : MonoBehaviour
    {
        public ToiletBin bin;
        public LitterPiece[] floorPieces;
        [Range(0, 1)] public float neglectChance = .30f;   // chance the crew misses the washroom on a given turn-round
        public bool cleanerOnDuty = true;                  // false: nobody was rostered, nothing gets cleaned before departure
        public float cleanerDelay = 14f;                   // seconds from calling the cleaner to the washroom being done
        public int carried;                                // pieces of rubbish in the player's hands
        float cleanAt = -1f; bool wasStopped = true, wasMoving; System.Random rng = new System.Random(7);

        public bool CleanerCalled => cleanAt >= 0f;

        void Start() { OnDeparture(); }

        void Update()
        {
            if (cleanAt >= 0f && Time.time >= cleanAt) { CleanNow(); }
            var e = CabEngineState.ActiveInstance; if (e == null) return;
            bool stopped = e.IsStationStopped, moving = e.CurrentSpeedKmh > 3f;
            if (stopped && !wasStopped) OnArrival();
            if (moving && !wasMoving && wasStopped) OnDeparture();
            if (stopped) wasStopped = true; else if (moving) wasStopped = false;
            wasMoving = moving;
        }

        // Passengers get off: some leave rubbish.
        public void OnArrival()
        {
            int n = rng.Next(0, 5); for (int i = 0; i < n; i++) Litter();
        }

        // Turn-round finished: the crew empties the bin and sweeps the floor, unless nobody came or they were careless.
        public void OnDeparture()
        {
            bool crewCame = cleanerOnDuty && rng.NextDouble() >= neglectChance;
            if (crewCame) CleanNow();
            else if (bin != null && bin.Count == 0 && AnyFloor() == 0) { /* nothing was left to miss */ }
        }

        public void CleanNow()
        {
            cleanAt = -1f; if (bin != null) bin.Empty();
            if (floorPieces != null) foreach (var p in floorPieces) if (p != null) p.Hide();
        }

        public void CallCleaner() { if (cleanAt < 0f) cleanAt = Time.time + cleanerDelay; }

        void Litter()
        {
            if (bin != null && !bin.Full && bin.Count < 10) { bin.SetCount(bin.Count + 1); return; }
            if (floorPieces == null) return;
            int start = rng.Next(floorPieces.Length);
            for (int k = 0; k < floorPieces.Length; k++) { var p = floorPieces[(start + k) % floorPieces.Length]; if (p != null && !p.Shown) { p.Show(); return; } }
        }

        int AnyFloor() { int n = 0; if (floorPieces != null) foreach (var p in floorPieces) if (p != null && p.Shown) n++; return n; }

        public void PickedUp() { carried++; }

        // "Throw rubbish": uses a piece from the player's hands if holding any, otherwise a piece of their own.
        public void ThrowOne() { if (carried > 0) carried--; if (bin != null) bin.Throw(); }
    }
}
