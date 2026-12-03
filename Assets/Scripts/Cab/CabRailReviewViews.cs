using UnityEngine;
using RailwayRenaissance.UI.Interact;

namespace RailwayRenaissance.Cab
{
    [DefaultExecutionOrder(200)]
    public sealed class CabRailReviewViews : MonoBehaviour
    {
        [SerializeField] CabRailMotion motion;
        [SerializeField] Camera reviewCamera;
        int view=2;
        InteractPanel panel;
        public int View=>view;
        public void SetView(int value){view=Mathf.Clamp(value,0,2);LateUpdate();}
        public bool BlocksPointer(Vector2 screenPoint)=>isActiveAndEnabled&&panel!=null&&panel.ContainsGui(new Vector2(screenPoint.x,Screen.height-screenPoint.y));
        void OnDisable(){panel?.Remove();panel=null;}
        public void Configure(CabRailMotion source,Camera camera){motion=source;reviewCamera=camera;}
        void LateUpdate()
        {
            ReviewPanel();
            if(motion==null||reviewCamera==null)return;
            var body=motion.Vehicle;
            if(view==0)
            {
                reviewCamera.orthographic=false;reviewCamera.fieldOfView=65;
                reviewCamera.transform.SetPositionAndRotation(body.TransformPoint(new Vector3(.65f,1.38f,.78f)),body.rotation*Quaternion.LookRotation(new Vector3(-.05f,-.16f,-1.58f)));
            }
            else
            {
                var point=body.TransformPoint(view==1?new Vector3(0,-.65f,2.5f):new Vector3(0,.4f,8.6f));
                reviewCamera.orthographic=true;reviewCamera.orthographicSize=view==1?2.2f:11;
                reviewCamera.transform.position=point+body.rotation*(view==1?new Vector3(5,1.2f,-3):new Vector3(19,9,-17));reviewCamera.transform.LookAt(point);
            }
        }
        void ReviewPanel()
        {
            if(!Application.isPlaying||motion==null)return;
            if(panel==null||!panel.Alive)
            {
                panel?.Remove();var p=panel=new InteractPanel(PanelDock.BottomRight,360f,"走行部检查");
                p.Text(()=>$"位置 {motion.Station:F1} m · 车体侧倾 {motion.RollDegrees:F2}°",InteractTheme.Small);
                p.Chips(new InteractPanel.Chip("驾驶位",()=>view=0,()=>view==0),new InteractPanel.Chip("走行部",()=>view=1,()=>view==1),new InteractPanel.Chip("整车",()=>view=2,()=>view==2));
                p.Text(()=>"F2 显示启动与制动检查面板",InteractTheme.Small,InteractTheme.TextMute);
            }
            panel.Refresh();
        }
    }
}
