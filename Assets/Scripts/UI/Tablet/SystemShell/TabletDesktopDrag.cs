using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace RailwayRenaissance.UI.Tablet.SystemShell
{
    /// <summary>
    /// 桌面图标拖动：长按图标拿起（半透明副本跟着手指），拖到别的格子、文件夹或屏幕边缘（翻页）后松手放下。
    /// 只负责手势与副本；落点和排布由使用方决定。拿起前的明显移动会取消长按。
    /// </summary>
    public sealed class TabletDesktopDrag
    {
        public enum SlotKind { Page0, Page1, Folder, FolderPanel }

        public struct Slot
        {
            public Rect rect;
            public SlotKind kind;
            public int index;
        }

        // 320ms 响应手感：按下微缩提示，轻微抖动不取消，拖起后防页面翻页抢占
        private const float HoldMs = 320f;
        private const float MoveCancel = 16f;
        private const float EdgeZone = 44f;
        private const long EdgeHoldMs = 550;
        private const float FolderCoreScale = 0.5f;
        private const float PanelExitMargin = 36f;

        private static float s_justDraggedUntil;
        /// <summary>刚放下图标的一小段时间内，图标上的点击不当作“打开应用”。</summary>
        public static bool JustDragged => Time.unscaledTime < s_justDraggedUntil;

        private readonly VisualElement _host;
        private readonly Func<string, VisualElement> _makeGhost;
        private readonly Func<bool, List<Slot>> _slots;
        private readonly Action<string, Slot?, bool> _onDrop;
        private readonly Action<int> _onEdge;
        private readonly Action<bool> _onActive;

        private VisualElement _ghost, _source;
        private string _app;
        private bool _fromFolder;
        private int _pointerId = -1;
        private IVisualElementScheduledItem _edgeFlip;
        private int _edgeDirection;
        private bool _overFolder;

        public bool Active { get; private set; }

        /// <param name="slots">按“是否从文件夹里拖”返回当前可放下的区域（世界坐标）。</param>
        /// <param name="onDrop">放下：应用名、命中的区域（没命中为 null）、是否从文件夹里拖出来。</param>
        /// <param name="onActive">可选的拖动开始和结束通知。仅通过 Active 查询状态的调用方可传 null。</param>
        public TabletDesktopDrag(VisualElement host, Func<string, VisualElement> makeGhost, Func<bool, List<Slot>> slots,
            Action<string, Slot?, bool> onDrop, Action<int> onEdge, Action<bool> onActive = null)
        {
            _host = host; _makeGhost = makeGhost; _slots = slots; _onDrop = onDrop; _onEdge = onEdge; _onActive = onActive;
        }

        public void Attach(VisualElement cell, string app, bool fromFolder = false)
        {
            int pid = -1;
            Vector2 down = Vector2.zero;
            Vector2 curPos = Vector2.zero;
            IVisualElementScheduledItem hold = null;

            cell.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0 || Active || pid != -1) return;
                pid = e.pointerId; down = e.position; curPos = e.position;
                cell.style.scale = new Scale(new Vector3(0.93f, 0.93f, 1f));
                hold?.Pause();
                hold = cell.schedule.Execute(() => { if (pid != -1) Begin(cell, app, pid, curPos, fromFolder); }).StartingIn((long)HoldMs);
            });
            cell.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (e.pointerId != pid) return;
                curPos = e.position;
                if (!Active)
                {
                    if (((Vector2)e.position - down).sqrMagnitude > MoveCancel * MoveCancel)
                    {
                        hold?.Pause();
                        pid = -1;
                        cell.style.scale = new Scale(Vector3.one);
                    }
                }
                else if (_source == cell)
                {
                    Move(e.position);
                    e.StopPropagation();
                }
            });
            cell.RegisterCallback<PointerUpEvent>(e =>
            {
                if (e.pointerId != pid) return;
                hold?.Pause();
                cell.style.scale = new Scale(Vector3.one);
                if (Active && _source == cell)
                {
                    End(e.position, true);
                    e.StopPropagation();
                }
                pid = -1;
            });
            void Cancel(int pointerId)
            {
                if (pointerId != pid) return;
                hold?.Pause();
                pid = -1;
                cell.style.scale = new Scale(Vector3.one);
                if (Active && _source == cell) End(Vector2.zero, false);
            }
            cell.RegisterCallback<PointerCancelEvent>(e => Cancel(e.pointerId));
            cell.RegisterCallback<PointerCaptureOutEvent>(e => { if (e.target == cell) Cancel(e.pointerId); });
        }

        private void Begin(VisualElement cell, string app, int pointerId, Vector2 pos, bool fromFolder)
        {
            if (Active) return;
            Active = true; _source = cell; _app = app; _fromFolder = fromFolder; _pointerId = pointerId;
            cell.CapturePointer(pointerId);
            cell.style.scale = new Scale(Vector3.one);
            cell.style.opacity = 0.25f;
            AndroidNative.HapticClick();
            _ghost = _makeGhost(app);
            if (_ghost != null)
            {
                _ghost.usageHints = UsageHints.DynamicTransform;
                _ghost.pickingMode = PickingMode.Ignore;
                _ghost.style.position = Position.Absolute;
                _ghost.style.left = _ghost.style.top = 0;
                _ghost.style.scale = new Scale(new Vector3(1.18f, 1.18f, 1f));
                _ghost.style.opacity = 0.92f;
                _host.Add(_ghost);
                _ghost.BringToFront();
                Move(pos);
            }
            _onActive?.Invoke(true);
        }

        private void PlaceGhost(Vector2 world)
        {
            if (_ghost == null) return;
            Vector2 local = _host.WorldToLocal(world);
            _ghost.style.translate = new Translate(local.x - _ghost.style.width.value.value * 0.5f,
                local.y - _ghost.style.height.value.value * 0.5f - 8f);
        }

        private Slot? Hit(Vector2 world)
        {
            foreach (var s in _slots(_fromFolder))
            {
                Rect r = s.rect;
                if (s.kind == SlotKind.Folder)
                {
                    float w = r.width * FolderCoreScale, h = r.height * FolderCoreScale;
                    r = new Rect(r.center.x - w * 0.5f, r.center.y - h * 0.5f, w, h);
                }
                else if (s.kind == SlotKind.FolderPanel)
                    r = new Rect(r.xMin - PanelExitMargin, r.yMin - PanelExitMargin, r.width + PanelExitMargin * 2f, r.height + PanelExitMargin * 2f);
                if (r.Contains(world)) return s;
            }
            return null;
        }

        private void Move(Vector2 world)
        {
            PlaceGhost(world);
            var hit = Hit(world);
            bool overFolder = hit.HasValue && hit.Value.kind == SlotKind.Folder;
            if (_ghost != null && _overFolder != overFolder)
            {
                _overFolder = overFolder;
                float scale = overFolder ? 0.8f : 1.18f;
                _ghost.style.scale = new Scale(new Vector3(scale, scale, 1f));
                AndroidNative.HapticTick();
            }

            // 贴着屏幕左右边缘停一会儿：翻页，方便把图标拖到另一页
            Rect hostRect = _host.worldBound;
            int dir = world.x < hostRect.xMin + EdgeZone ? -1 : world.x > hostRect.xMax - EdgeZone ? 1 : 0;
            if (_fromFolder) dir = 0;
            if (dir == _edgeDirection) return;
            _edgeDirection = dir;
            _edgeFlip?.Pause();
            if (dir != 0)
                _edgeFlip = _host.schedule.Execute(() => { AndroidNative.HapticTick(); _onEdge?.Invoke(_edgeDirection); }).StartingIn(EdgeHoldMs);
        }

        private void End(Vector2 world, bool drop)
        {
            if (!Active) return;
            Active = false;
            s_justDraggedUntil = Time.unscaledTime + 0.3f;
            if (_source != null)
            {
                if (_source.HasPointerCapture(_pointerId)) _source.ReleasePointer(_pointerId);
                _source.style.opacity = 1f;
            }
            if (_ghost != null) { _ghost.RemoveFromHierarchy(); _ghost = null; }
            string app = _app; bool fromFolder = _fromFolder;
            _source = null; _pointerId = -1;
            _edgeFlip?.Pause();
            _edgeDirection = 0;
            _overFolder = false;
            _onActive?.Invoke(false);
            var target = drop ? Hit(world) : null;
            if (target.HasValue) AndroidNative.HapticTick();
            if (drop) _onDrop?.Invoke(app, target, fromFolder);
        }
    }
}
