# EarLab E0.3 - left-side (x>0, Blink_L) temple tail attenuation, experiment only
Baseline: Library/HairV2/E02B/Suiyue_E02B.blend (12 keys already free of the shared lip offset); FBX sha256 a2a0fcef...93554b1 only read.
Method (v231_temple.py, env DK=6 mm protected distance from the eye box, LD=10 mm ramp): seeds = 23 tail verts (x>0.06, >12 mm from eye box, moving >0.3 mm) -> w=0;
w ramps to 1 along the real mesh graph (welded positions), protected core forced to 1, 8 smoothing iterations on the transition only.
Blink_L := B + w*dL ; Blink := Blink - (1-w)*dL (keeps Blink = L + R). Only 54 verts actually change (max 9.55 mm). Right side not touched.
Not solved: legit lower-lid sheet stretching (thin faces at 100% ~ unchanged), a soft crease remains where the moving sheet meets the now-static tail.
