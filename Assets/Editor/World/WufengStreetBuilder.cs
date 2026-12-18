using RailwayRenaissance.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class WufengStreetBuilder
{
    const string Path = "Assets/Resources/World/WufengStationStreet.prefab";

    [MenuItem("Railway/World/Build Wufeng Station Street")]
    public static void Build()
    {
        var root = new GameObject("WufengStationStreet");
        try
        {
            var street = root.AddComponent<WufengStationStreet>();
            root.AddComponent<WufengAnimeInterior>();
            var parent = root.transform;
            Transform Group(string name,Vector3 position)
            {
                var t=new GameObject(name).transform;
                t.SetParent(root.transform,false);
                t.localPosition=position;
                return t;
            }
            Transform Box(string mat,float x,float y,float z,float w,float h,float d,bool solid=false)
            {
                var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name=mat;
                var t=go.transform;
                t.SetParent(parent,false);
                t.localPosition=new Vector3(x,y,z);
                t.localScale=new Vector3(w,h,d);
                var material=AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/World/Wufeng_"+mat+".mat");
                if (!material) throw new System.Exception("Missing street material "+mat);
                go.GetComponent<Renderer>().sharedMaterial=material;
                if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
                else if (h>1.5f) go.AddComponent<WorldHazardCollider>();
                return t;
            }
            void Label(string value,float x,float y,float z,float width,float height)
            {
                var canvas=new GameObject(value,typeof(RectTransform),typeof(Canvas)).GetComponent<Canvas>();
                canvas.renderMode=RenderMode.WorldSpace;
                canvas.transform.SetParent(parent,false);
                canvas.transform.localPosition=new Vector3(x,y,z);
                canvas.transform.localScale=Vector3.one*.004f;
                var rect=(RectTransform)canvas.transform;
                rect.sizeDelta=new Vector2(width,height)*250;
                var text=new GameObject("Lettering",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
                text.transform.SetParent(rect,false);
                text.rectTransform.sizeDelta=rect.sizeDelta;
                text.font=Resources.Load<Font>("Fonts/MiSans-Semibold");
                text.fontSize=Mathf.RoundToInt(height*175);
                text.text=value;
                text.alignment=TextAnchor.MiddleCenter;
                text.color=new Color(1,.94f,.75f);
                text.raycastTarget=false;
            }

            // +X runs along the street. The two short lanes meet the platform
            // beyond the gable walls, without cutting through the station.
            Box("Granite_Masonry",0,-.76f,.5f,33,1.46f,6,true);
            Box("PaverA",0,-.023f,0,33,.05f,4.4f,true);
            for (int i=-8;i<=8;i++)
                Box("StoneTrim",2*i,.009f,0,.025f,.008f,4.38f);
            foreach (int side in new[]{-1,1})
            {
                Box("PaverB",0,-.012f,side*2.83f,33,.08f,1.26f,true);
                Box("PaverB",11*side,-.18f,-6.98f,3.3f,.38f,7.27f,true);
                Box("Granite_Masonry",11*side,-.92f,-6.98f,3.25f,1.13f,7.27f);
                Box("StoneTrim",0,.028f,side*2.24f,33,.036f,.12f);
                for (int i=0;i<6;i++)
                    Box("PaverA",side*(16.75f+i*.5f),-.82f-i*.145f,0,.5f,1.65f,4.4f,true);
            }
            // Low parapets protect the raised walks, with the station exits open.
            foreach (int side in new[]{-1,1})
            {
                foreach(float dx in new[]{-1.61f,1.61f})
                {
                    Box("StoneTrim",11*side+dx,.34f,-6.17f,.15f,.68f,5.56f,true);
                    Box("TimberDark",11*side+dx,.71f,-6.17f,.18f,.08f,5.56f);
                }
                Box("Enamel_Blue",11*side,2.47f,-8.64f,3.3f,.48f,.09f);
                Label("站 前 街    /    检 修 实 训",11*side,2.47f,-8.71f,3.24f,.35f);
                foreach(float dx in new[]{-1.61f,1.61f})
                    Box("TimberDark",11*side+dx,1.4f,-8.64f,.09f,2.64f,.1f,true);
                Box("StoneTrim",side*14.54f,.32f,-3.37f,3.8f,.66f,.18f,true);
            }
            Box("StoneTrim",0,.32f,-3.37f,18.68f,.66f,.18f,true);
            Box("TimberDark",0,.68f,-3.37f,18.68f,.09f,.22f);
            foreach (int x in new[]{-14,-5,5,14})
            {
                Box("TimberDark",x,1.53f,-2.93f,.12f,3,.12f,true);
                Box("TimberDark",x,2.94f,-2.68f,.12f,.1f,.72f);
                Box("Lamp_Warm",x,2.68f,-2.42f,.29f,.43f,.29f);
                Box("TimberDark",x,2.43f,-2.42f,.35f,.065f,.35f);
                Box("Enamel_Blue",x,1.95f,-3.02f,1.3f,.39f,.08f);
                Label("雾峰站前街",x,1.95f,-3.07f,1.24f,.31f);
            }
            for (int i=-1;i<=1;i++)
            {
                bool room=i==1;
                string title=room ? "检 修 实 训 间" : i==0 ? "雾 峰 茶 铺" : "日 杂 铺";
                parent=Group(title,new Vector3(i*9,0,3.48f));
                string trim=room ? "PaintBlueDark" : i==0 ? "Timber_Warm" : "Brick_Masonry";
                Box("Granite_Masonry",0,-.71f,3.15f,8.2f,1.57f,6.62f,true);
                Box("ExtPlaster",0,1.78f,6.16f,8,3.46f,.22f,true);
                Box("TimberDark",0,3.41f,3,8.32f,.24f,6.8f,true);
                foreach (int s in new[]{-1,1})
                {
                    Box("ExtPlaster",3.9f*s,1.78f,3.06f,.2f,3.46f,6.2f,true);
                    Box("ExtPlaster",2.49f*s,1.73f,0,2.82f,3.36f,.18f,true);
                    Box("Brick_Masonry",2.5f*s,.45f,-.105f,2.8f,.76f,.12f);
                    Box("TimberDark",3.85f*s,1.61f,-.76f,.19f,3.18f,.19f,true);
                    Box(trim,1.1f*s,1.52f,-.09f,.16f,2.94f,.3f,true);
                    Box("ExtGlass",2.44f*s,1.72f,-.116f,2.14f,1.42f,.06f);
                    for (int j=-2;j<=2;j++)
                        Box("TimberDark",2.44f*s+j*.53f,1.72f,-.17f,.055f,1.52f,.08f);
                    foreach (float y in new[]{.99f,1.96f,2.45f})
                        Box("TimberDark",2.44f*s,y,-.17f,2.23f,.075f,.11f);
                    Box("Timber_Warm",2.44f*s,.94f,-.25f,2.39f,.08f,.4f);
                    Box("Lamp_Warm",1.32f*s,2.55f,-.5f,.22f,.37f,.22f);
                    Box(i==0?"Jiangnan_Tile":"Terracotta_Tile",0,4.02f,3+s*1.97f,8.67f,.2f,4.24f,true)
                        .localRotation=Quaternion.Euler(19*s,0,0);
                    for(int j=0;j<6;j++)
                        Box("Plaster_Wall",s*3.89f,3.53f+.2f*j,3,.22f,.22f,6-.95f*j);
                }
                Box("TimberDark",0,3.19f,-.76f,8.43f,.22f,.22f);
                Box("TimberDark",0,4.77f,3,8.78f,.18f,.22f);
                Box("Plaster_Wall",0,2.98f,0,2.1f,.94f,.22f,true);
                Box(trim,0,2.86f,-.9f,3.34f,.62f,.13f);
                Label(title,0,2.86f,-.98f,3.24f,.51f);
                if (!room)
                {
                    Box("TimberDark",0,1.31f,0,2.08f,2.51f,.2f,true);
                    for(int j=-4;j<=4;j++) Box("Timber_Warm",.22f*j,1.29f,-.12f,.195f,2.44f,.07f);
                    Box("StoneTrim",0,.14f,-.37f,2.4f,.21f,.46f,true);
                    for(int j=0;j<3;j++) Box("Bamboo_Basket",2+j*.47f,.32f,-.58f,.44f,.51f,.52f,true);
                }
            }
            parent=Group("Interior",new Vector3(9,.075f,3.48f));
            Box("Timber_Warm",0,.012f,3,7.59f,.024f,6,true);
            Box("PaintBlueDark",0,1.61f,6.015f,7.58f,3.18f,.06f);
            for(int j=0;j<21;j++)
                Box("White_Paint",-2.15f,j*.1f+.034f,5.965f,j%5==0?.39f:.19f,.013f,.02f);
            for(int i=1;i<=4;i++)
                Label((i*.5f).ToString("0.0")+" m",-2.64f,.034f+.5f*i,5.956f,.46f,.145f);
            Box("TimberDark",0,.13f,5.91f,7.5f,.2f,.09f);
            Box("TimberDark",0,2.99f,5.91f,7.5f,.09f,.09f);
            Box("Timber_Warm",2.48f,1.63f,5.89f,1.94f,1.37f,.11f);
            Box("Plaster_Wall",2.48f,1.63f,5.818f,1.84f,1.27f,.05f);
            Box("PaintBlueDark",2.48f,2.05f,5.767f,1.71f,.29f,.02f);
            Label("工 器 具 交 接",2.48f,2.05f,5.751f,1.65f,.21f);
            foreach(float xx in new[]{2.02f,2.49f,2.96f})
            {
                Box("White_Paint",xx,1.52f,5.755f,.39f,.56f,.019f);
                Box("Red_Signal",xx,1.79f,5.73f,.06f,.04f,.018f);
                for(int j=0;j<5;j++)
                    Box("PaintBlueDark",xx,1.65f-.067f*j,5.74f,.28f,.012f,.006f);
            }
            Label("雾峰地方铁路    /    检修实训",0,2.62f,5.95f,4,.35f);
            for(int j=0;j<24;j++)
            {
                float a=j*Mathf.PI/12;
                Box("White_Paint",1.24f*Mathf.Sin(a),.028f,3+1.24f*Mathf.Cos(a),.21f,.006f,.03f)
                    .localRotation=Quaternion.Euler(0,j*15,0);
            }
            Box("Timber_Warm",2.94f,.84f,4,.95f,.12f,3,true);
            foreach (float z in new[]{2.7f,5.3f}) Box("TimberDark",2.94f,.43f,z,.82f,.81f,.16f,true);
            Box("TimberDark",2.96f,.94f,3.55f,.31f,.07f,.41f);
            Box("Red_Signal",2.74f,.933f,3.54f,.02f,.02f,.32f);
            street.roomLights=new Light[2];
            for(int i=0;i<2;i++)
            {
                float x=i==0?-1.52f:1.52f;
                Box("Lamp_Warm",x,3.05f,2,.29f,.09f,2.5f);
                var light=new GameObject("Inspection Light").AddComponent<Light>();
                light.transform.SetParent(parent,false);
                light.transform.localPosition=new Vector3(x,2.6f,1.96f);
                light.type=LightType.Point;
                light.color=i==0 ? new Color(1,.92f,.8f) : new Color(.81f,.91f,1);
                light.range=5;
                light.intensity=2.2f;
                street.roomLights[i]=light;
            }
            var actor=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/Xingning.prefab"),parent);
            actor.transform.localPosition=new Vector3(0,.025f,3);
            actor.transform.localRotation=Quaternion.Euler(0,180,0);
            street.demonstrator=actor;
            actor.SetActive(false);
            if (!PrefabUtility.SaveAsPrefabAsset(root,Path)) throw new System.Exception("Street prefab save failed");
        }
        finally {Object.DestroyImmediate(root);}
    }
}
