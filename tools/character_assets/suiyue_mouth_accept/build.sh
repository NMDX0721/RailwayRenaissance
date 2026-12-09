#!/bin/bash
# build.sh <tag>: rebuild FBX, paint textures, install into Assets
cd "D:/Unity Project/RailwayRenaissance"; T=$1; D=Assets/Models/Characters/Suiyue; W=Library/SuiyueWork
"C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup -P tools/character_assets/rebuild_suiyue_mouth.py -- $W/base_8280768d7.fbx $W/Suiyue_Meshy_Base_$T.fbx 2>&1 | grep -E "Warning|Error|Trace|PUSH|JAW|CLAMP|FINAL|HIDDEN|escaping|FLIPPED|SMOOTHED|SNAPPED|PHILTRUM|REFINED|FOLD"
git show 6f8d09140:$D/Textures/Suiyue_Meshy_Body_Albedo.png > $W/albedo_$T.png; git show 6f8d09140:$D/Textures/Suiyue_Meshy_Body_Normal.png > $W/normal_$T.png
python tools/character_assets/paint_suiyue_mouth_interior_patch.py $W/albedo_$T.png $W/normal_$T.png && python tools/character_assets/paint_suiyue_lip_patch.py $W/albedo_$T.png $W/normal_$T.png $W/Suiyue_Meshy_Base_$T.fbx.lippatch.npz && cp $W/Suiyue_Meshy_Base_$T.fbx $D/Suiyue_Meshy_Base.fbx && cp $W/albedo_$T.png $D/Textures/Suiyue_Meshy_Body_Albedo.png && cp $W/normal_$T.png $D/Textures/Suiyue_Meshy_Body_Normal.png && echo installed
