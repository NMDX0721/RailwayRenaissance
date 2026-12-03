using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // The Wufeng line's working timetable, in minutes of the day. A placeholder table until the route system brings real services:
    // a train round the three stops every twenty minutes through the service day. Station names match CabEngineState's route.
    public static class CrewTimetable
    {
        public static readonly string[] Stops = { "雾峰", "分水岭", "茶山" };
        static readonly int[] Offset = { 0, 6, 13 };                        // minutes after the train leaves the first stop
        public const int First = 330, Last = 1410, Headway = 20;             // 05:30 to 23:30

        public static int Index(string station) { int i = System.Array.IndexOf(Stops, station); return i < 0 ? 0 : i; }
        public static string Name(int index) => Stops[(index % Stops.Length + Stops.Length) % Stops.Length];

        // the first booked time at a stop that is not already past; after the last train, tomorrow's first
        public static int Booked(int index, float now)
        {
            int offset = Offset[(index % Stops.Length + Stops.Length) % Stops.Length];
            for (int leave = First; leave <= Last; leave += Headway) if (leave + offset >= now - .5f) return leave + offset;
            return First + offset;
        }

        // minutes booked from the stop before to this one
        public static int Leg(int index)
        {
            int i = (index % Stops.Length + Stops.Length) % Stops.Length;
            return i == 0 ? Headway - Offset[Offset.Length - 1] : Offset[i] - Offset[i - 1];
        }

        public static string Clock(float minutes) { int m = ((int)Mathf.Floor(minutes) % 1440 + 1440) % 1440; return (m / 60).ToString("00") + ":" + (m % 60).ToString("00"); }
    }
}
