using UnityEditor; using UnityEngine; using System.Linq; using System.IO;
namespace RailwayRenaissance.Characters.EditorTools {
public static class SuiyuePreview1Diag {
  public static void Run() {
    var sb = new System.Text.StringBuilder();
    foreach (var path in new[]{"Assets/Prefabs/Characters/Suiyue_Base.prefab","Assets/Prefabs/Characters/Preview/Suiyue_R8_Preview1.prefab"}) {
      var go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
      var b=go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s=>s.name=="Suiyue_Body"); var m=b.sharedMesh;
      sb.AppendLine(path+" lossyScale body="+b.transform.lossyScale+" bounds="+m.bounds.size+" readable="+m.isReadable);
      int i=m.GetBlendShapeIndex("Mouth_A"); sb.AppendLine(" frames="+m.GetBlendShapeFrameCount(i)+" weight0="+m.GetBlendShapeFrameWeight(i,0));
      var dv=new Vector3[m.vertexCount]; m.GetBlendShapeFrameVertices(i,0,dv,null,null);
      float mx=0; foreach(var d in dv) mx=Mathf.Max(mx,d.magnitude); sb.AppendLine(" max delta (mesh units)="+mx);
      for (int w=0; w<=100; w+=50){ for(int k=0;k<m.blendShapeCount;k++) b.SetBlendShapeWeight(k,0); b.SetBlendShapeWeight(i,w); var bm=new Mesh(); b.BakeMesh(bm); var v=bm.vertices; var ymin=v.Min(p=>p.y); sb.AppendLine(" w="+w+" baked vert[100000]="+v[100000]+" count="+v.Length); }
      var fc=go.GetComponent<SuiyueFaceController>(); sb.AppendLine(" faceController enabled="+fc.enabled);
      Object.DestroyImmediate(go);
    }
    File.WriteAllText("Library/SuiyuePreview1/diag.txt", sb.ToString()); EditorApplication.Exit(0);
  }
}}
