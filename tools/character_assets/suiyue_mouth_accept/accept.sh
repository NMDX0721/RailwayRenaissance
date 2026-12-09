#!/bin/bash
cd "D:/Unity Project/RailwayRenaissance"
W=Library/SuiyueWork; M=RailwayRenaissance.Characters.EditorTools.SuiyueMouthEyeCloseup.Run; T=${T:-v}
step(){ f=$1; shift; rm -f Library/SuiyueCloseup/$f
  for t in 1 2 3; do bash $W/ub2.sh $M "$@" >/dev/null 2>&1; [ -f Library/SuiyueCloseup/$f ] && return 0; sleep 20; done; echo FAIL $f; }
P=rest,A,I,U,E,O,smile
for v in "0 0" "45 0" "90 0" "0 -25"; do set -- $v; n=${T}n$1p${2#-}
  step ${n}mouth_smile.png cu_$n.log -cuTag $n -cuView mouth -cuYaw $1 -cuPitch $2 -cuNoHair 1 -cuPoses $P
  n=${T}c$1p${2#-}; step ${n}mouth_smile.png cu_$n.log -cuTag $n -cuView mouth -cuYaw $1 -cuPitch $2 -cuNoHair 1 -cuMat clay -cuPoses $P
done
for bg in green purple; do for y in 45 90; do n=${T}$bg$y
  step ${n}mouth_smile.png cu_$n.log -cuTag $n -cuView mouth -cuYaw $y -cuNoHair 1 -cuBg $bg -cuPoses $P; done; done
for y in 0 90; do n=${T}seq$y; step ${n}mouth_A_100.png cu_$n.log -cuTag $n -cuView mouth -cuYaw $y -cuNoHair 1 -cuPoses rest,A@25,A@50,A@75,A@100,O@50,O@100; done
echo DONE
