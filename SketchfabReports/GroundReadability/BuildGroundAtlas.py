from pathlib import Path
import json, numpy as np
from PIL import Image,ImageFilter
p=Path(__file__).resolve().parents[2];r=p/'SketchfabReports/GroundReadability'
net=json.loads((r/'Network.json').read_text());geo=json.loads((r/'MeshGeometry.json').read_text());inv=json.loads((r/'Inventory.json').read_text())
lo=net['minimum'];hi=net['maximum'];minx=float(np.floor(lo['x']));minz=float(np.floor(lo['z']));width=float(np.ceil(hi['x'])-minx);height=float(np.ceil(hi['z'])-minz)
nx=4096;nz=3072;dx=width/nx;dz=height/nz;field=np.zeros((nz,nx),np.float32)
def box(a,b,c,d):
 x0=max(0,int(np.floor((a-minx)/dx)));x1=min(nx-1,int(np.ceil((b-minx)/dx)));z0=max(0,int(np.floor((c-minz)/dz)));z1=min(nz-1,int(np.ceil((d-minz)/dz)))
 if x1<x0 or z1<z0:return None
 x=minx+(np.arange(x0,x1+1)+.5)*dx;z=minz+(np.arange(z0,z1+1)+.5)*dz
 return x0,x1,z0,z1,np.meshgrid(x,z)
def union_segment(a,b,radius,feather):
 a=np.array([a['x'],a['z']]);b=np.array([b['x'],b['z']]);q=box(min(a[0],b[0])-radius-feather,max(a[0],b[0])+radius+feather,min(a[1],b[1])-radius-feather,max(a[1],b[1])+radius+feather)
 if q is None:return
 x0,x1,z0,z1,(x,z)=q;v=b-a;t=np.clip(((x-a[0])*v[0]+(z-a[1])*v[1])/max(float(v@v),1e-8),0,1);distance=np.hypot(x-a[0]-t*v[0],z-a[1]-t*v[1]);w=np.clip((radius+feather-distance)/max(feather,1e-5),0,1);w=w*w*(3-2*w);np.maximum(field[z0:z1+1,x0:x1+1],w,out=field[z0:z1+1,x0:x1+1])
# Existing physically grounded road/yard meshes are authoritative. Ignore broad base-triangle bands.
info={x['rendererPath']:x for x in inv['renderers']};triangles=0;overlays=0
for g in geo['meshes']:
 item=info[g['rendererPath']]
 physical=item['kind']!='grounded visual overlay'
 authored_roads={'Assets/IslandLifeFinal/NaturalLandscape/Materials/Ground-12.mat','Assets/IslandLifeFinal/NaturalLandscape/Materials/Ground-13.mat','Assets/IslandLifeFinal/NaturalLandscape/Materials/Ground-14.mat','Assets/IslandLifeFinal/NaturalLandscape/Materials/Ground-3.mat'}
 if physical and not any(s['material']['path'] in authored_roads for s in g['submeshes']):continue
 # GardenGrass is a transition skin, not an authored road network.
 if all(m['name']=='GardenGrass' for m in item['materials']):continue
 v=np.array([[q['x'],q['z']] for q in g['worldVertices']],np.float64);vy=np.array([q['y'] for q in g['worldVertices']]);colors=np.array([[c['r'],c['a']] for c in g['colors']],np.float64) if g['colors'] else np.ones((len(v),2))
 painted=False
 for sub in g['submeshes']:
  m=sub['material'];mode=m['groundMode'];name=m['name'].lower();use=m['useColor']>.5 or m['shader']=='IslandLife/Reference Ground PBR'
  if physical and m['path'] not in authored_roads:continue
  explicit_soil=mode==0 or 'soil' in name or 'road' in name or 'lane' in name
  if not use and not explicit_soil:continue
  ids=np.asarray(sub['triangles'],np.int32).reshape(-1,3)
  for ids3 in ids:
   if physical and m['path'].endswith('/Ground-3.mat') and vy[ids3].mean()<5.9:continue
   t=v[ids3];c=colors[ids3];weights=c[:,0] if use else np.ones(3);alpha=c[:,1] if use else np.ones(3)
   if max(weights*alpha)<.08:continue
   q=box(t[:,0].min(),t[:,0].max(),t[:,1].min(),t[:,1].max())
   if q is None:continue
   x0,x1,z0,z1,(x,z)=q;den=(t[1,1]-t[2,1])*(t[0,0]-t[2,0])+(t[2,0]-t[1,0])*(t[0,1]-t[2,1])
   if abs(den)<1e-10:continue
   a=((t[1,1]-t[2,1])*(x-t[2,0])+(t[2,0]-t[1,0])*(z-t[2,1]))/den;b=((t[2,1]-t[0,1])*(x-t[2,0])+(t[0,0]-t[2,0])*(z-t[2,1]))/den;cc=1-a-b;inside=(a>=-1e-5)&(b>=-1e-5)&(cc>=-1e-5)
   w=np.clip(a*weights[0]+b*weights[1]+cc*weights[2],0,1);aa=np.clip(a*alpha[0]+b*alpha[1]+cc*alpha[2],0,1);w=np.clip((w-.32)/.36,0,1);w=w*w*(3-2*w);w=np.where(inside,w*aa,0);np.maximum(field[z0:z1+1,x0:x1+1],w,out=field[z0:z1+1,x0:x1+1]);triangles+=1;painted=True
 if painted:overlays+=1
for s in net['segments']:union_segment(s['a'],s['b'],s['radius'],s['feather'])
for y in net['yards']:union_segment(y['point'],y['point'],y['radius'],y['feather'])
# Tight, quiet boundaries; remove only subpixel gaps, not geography or route topology.
image=Image.fromarray(np.uint8(np.clip(field,0,1)*255),'L');image=image.filter(ImageFilter.GaussianBlur(radius=.65));a=np.array(image);pure=(a<12)|(a>243)
out=p/'Assets/IslandLifeFinal/GroundReadability';out.mkdir(parents=True,exist_ok=True);image.transpose(Image.Transpose.FLIP_TOP_BOTTOM).save(out/'GroundZones.png')
meta={'minX':minx,'minZ':minz,'width':width,'height':height,'nx':nx,'nz':nz,'metresPerPixelX':dx,'metresPerPixelZ':dz,'segments':len(net['segments']),'yards':len(net['yards']),'rasterizedRoadOverlays':overlays,'rasterizedTriangles':triangles,'atlasMixedPixelFraction':float((~pure).mean()),'authoring':'Grass default; soil only existing road/yard masks plus serialized streets/door approaches/clay; no random noise in control field.'}
(r/'Atlas.json').write_text(json.dumps(meta,indent=2),encoding='utf-8');print(json.dumps(meta))
