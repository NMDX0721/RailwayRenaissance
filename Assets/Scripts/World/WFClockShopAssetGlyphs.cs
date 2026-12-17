using System.Collections.Generic;
using UnityEngine;

namespace RailwayRenaissance.World {
 [ExecuteAlways,DisallowMultipleComponent]
 public sealed class WFClockShopAssetGlyphs : MonoBehaviour {
   public Shader DepthShader;
   readonly Dictionary<Font,Material> live=new Dictionary<Font,Material>();
   readonly List<(MeshRenderer renderer,Font font,Material former)> labels=new List<(MeshRenderer,Font,Material)>();
   void OnEnable(){
     if(!DepthShader || labels.Count!=0)return;
     foreach(var t in GetComponentsInChildren<TextMesh>(true)){
       if(!t.font || !t.TryGetComponent(out MeshRenderer r))continue;
       t.font.RequestCharactersInTexture(t.text,t.fontSize,t.fontStyle);
       if(!live.ContainsKey(t.font))live[t.font]=new Material(DepthShader){hideFlags=HideFlags.HideAndDontSave};
       labels.Add((r,t.font,r.sharedMaterial));r.sharedMaterial=live[t.font];
     }
     foreach(var f in live.Keys)Refresh(f);
     Font.textureRebuilt+=Refresh;
   }
   void Refresh(Font f){if(f&&live.TryGetValue(f,out var m))m.mainTexture=f.material.mainTexture;}
   void OnDisable(){
      Font.textureRebuilt-=Refresh;
      foreach(var row in labels)if(row.renderer)row.renderer.sharedMaterial=row.former;
      foreach(var m in live.Values)if(m){if(Application.isPlaying)Destroy(m);else DestroyImmediate(m);}
      live.Clear();labels.Clear();
   }
 }
}
