"""Draws the landscape behind the app window: python eng/look/landscape.py <out.png>. Needs numpy, scipy and pillow."""
import sys

import numpy as np
from PIL import Image
from scipy import ndimage as nd
W,H=2560,1664; HOR=int(H*.515)
N=1536
def noise(n,cells,seed):
    r=np.random.default_rng(seed); g=r.normal(0,1,(cells+3,cells+3))
    c=np.linspace(0,cells,n,endpoint=False)+1
    return nd.map_coordinates(g,np.meshgrid(c,c,indexing='ij'),order=3)
def fbm(cells,octs,seed,ridge=False,gain=.5):
    out=np.zeros((N,N)); a=1; w=1
    for o in range(octs):
        n=noise(N,cells*2**o,seed+o)*.55
        if ridge: n=(1-np.abs(n))**2; n=n*w; w=np.clip(n*1.6,0,1)
        out+=a*n; a*=gain
    return out
SEED, CELLS, HEIGHT = 21, 9, .085
r=fbm(CELLS,8,SEED,True,.56); r=(r-r.min())/(r.max()-r.min())
z,x=np.mgrid[0:N,0:N]/N           # z: depth 0 near..1 far
def bump(cx,cz,sx,sz,p=1.0): return np.exp(-(np.abs((x-cx)/sx)**2+np.abs((z-cz)/sz)**2)**p)
env=1.0*bump(.415,.36,.085,.13)+.62*bump(.53,.42,.09,.13)+.40*bump(.285,.50,.085,.12)+.55*bump(.72,.62,.12,.12)+.50*bump(.10,.66,.13,.14)+.42*bump(.92,.74,.13,.12)+.4*bump(.5,.9,.5,.09)
h=env*(.10+1.25*r)-.05
rx=np.minimum(x,1-x); h=h*np.clip(rx/.04+.3,0,1)
# camera: x world 0..1, eye at (0.5,-0.02), low
cam=.022; F=1.05
hz=np.gradient(h*1.0,1/N,axis=0); hx=np.gradient(h,1/N,axis=1)
nrm=np.sqrt(hx**2+hz**2+1.0)
L=np.array([-.62,.62,-.48]); L/=np.linalg.norm(L)
lam=(-hx*L[0]+1.0*L[1]-hz*L[2])/nrm
lam=np.clip(lam,0,1)
occl=np.clip((h-nd.gaussian_filter(h,14))*9+.5,0,1)
shade=np.clip(.10+.72*lam+.34*(occl-.5),0,1)
ss=1; w=W*ss; hh=HOR
yb=np.full(w,hh,float); img=np.zeros((hh,w)); dep=np.full((hh,w),9.); alt=np.zeros((hh,w))
cols=np.arange(w); u=(cols/w-.5)/F
rows=np.arange(hh)[:,None]
zs=.10*(1.0/.10)**(np.linspace(0,1,1500))
for zz in zs:
    xw=.5+u*zz*1.55; k=(xw>=0)&(xw<.999)
    if zz>=.999: break
    c=[np.full(w,zz*N),np.clip(xw,0,.999)*N]
    hv=nd.map_coordinates(h,c,order=1); sv=nd.map_coordinates(shade,c,order=1)
    y=hh-(np.maximum(hv,0))/(zz)*W*HEIGHT
    y=np.where(hv>0,y,hh)
    top=np.clip(np.ceil(y),0,hh).astype(int); bot=yb.astype(int)
    m=np.nonzero(top<bot)[0]
    if len(m):
        ml=(bot-top)[m]
        cc=np.repeat(m,ml); rr=np.concatenate([np.arange(a,b) for a,b in zip(top[m],bot[m])])
        img[rr,cc]=sv[cc]; dep[rr,cc]=zz; alt[rr,cc]=(hh-rr)
        yb[m]=top[m]
hexc=lambda c:np.array([int(c[i:i+2],16) for i in(1,3,5)],float)
yy=(np.arange(hh)/hh)[:,None,None]; xx=(cols/w)[None,:,None]
sky_l=hexc('#BFD6D8'); sky_m=hexc('#E3E9E9'); sky_r=hexc('#F0DDD0')
sky=sky_l*(1-xx)+sky_r*xx; sky=sky*(1-yy*.75)+(sky_m*(1-xx*.5)+hexc('#F5E6DB')*xx*.5)*(yy*.75)
cl=nd.zoom(noise(256,5,99)[:120],(hh/120,w/256),order=1)[:hh,:w]
cl2=nd.zoom(noise(512,14,31)[:150],(hh/150,w/512),order=1)[:hh,:w]
cloud=np.clip((cl*.6+cl2*.25)*.5+.2,0,1)[...,None]
sky=sky+(np.array([255,253,250.])-sky)*cloud*.55
rock=hexc('#1C2B33')*(1-img[...,None])+hexc('#A9B7BC')*img[...,None]
fog=1-np.exp(-np.clip(dep-.20,0,9)*2.5)
low=np.exp(-alt/(H*.030))*.80
f=np.clip(1-(1-fog)*(1-low),0,1)[...,None]
air=sky*.55+hexc('#CBD8DB')*.45
land=rock*(1-f)+air*f
top=np.where(dep[...,None]<9,land,sky)
top=top.astype(np.float32)
# water
wh=H-HOR; ry=np.arange(wh)
persp=(ry/wh)
wob=nd.zoom(np.random.default_rng(5).normal(0,1,(wh//3+2,w//90+2)),(3,90),order=1)[:wh,:w]
wob=nd.gaussian_filter(wob,(1.0,20)); wob/=wob.std()
amp=(1+persp*9)[:,None]
sy=np.clip(hh-1-(ry[:,None]*1.0)+wob*amp,0,hh-1)
sx=np.clip(cols[None,:]+wob*amp*.35,0,w-1)
wat=np.stack([nd.map_coordinates(top[...,c],[sy,sx],order=1) for c in range(3)],-1)
wat=wat*(1-.16-.10*persp[:,None,None])+hexc('#8FA6AE')*(.16+.10*persp[:,None,None])
bl=np.stack([nd.gaussian_filter(wat[...,c],(5,2)) for c in range(3)],-1); wat=wat*(1-persp[:,None,None])+bl*persp[:,None,None]
out=np.concatenate([top,wat],0)
sh=np.exp(-((np.arange(H)-HOR)/(H*.006))**2)[:,None,None]
out=out*(1-sh*.55)+hexc('#E9EEEE')*sh*.55
out+=np.random.default_rng(1).normal(0,1.1,(H,W,1))
Image.fromarray(np.clip(out,0,255).astype('uint8')).save(sys.argv[1])
