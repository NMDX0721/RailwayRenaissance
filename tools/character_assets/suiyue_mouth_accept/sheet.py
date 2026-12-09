import sys
from PIL import Image, ImageDraw
tag, out = sys.argv[1], sys.argv[2]; poses = sys.argv[3].split(",") if len(sys.argv) > 3 else ["rest","A","I","U","E","O","smile"]
d = "Library/SuiyueCloseup/"; ims = [Image.open(f"{d}{tag}mouth_{p}.png").crop((150, 100, 750, 500)) for p in poses]
W = Image.new("RGB", (600 * 4, 400 * ((len(ims) + 3) // 4)), "white")
for i, (p, im) in enumerate(zip(poses, ims)):
    W.paste(im, ((i % 4) * 600, (i // 4) * 400)); ImageDraw.Draw(W).text(((i % 4) * 600 + 8, (i // 4) * 400 + 6), f"{tag} {p}", fill=(0, 0, 0))
W.save(out)
