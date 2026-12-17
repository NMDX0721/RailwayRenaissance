using UnityEngine;
using UnityEngine.SceneManagement;

namespace RailwayRenaissance.World
{
    public sealed class WufengStationStreet : MonoBehaviour
    {
        public GameObject demonstrator;
        public Light[] roomLights;
        Camera viewer;
        public static void Install(Scene scene)
        {
            if (scene.name!="WufengCorridor_V1") return;
            Transform station = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.GetComponent<WufengStationStreet>()) return;
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name=="Wufeng_Station_Building") station=t;
            }
            if (!station) return;
            var street = Resources.Load<GameObject>("World/WufengStationStreet");
            if (!street) { Debug.LogError("Missing WufengStationStreet prefab"); return; }
            // Along the platform towards increasing chainage, then away from the rails.
            var go = Instantiate(street,station.position+station.right*7.15f,
                Quaternion.LookRotation(station.right,Vector3.up));
            SceneManager.MoveGameObjectToScene(go,scene);
        }

        // Cut only the hillside under this block, on a runtime terrain copy.
        public void Grade(CorridorTerrainStreamer streamer)
        {
            var center=transform.position;
            foreach (var tile in streamer.Tiles)
            {
                var terrain=tile.terrain;
                if (!terrain) continue;
                var data=terrain.terrainData;
                var origin=terrain.transform.position;
                var size=data.size;
                if(center.z+24<origin.z || center.z-24>origin.z+size.z ||
                   center.x+17<origin.x || center.x-7>origin.x+size.x) continue;
                var clone=Instantiate(data);
                ground.Add((terrain,data,clone));
                int n=data.heightmapResolution;
                var h=data.GetHeights(0,0,n,n);
                for(int z=0;z<n;z++)
                {
                    float along=Mathf.Abs(origin.z+z*size.z/(n-1)-center.z);
                    if (along>24) continue;
                    for(int x=0;x<n;x++)
                    {
                        float lateral=origin.x+x*size.x/(n-1)-center.x;
                        float margin=Mathf.Max(along-17,Mathf.Abs(lateral-4.8f)-6.9f);
                        float cut=Mathf.Clamp01((center.y-origin.y-.22f)/size.y);
                        h[z,x]=Mathf.Lerp(h[z,x],Mathf.Min(h[z,x],cut),1-Mathf.SmoothStep(0,1,margin/5));
                    }
                }
                clone.SetHeights(0,0,h);
                terrain.terrainData=clone;
                if (terrain.TryGetComponent<TerrainCollider>(out var col)) col.terrainData=clone;
            }
        }
        readonly System.Collections.Generic.List<(Terrain tile,TerrainData original,TerrainData graded)> ground=new();
        void OnDestroy()
        {
            foreach(var entry in ground)
            {
                if(entry.tile && entry.tile.terrainData==entry.graded)
                {
                    entry.tile.terrainData=entry.original;
                    if(entry.tile.TryGetComponent<TerrainCollider>(out var col)) col.terrainData=entry.original;
                }
                if(entry.graded) Destroy(entry.graded);
            }
        }

        void LateUpdate()
        {
            if (!viewer || !viewer.isActiveAndEnabled) viewer=Camera.main;
            if (!viewer || !demonstrator) return;
            float distance = (viewer.transform.position-demonstrator.transform.position).sqrMagnitude;
            bool nearby = distance < (demonstrator.activeSelf ? 1600f : 1225f);
            if (nearby!=demonstrator.activeSelf) demonstrator.SetActive(nearby);
            foreach (var lamp in roomLights) lamp.enabled = nearby;
        }
    }
}
