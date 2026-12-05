using UnityEngine;

namespace RailwayRenaissance.World
{
    public enum CorridorAnchorKind
    {
        DispatchDesk,
        StrategyBoard,
        OrderBoard,
        TicketCounter,
        ShortwaveRadio,
        RestSofa,
        DepotShed,
        MouseNest,
        MouseWheel,
        SakuraTree,
        // added at run time by quests (WorldQuestRunner); kept after the scene's own kinds so saved scenes keep their values
        Telephone,
        SignalLever,
        CrossingGate,
        QuestSpot
    }

    /// <summary>
    /// 雾峰 3D 走廊内可交互地标锚点（办公/经营/休息/五鼠专属设施）。
    /// </summary>
    public sealed class CorridorInteractableAnchor : MonoBehaviour
    {
        public string anchorId;
        public string title;
        public string subtitle;
        public CorridorAnchorKind kind;
        public float interactRadius = 2.2f;
        public bool mouseFriendly = true;
        public Transform spinTarget;
        public Component target;   // SignalLever: its SemaphoreSignal; CrossingGate: its LevelCrossingGate
    }
}
