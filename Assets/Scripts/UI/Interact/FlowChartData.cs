using System;
using System.Collections.Generic;
using UnityEngine;

namespace RailwayRenaissance.UI.Interact
{
    // Chapter flow chart as plain data. Nothing here knows about the 3D train, the story engine or the save format, so a main-line chapter,
    // an exploration branch or any other screen can fill one and show it with FlowChartView.
    public enum FlowNodeKind { Start, Action, Decision, Ending }

    [Serializable]
    public sealed class FlowNode
    {
        public string id = "";                 // matched against the record of what happened
        public string label = "";
        public FlowNodeKind kind = FlowNodeKind.Action;
        public int column;                     // left to right
        public float row;                      // 0 = main line, negative above, positive below
        public string[] from = new string[0];  // ids of the nodes leading here
        public string requires = "";           // note shown on a node that is behind a condition
        public Texture2D thumbnail;            // endings and the start
        [NonSerialized] public bool reached;
    }

    [Serializable]
    public sealed class FlowChartData
    {
        public string chapter = "";
        public string subtitle = "";
        public List<FlowNode> nodes = new List<FlowNode>();

        public FlowNode Add(string id, string label, FlowNodeKind kind, int column, float row, params string[] from)
        {
            var n = new FlowNode { id = id, label = label, kind = kind, column = column, row = row, from = from }; nodes.Add(n); return n;
        }

        // mark what the player actually did; the start counts as reached once anything after it is
        public FlowChartData Apply(Func<string, bool> happened)
        {
            foreach (var n in nodes) n.reached = n.kind == FlowNodeKind.Start || happened(n.id);
            return this;
        }

        public FlowNode Find(string id) => nodes.Find(n => n.id == id);
        public int Total => nodes.FindAll(n => n.kind != FlowNodeKind.Start).Count;
        public int Reached => nodes.FindAll(n => n.kind != FlowNodeKind.Start && n.reached).Count;
    }
}
