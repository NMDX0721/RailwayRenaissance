import sys,json; sys.path.insert(0,'.')
from common import *; from diag import diagnose
body,hair=load(); R,loops=diagnose(hair,body,"original FBX Suiyue_Hair"); print("DIAG",json.dumps(R)); json.dump(R,open("diag_orig.json","w"),indent=1)
