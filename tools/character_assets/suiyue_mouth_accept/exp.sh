#!/bin/bash
# usage: exp.sh tag UL_UP LL_DN UL_BUL  -> builds, installs, renders front(green)/up/90(purple) sheets
cd "/d/Unity Project/RailwayRenaissance"; W=Library/SuiyueWork; B="C:/Program Files/Blender Foundation/Blender 5.2/blender.exe"
export UL_UP=$2 LL_DN=$3 UL_BUL=$4 SM_BND=${5:-2.5} A_CURL=${6:-0} A_CURL_KEYS=${7:-Mouth_A}
bash $W/build.sh $1 2>&1 | grep installed
M=RailwayRenaissance.Characters.EditorTools.SuiyueMouthEyeCloseup.Run
for v in "${1}u 0 -25 green" "${1}f 0 0 green" "${1}s 90 0 purple"; do set -- $v; for t in 1 2 3; do bash $W/ub2.sh $M cu_$1.log -cuTag z$1 -cuView mouth -cuYaw $2 -cuPitch $3 -cuNoHair 1 -cuBg $4 -cuPoses rest,A@25,A@50,A@75,A,O >/dev/null 2>&1; [ -f Library/SuiyueCloseup/z$1mouth_O.png ] && break; sleep 20; done; python $W/sheet.py z$1 $W/z$1_sheet.png rest,A_25,A_50,A_75,A,O; done
