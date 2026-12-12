import bpy, math, numpy as np, json, sys
from pathlib import Path
BASE=Path(r'D:/SQL/DUANLON/IslandSurvival3D')
OUT=BASE/'Assets/IslandLifeFinal/AgedWorld'
for d in ('Models','Textures','Materials','Meshes','Prefabs'):(OUT/d).mkdir(parents=True,exist_ok=True)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
N=512
y,x=np.mgrid[:N,:N].astype(np.float32)/N
rng=np.random.default_rng(21202)
def noise(freq):
    a=np.zeros((N,N),np.float32)
    for i in range(9):
        u,v=rng.integers(1,freq+1,2);p=rng.random()*math.tau
        a+=np.sin((x*u+y*v)*math.tau+p)/(1+u+v)**.45
    return (a-a.min())/(a.max()-a.min())
coarse=noise(4);fine=noise(45);micro=rng.random((N,N)).astype(np.float32)
def image(name,data):
    a=np.ones((N,N,4),np.float32)
    a[:,:,:3]=data[:,:,None] if data.ndim==2 else data
    im=bpy.data.images.new(name,width=N,height=N,alpha=True)
    if name.endswith('_Normal') or name.endswith('_Mask'):im.colorspace_settings.name='Non-Color'
    im.pixels.foreach_set(np.clip(a,0,1).ravel())
    im.filepath_raw=str(OUT/'Textures'/(name+'.png'));im.file_format='PNG';im.save()
def surface(name,base,height,rough):
    image(name+'_Albedo',base)
    dx=(np.roll(height,-1,1)-np.roll(height,1,1))*3.2
    dy=(np.roll(height,-1,0)-np.roll(height,1,0))*3.2
    n=np.stack((-dx,-dy,np.ones_like(dx)),axis=-1);n/=np.linalg.norm(n,axis=-1)[:,:,None]
    image(name+'_Normal',n*.5+.5)
    cavity=np.maximum(0,(np.roll(height,2,0)+np.roll(height,-2,0)+np.roll(height,2,1)+np.roll(height,-2,1))/4-height)
    image(name+'_Mask',np.stack((np.clip(rough,0,1),np.clip(1-cavity*2.3,.45,1),height),-1))
# Grain follows the boards, with small worm marks, knots and split fibres.
grain=np.sin((y*86+np.sin(x*math.tau*2)*.24+coarse*.9)*math.tau)
splits=np.power(np.clip((grain-.81)/.19,0,1),2)*(.25+.75*coarse)
knots=np.zeros_like(x)
for cx,cy in ((.24,.28),(.76,.68)):
    rr=np.sqrt(((x-cx)*1.5)**2+((y-cy)*5)**2)
    knots+=np.exp(-rr*12)*(.5+.5*np.sin(rr*210))
woodh=np.clip(.55+grain*.09+fine*.10-splits*.23-knots*.12,0,1)
wear=np.clip(.69+coarse*.25+fine*.12-splits*.24-knots*.12,0,1)
wood=np.stack((wear*.55+.045,wear*.41+.055,wear*.27+.065),-1)
surface('SaltOak',wood,woodh,.79+fine*.12)
# Irregular mortar and fine fissures in old lime plaster.
def value_noise(grid):
    data=rng.random((grid+1,grid+1)).astype(np.float32)
    xx=x*grid;yy=y*grid;ix=xx.astype(int);iy=yy.astype(int);u=xx-ix;v=yy-iy
    u=u*u*(3-2*u);v=v*v*(3-2*v)
    return (data[iy,ix]*(1-u)+data[iy,ix+1]*u)*(1-v)+(data[iy+1,ix]*(1-u)+data[iy+1,ix+1]*u)*v
grit=value_noise(46);stain=value_noise(7);fine_grit=value_noise(110)
# Broken, fine irregular crazing rather than long directional grooves.
distance=[]
for cy in range(-1,9):
    for cx in range(-1,9):
        px=(cx+.25+rng.random()*.5)/7;py=(cy+.25+rng.random()*.5)/7
        distance.append((x-px)**2+(y-py)**2)
nearest=np.partition(np.stack(distance),1,axis=0)[:2]
fissure=np.exp(-(np.sqrt(nearest[1])-np.sqrt(nearest[0]))*700)*(stain>.48)
plasterh=np.clip(.57+grit*.045+fine_grit*.018+micro*.006-fissure*.045,0,1)
plaster=np.stack((.75+stain*.09-fissure*.13,.72+stain*.08-fissure*.12,.63+stain*.07-fissure*.11),-1)
surface('LimePlaster',plaster,plasterh,.86+fine*.09)
# Offset courses of limestone, broken edges and dark recesses.
row=np.floor(y*6);u=np.mod(x*5+np.mod(row,2)*.5+np.sin(y*math.tau*3)*.035,1);v=np.mod(y*6,1)
edge=np.minimum(np.minimum(u,1-u),np.minimum(v,1-v))
mortar=1-np.clip(edge/.055,0,1)
stoneh=np.clip(.61+coarse*.15+fine*.09-mortar*.37,0,1)
stone=np.stack((.45+coarse*.19-mortar*.17,.46+coarse*.18-mortar*.17,.40+coarse*.16-mortar*.16),-1)
surface('OldLimestone',stone,stoneh,.83+fine*.13)
# Uneven fired tiles, small cracks and weathered orange-brown edges.
row=np.floor(y*7);u=np.mod(x*7+np.mod(row,2)*.5,1);v=np.mod(y*7,1)
joint=(1-np.clip(np.minimum(np.minimum(u,1-u),np.minimum(v,1-v))/.035,0,1))
tileh=np.clip(.48+np.sin(u*math.pi)*.22+fine*.065-joint*.25,0,1)
shade=.76+coarse*.24+fine*.1-joint*.32
tile=np.stack((shade*.64,shade*.30,shade*.17),-1)
surface('OldTerracotta',tile,tileh,.78+fine*.14)
if '--textures-only' in sys.argv:
    print('Refined 12 production textures; normal/mask maps saved as non-color data')
    sys.exit(0)
import runpy
runpy.run_path(str(BASE/'SketchfabReports/AgedWorld/BuildSignDesign.py'),run_name='__main__')

