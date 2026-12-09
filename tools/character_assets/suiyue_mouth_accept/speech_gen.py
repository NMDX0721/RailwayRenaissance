"""speech_gen.py <mora_seconds> <fps> -> prints '<pose list for -cuPoses>' and '<file pose names>' (R6 continuous Japanese test:
こんにちは、はじめまして with blink and a growing smile). Vowel bumps overlap (coarticulation); N / pause close the mouth."""
import sys, math
mora = float(sys.argv[1]); fps = float(sys.argv[2])
seq = ["O","N","I","I","A","_","A","I","E","A","I","E"]          # ko n ni chi wa , ha ji me ma shi te
t0 = .15
centers = [t0 + i * mora for i in range(len(seq))]
dur = centers[-1] + 1.0 * mora + .2
sig = .62 * mora
frames = []
n = int(dur * fps)
for f in range(n + 1):
    t = f / fps
    w = {"A":0,"I":0,"U":0,"E":0,"O":0}
    for c, v in zip(centers, seq):
        if v in w: w[v] += .92 * math.exp(-((t - c) / sig) ** 2)
    tot = sum(w.values())
    if tot > .95:
        for k in w: w[k] *= .95 / tot
    sm = 26 * min(max((t - .8) / .8, 0), 1)
    bl = 100 * math.exp(-((t - .95 * dur / 1.6) / (.06 + .02)) ** 2)
    toks = [f"{k}@{round(v*100)}" for k, v in w.items() if v * 100 >= 3]
    if sm >= 3: toks.append(f"Smile@{round(sm)}")
    if bl >= 8: toks.append(f"Blink@{round(bl)}")
    if not toks: toks = ["A@0"]
    frames.append("+".join(toks))
print(",".join(frames))
