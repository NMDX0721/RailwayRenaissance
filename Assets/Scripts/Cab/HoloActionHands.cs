using RailwayRenaissance.Characters;
using RailwayRenaissance.UI.Interact;
using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // What the player's hands do while a prompt is worked: which gesture (read from the shape of the prompt and its verb unless the
    // prompt names one), and where the thing is as it moves under the hand.
    public sealed partial class HoloAction
    {
        public HandGesture gesture;               // Auto = read from the form and the wording
        public System.Func<Vector3> touch;        // the part itself, when the prompt floats away from it
        const float HandStroke = .09f;            // metres a dragged part is followed over, when nothing says where it is

        HandGesture Gesture()
        {
            if (gesture != HandGesture.Auto) return gesture;
            bool Says(params string[] any) { foreach (var k in any) if (word.Contains(k)) return true; return false; }
            if (Says("搓洗")) return HandGesture.Rub;
            if (Says("钥匙", "主控")) return HandGesture.Pinch;
            if (Says("解开", "固定扣", "扳机", "捏")) return HandGesture.Squeeze;
            if (Says("喝", "热茶", "拿起", "端")) return HandGesture.Hold;
            var shape = Shape();
            if (shape == PromptForm.Wheel || shape == PromptForm.Lever) return HandGesture.Grip;
            if (shape == PromptForm.Knob) return HandGesture.Knob;
            if (shape == PromptForm.Button) return Says("推", "门", "盖", "收起", "整理", "摸", "拍") ? HandGesture.Palm : HandGesture.Press;
            if (Says("开关", "灯", "档", "拨")) return HandGesture.Flick;
            if (Says("水龙头", "阀")) return HandGesture.Knob;
            if (Says("推开", "推门", "关上")) return HandGesture.Palm;
            if (Says("拉", "帘", "抽", "屉")) return HandGesture.Hook;
            return HandGesture.Grip;
        }

        // the way the prompt is dragged, as a direction in the world
        Vector3 DragWay()
        {
            var t = cam.transform;
            switch (direction)
            {
                case HoloDirection.Up: return t.up;
                case HoloDirection.Down: return -t.up;
                case HoloDirection.Left: return -t.right;
                case HoloDirection.Right: return t.right;
                default: return t.forward;
            }
        }

        // a single click: the whole movement is played once
        void HandsTap()
        {
            var kind = Gesture(); var at = touch != null ? touch() : transform.position;
            int side = hand == HoloHand.Left ? -1 : hand == HoloHand.Right ? 1 : 0;
            CabHands.Do(kind, at, default, side);
        }

        // every frame the prompt is held
        void HandsOn()
        {
            var kind = Gesture(); var t = cam.transform;
            var at = touch != null ? touch() : transform.position;
            int side = hand == HoloHand.Left ? -1 : hand == HoloHand.Right ? 1 : 0;
            float twist = 0f, effort = holdSeconds > 0f ? Mathf.Clamp01(progress * 2.5f) : Mathf.Clamp01(along * 2f);
            if (dial is IHandRotary rotary)
            {
                // round the rim of the hand wheel, as far round as the wheel has been wound
                float angle = -along * rotary.Sweep * Mathf.Deg2Rad;
                var right = Vector3.ProjectOnPlane(t.right, Vector3.up).normalized; var ahead = Vector3.ProjectOnPlane(t.forward, Vector3.up).normalized;
                at += (right * Mathf.Cos(angle) + ahead * Mathf.Sin(angle)) * .09f; effort = 1f;
            }
            else if (Turning)
            {
                float turned_ = progress * 110f; twist = direction == HoloDirection.Rotate ? turned_ : -turned_; effort = 1f;
            }
            else if (direction != HoloDirection.None && touch == null)
                at += DragWay() * ((dial != null ? along - dialFrom : along) * HandStroke * (dial != null && dialFlipped ? -1f : 1f));
            if (kind == HandGesture.Hold && word.Contains("喝")) at = Vector3.Lerp(at, t.position + t.forward * .2f - t.up * .11f, Mathf.Clamp01(progress * 1.4f));
            if (Steady)
            {
                // one hand keeps hold while the other makes the movement
                CabHands.Hold(HandGesture.Grip, transform.position - t.right * .13f, 0f, 1f, -1); side = 1;
            }
            if (kind == HandGesture.Rub || word.Contains("毛毯") || word.Contains("提起"))
            {
                CabHands.Hold(kind, at - t.right * (kind == HandGesture.Rub ? 0f : .13f), twist, effort, -1);
                CabHands.Hold(kind, at + t.right * (kind == HandGesture.Rub ? 0f : .13f), twist, effort, 1);
                return;
            }
            CabHands.Hold(kind, at, twist, effort, side);
        }
    }
}
