"""Stage 1 proportions: rounder pear belly, narrower shoulders, thinner arms. Vertices only, symmetric."""
import numpy as np
def smooth(x,a,b):
    t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
# All lengths in source units (model is 1.7 tall, feet at y=0, faces +z).
C=np.array([0.0,0.47,0.04]); R=np.array([0.57,0.50,0.47]); ALPHA=0.55
ARM_THIN=0.72; HAND_THIN=0.88
def seg_dist(P,a,b):
    ab=b-a; t=np.clip(((P-a)@ab)/(ab@ab),0,1); Cp=a+t[:,None]*ab
    return np.linalg.norm(P-Cp,axis=1),Cp
def torso_field(P):
    q=(P-C)/R; r=np.linalg.norm(q,axis=1)+1e-9
    target=C+(q/r[:,None])*R           # point on the ellipsoid along the same direction
    y=P[:,1]
    mask=smooth(y,0.08,0.24)*(1-smooth(y,0.86,0.97))
    # leave the legs below the shorts line alone at the sides of the feet
    return (target-P)*(ALPHA*mask)[:,None]
def apply(V,W,names,clus,F=None):
    j=names.index; bp=lambda n: clus[n]['link'][:3,3]
    arm=np.zeros(len(V)); handw=np.zeros(len(V)); axisC=V.copy(); axisD=np.full(len(V),9.)
    Da=np.zeros_like(V)
    for side in ('Left','Right'):
        A,Fo,Hd=bp(f'mixamorig:{side}Arm'),bp(f'mixamorig:{side}ForeArm'),bp(f'mixamorig:{side}Hand')
        tip=Hd+(Hd-Fo)*0.6
        w=W[:,j(f'mixamorig:{side}Arm')]+W[:,j(f'mixamorig:{side}ForeArm')]+W[:,j(f'mixamorig:{side}Hand')]
        dmin=np.full(len(V),9.)
        for a,b in ((A,Fo),(Fo,Hd),(Hd,tip)):
            d,Cp=seg_dist(V,a,b); better=d<axisD
            axisD=np.where(better,d,axisD); axisC[better]=Cp[better]; dmin=np.minimum(dmin,d)
        prox=1-smooth(dmin,0.13,0.2)       # the tail shares LeftArm weights but is far from the arm
        a_i=np.clip(w,0,1)*prox
        shift=torso_field(A[None])[0]*0.9; shift[1]=0
        Da[a_i>arm]=shift
        arm=np.maximum(arm,a_i)
        handw=np.maximum(handw,W[:,j(f'mixamorig:{side}Hand')]*prox)
    thin=np.where(handw>0.5,HAND_THIN,ARM_THIN)
    Da+=(axisC+(V-axisC)*thin[:,None])-V
    Dt=torso_field(V)
    # free part of the tail (Meshy skinned it to LeftArm): move it rigidly with its root so it stays attached
    tail=(W[:,j('mixamorig:LeftArm')]>0.3)&(arm<0.2)
    if F is not None and tail.any():
        e=np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]])
        root=np.zeros(len(V),bool)
        cross=tail[e[:,0]]!=tail[e[:,1]]
        root[e[cross].ravel()]=True; root&=tail
        Dt[tail]=Dt[root].mean(0) if root.any() else 0
    D=arm[:,None]*Da+(1-arm[:,None])*Dt
    D[:,0]=np.where(np.abs(V[:,0])<1e-9,0,D[:,0])
    return V+D, dict(arm=arm)
