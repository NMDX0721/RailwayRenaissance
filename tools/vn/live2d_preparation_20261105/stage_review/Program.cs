using System;
using System.IO;
using System.Text.Json;
class Program {
 static int checkedCases;
 static void Check(bool ok,string label) { if(!ok)throw new Exception(label); checkedCases++; }
 static void Main(string[] args) {
  var script=JsonSerializer.Deserialize<ScriptData>(File.ReadAllText(args[0]),new JsonSerializerOptions{IncludeFields=true});
  int setupScene=-1, setupLine=-1, count=0;
  for(int s=0;s<script.scenes.Length;s++)for(int d=0;d<script.scenes[s].d.Length;d++) {
   var e=script.scenes[s].d[d];if(e.t=="special"&&e.text=="TABLET_SETUP") {setupScene=s;setupLine=d;count++;Check(string.IsNullOrEmpty(e.condition),"Setup must be unconditional for this stage policy");}
  }
  Check(count==1,"One setup transition required");
  for(int s=0;s<script.scenes.Length;s++)for(int d=0;d<script.scenes[s].d.Length;d++) {
   bool expected=s>setupScene||(s==setupScene&&d>setupLine);
   Check(VNPortraitStoryStage.SuiyueHasTablet(script,s,d)==expected,"Playback cursor "+s+"/"+d);
  }
  Check(VNPortraitStoryStage.SuiyueHasTablet(script,setupScene,setupLine+1),"After setup");
  Check(!VNPortraitStoryStage.SuiyueHasTablet(script,0,0),"Backward seek before setup");
  Check(!VNPortraitStoryStage.SuiyueHasTablet(script,setupScene,setupLine),"Setup overlay remains before prop transition");
  Check(VNPortraitStoryStage.SuiyueHasTablet(script,setupScene,setupLine+1),"Forward seek again");
  Check(!VNPortraitStoryStage.SuiyueHasTablet(new ScriptData{id="prologue_01_news"},0,0),"Chapter 01");
  Check(VNPortraitStoryStage.SuiyueHasTablet(new ScriptData{id="prologue_03_journey"},0,0),"Chapter 03");
  Check(VNPortraitStoryStage.SuiyueHasTablet(new ScriptData{id="post_001_first_sand"},0,0),"Post prologue");
  Check(!VNPortraitStoryStage.SuiyueHasTablet(script,-1,0),"Invalid negative chapter02 cursor");
  Console.WriteLine("VN_PORTRAIT_STAGE_OK checks="+checkedCases+" actual_source_all_ch02_cursors_and_backward_forward_seek");
 }
}