from pathlib import Path
import numpy as np
from PIL import Image,ImageDraw,ImageFilter
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'Assets/Resources/IslandLifeUI/Parchment'
OUT.mkdir(parents=True,exist_ok=True)
rng=np.random.default_rng(85129)
W,H=900,1200

def field(w,h,gw,gh):
    data=rng.random((gh,gw)).astype(np.float32)
    im=Image.fromarray(data,mode='F').resize((w,h),Image.Resampling.BICUBIC)
    return np.asarray(im,dtype=np.float32)-.5

y,x=np.mgrid[0:H,0:W].astype(np.float32)
noise=field(W,H,8,11)*.55+field(W,H,23,31)*.28+field(W,H,62,81)*.12+field(W,H,173,215)*.05
fine=rng.standard_normal((H,W)).astype(np.float32)

def jagged(n,padding):
    t=np.arange(n,dtype=np.float32)
    coarse=np.interp(t,np.linspace(0,n-1,n//22),rng.uniform(-1,1,n//22))
    mid=np.interp(t,np.linspace(0,n-1,n//5),rng.uniform(-1,1,n//5))
    v=padding+coarse*5.5+mid*2+rng.uniform(-.6,.6,n)
    for _ in range(n//115):
        at=rng.integers(15,n-15); width=rng.uniform(2,5); depth=rng.uniform(3,10)
        v+=depth*np.exp(-((t-at)/width)**2)
    return v
left=jagged(H,25);right=W-1-jagged(H,25)
top=jagged(W,26);bottom=H-1-jagged(W,26)
d=np.minimum.reduce([x-left[:,None],right[:,None]-x,y-top[None,:],bottom[None,:]-y])
alpha=np.clip((d+.35)*255,0,255).astype(np.uint8)
edge=np.exp(-np.maximum(d,0)/23)
burn=np.exp(-np.maximum(d,0)/2.4)
old=np.exp(-np.maximum(d,0)/72)
base=np.empty((H,W,3),np.float32);base[:]=(241,220,181)
base+=noise[:,:,None]*np.array([23,27,29],dtype=np.float32)
base+=fine[:,:,None]*.52
base-=old[:,:,None]*np.array([7,12,18])
base-=edge[:,:,None]*np.array([30,43,52])*(.88+noise[:,:,None]*.65)
base-=burn[:,:,None]*np.array([66,73,71])
# Very soft irregular oxidised stains, kept outside the center text area.
for _ in range(35):
    sx=rng.choice([rng.uniform(30,150),rng.uniform(W-150,W-30)]);sy=rng.uniform(35,H-35)
    rx,ry=rng.uniform(9,38),rng.uniform(14,53)
    stain=np.exp(-((x-sx)/rx)**2-((y-sy)/ry)**2)*rng.uniform(.5,2.5)
    base-=stain[:,:,None]*np.array([1,1.4,1.8])
# Tiny paper fibers and quiet creases, intentionally low contrast for readable UI copy.
img=Image.fromarray(np.uint8(np.clip(base,0,255)),'RGB')
crease=Image.new('RGBA',(W,H));draw=ImageDraw.Draw(crease)
for _ in range(75):
    cx,cy=rng.uniform(20,W-20),rng.uniform(20,H-20)
    length=rng.uniform(15,120);angle=rng.uniform(0,np.pi*2)
    points=[]
    for t in np.linspace(-.5,.5,7):points.append((cx+np.cos(angle)*length*t+rng.normal(0,1.8),cy+np.sin(angle)*length*t+rng.normal(0,1.8)))
    opacity=int(rng.uniform(3,9))
    draw.line(points,fill=(126,88,47,opacity),width=1)
    draw.line([(px+1,py+1) for px,py in points],fill=(255,246,220,opacity+1),width=1)
crease=crease.filter(ImageFilter.GaussianBlur(.45))
img=Image.alpha_composite(img.convert('RGBA'),crease)
# Fine fibers are distributed across the actual sheet, rather than a tiled repeating pattern.
draw=ImageDraw.Draw(img)
for _ in range(8000):
    fx,fy=rng.integers(28,W-28),rng.integers(28,H-28)
    length=rng.uniform(1,5)
    col=(int(rng.uniform(202,229)),int(rng.uniform(180,207)),int(rng.uniform(136,166)),255)
    if rng.random()<.19:draw.line([(int(fx),int(fy)),(int(fx+length),int(fy+.6))],fill=col,width=1)
img.putalpha(Image.fromarray(alpha,'L'))
img.save(OUT/'Paper.png',optimize=True)
# Hand-cut vermilion wax seal, original artwork. Parent can leave it unused if ribbon is sufficient.
S=256; yy,xx=np.mgrid[0:S,0:S].astype(np.float32);dx=(xx-127.5)/112;dy=(yy-127.5)/112
r=np.sqrt(dx*dx+dy*dy);angle=np.arctan2(dy,dx)
edgeR=.88+.017*np.sin(angle*9+.3)+.013*np.sin(angle*17)+.011*np.cos(angle*23)
dist=edgeR-r
seal=np.zeros((S,S,4),np.uint8)
light=np.clip(.64+.20*(-dx*.5-dy*.8)+.045*np.sin(r*42),0,1)
ring=np.exp(-((r-.70)/.018)**2)*.17-np.exp(-((r-.73)/.014)**2)*.16
rgb=np.empty((S,S,3),np.float32);rgb[:]=(153,43,32);rgb*=light[:,:,None]*.7+.65;rgb+=ring[:,:,None]*70
rgb+=rng.normal(0,.9,(S,S,1));seal[:,:,:3]=np.uint8(np.clip(rgb,0,255));seal[:,:,3]=np.uint8(np.clip((dist+.007)*16000,0,255))
sealim=Image.fromarray(seal,'RGBA');dseal=ImageDraw.Draw(sealim)
# An original little compass-like impression, no borrowed crest.
center=(128,125)
points=[]
for i in range(16):
    a=-np.pi/2+i*np.pi/8;rad=45 if i%4==0 else 25 if i%2==0 else 9
    points.append((128+np.cos(a)*rad,125+np.sin(a)*rad))
dseal.polygon(points,fill=(126,37,28,240));dseal.line(points+[points[0]],fill=(189,67,46,245),width=2)
dseal.ellipse((120,117,136,133),fill=(153,47,32,255),outline=(196,78,54,255),width=2)
sealim.save(OUT/'WaxSeal.png',optimize=True)
print(OUT/'Paper.png')
print('Paper',img.size,'WaxSeal',sealim.size)
