import json
L=json.load(open("tools/SuiyueHairV2/e12h2b/leaks.json"))
states=sorted({k.split("|")[1] for k in L}); V=["F2","B1","B20","B24r","B24","F2nb","B1nb","B20nb","B24nb"]; Y=[0,45,60,75,85,-45,-50,-55,-60,-65,-70,-75]
for box in ("old","wide"):
    for i,n in enumerate(("m1 enclosed","m2 outline","m3 backface")):
        print(box,n,"sum", {v:round(sum(L[k][box][i] for k in L if k.startswith(v+"|")),1) for v in V})
        print(box,n,"max", {v:max(L[k][box][i] for k in L if k.startswith(v+"|")) for v in V})
for s in ("W0_B0","W0_B25","W0_B50","W0_B75","W85_B0"):
    for i,n in ((2,"m3"),(1,"m2")):
        print(s,n)
        for v in ("F2","B1","B20","B24r","B24"): print("   ",v.ljust(5)," ".join(f"{y}:{L[f'{v}|{s}|{y}']['wide'][i]}" for y in Y))
worse=sorted(((L[k]['wide'][2]-L['B1'+k[3:]]['wide'][2],k) for k in L if k.startswith('B24|')),reverse=True)[:8]
print("B24 worse than B1 (m3 wide)",[(round(d,2),k) for d,k in worse],"n>0.1:",sum(1 for k in L if k.startswith('B24|') and L[k]['wide'][2]-L['B1'+k[3:]]['wide'][2]>0.1))
worse=sorted(((L[k]['wide'][1]-L['B1'+k[3:]]['wide'][1],k) for k in L if k.startswith('B24|')),reverse=True)[:5]
print("B24 worse than B1 (m2 wide)",[(round(d,2),k) for d,k in worse])

E=json.load(open("tools/SuiyueHairV2/e12h2b/eye.json")); G=json.load(open("tools/SuiyueHairV2/e12h2b/geometry.json"))
print("\n==== eye metrics (wide box) m4 under / m5 extra")
for v in ("F2","B1","B20","B24"):
    K=[k for k in E if k.startswith(v+"|")]
    print(v,"under sum",round(sum(E[k]["wide"]["under"] for k in K),1),"max",max(E[k]["wide"]["under"] for k in K),"| extra sum",round(sum(E[k]["wide"]["extra"] for k in K),1),"max",max(E[k]["wide"]["extra"] for k in K),max(K,key=lambda k:E[k]["wide"]["extra"]))
    F=[E[k]["front_all"] for k in K if k.endswith("|0")]
    print("    front: lost max",max(f["lost"] for f in F),"white max",max(f["white_lost"] for f in F),"depth",max(f["depth"] for f in F), " open W0_B0:",E[f"{v}|W0_B0|0"]["front_all"])
    print("    under W0_B0 by yaw",{y:E[f"{v}|W0_B0|{y}"]["wide"]["under"] for y in (0,45,75,-45,-60,-70)})
    print("    extra W0_B0 by yaw",{y:E[f"{v}|W0_B0|{y}"]["wide"]["extra"] for y in (0,45,75,-45,-60,-70)})
    print("    front white_lost per state", {k.split('|')[0]:E[k]['front_all']['white_lost'] for k in K if k.endswith('|0') and E[k]['front_all']['white_lost']>0.5})
print("\n==== geometry")
for v in G:
    S=[s for s in G[v] if s!="seam"]
    for s in ("W0_B0","W0_B50","W0_B75","W0_B85","W0_B90","W0_B95","W0_B100","W100_B0","W100_B50"):
        r=G[v][s]; print(v.ljust(5),s.ljust(9),"rot",r["rotated"],"fold",r["folded"],"coll",r["collapsed"],"sliv",r["rest_slivers"],"cross",sum(r["cross"].values()),r["cross"],"deep",sum(r["deep"].values()),r["deep"],"stretch",r["max_stretch"],"area",r["area"])
    for key in ("rotated","folded","collapsed"):
        print(v,"max",key,max(G[v][s][key] for s in S))
    se=G[v]["seam"]; print(v,"seam verts",se["wall_vertices"],"exact",se["exact_at_rest"],"front gap max",max(se["front_gap"].values()),"back gap", {s:se["back_gap"][s] for s in ("W0_B0","W0_B50","W0_B75","W0_B100","W100_B0")})
