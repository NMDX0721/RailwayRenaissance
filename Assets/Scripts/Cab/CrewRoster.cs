using System;
using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.UIElements;

namespace RailwayRenaissance.Cab
{
    // Someone the player can be. A new character is one more entry in the roster: the run of camera views that are theirs, the face on
    // their card, and the little mark that says what they are doing. The switcher, the C key and the remembered places follow from it.
    public sealed class CrewRole
    {
        public string id, name;
        public int first, count, home;                       // their views: first .. first + count - 1 (count < 0: all the rest); home: where they start
        public Func<float, VisualElement> face;              // a round portrait of the given radius
        public Func<AtoCameraViews, Icon> doing;
        public string body;                          // a human's model (under Resources): their arms are what is seen in first person
        public string paws;                          // a mouse's paw set (under Resources): what is seen of them in first person
        public Func<bool> unlocked = () => true;             // a locked character is not shown at all
        public bool Owns(int view) => view >= first && (count < 0 || view < first + count);
    }

    public static class CrewRoster
    {
        public static readonly CrewRole[] All =
        {
            new CrewRole
            {
                id = "crew", name = "乘务员", first = 0, count = AtoCameraViews.MouseFirst, home = 5, body = "World/Protagonist",
                face = radius => new CrewPortrait(radius),
                doing = views => views.Driving ? Icon.Wheel : views.Outside ? Icon.Outside : views.Seated ? Icon.Desk : views.Pace == Gait.Sprint ? Icon.Sprint : views.Pace == Gait.Run ? Icon.Run : Icon.Walk,
            },
            new CrewRole
            {
                id = "mouse", name = "小黄鼠", first = AtoCameraViews.MouseFirst, count = -1, home = AtoCameraViews.MouseFirst, paws = "World/TuanziPaws",
                face = radius => new CrewPortrait(radius, CrewAvatar.Mouse, new Color(1f, .86f, .48f, .97f)),
                doing = views => CabMouseSleep.Asleep ? Icon.Moon : Icon.Walk,
            },
        };

        public static CrewRole Of(int view) => Array.Find(All, r => r.Owns(view)) ?? All[0];

        // the next one round who can be played
        public static CrewRole After(CrewRole role)
        {
            int at = Array.IndexOf(All, role);
            for (int i = 1; i < All.Length; i++) { var next = All[(at + i) % All.Length]; if (next.unlocked()) return next; }
            return role;
        }
    }
}
