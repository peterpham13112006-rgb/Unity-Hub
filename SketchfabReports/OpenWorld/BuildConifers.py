import bpy, math, random, os
from mathutils import Vector
base=r'D:\SQL\DUANLON\IslandSurvival3D'
out=os.path.join(base,'Assets','IslandLifeFinal','OpenWorld','Models')
os.makedirs(out,exist_ok=True)
bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
def tree(seed,far):
 rng=random.Random(500+seed);v=[];f=[];colors=[]
 def tri(a,b,c,col):
  n=len(v);v.extend([a,b,c]);f.append((n,n+1,n+2));colors.extend([col]*3)
 def tube(a,b,r1,r2,col,sides=5):
  a,b=Vector(a),Vector(b);d=(b-a).normalized();x=d.cross(Vector((0,1,0))).normalized();y=d.cross(x)
  for i in range(sides):
   t=i*math.tau/sides;u=(i+1)*math.tau/sides
   p=a+(x*math.cos(t)+y*math.sin(t))*r1;q=a+(x*math.cos(u)+y*math.sin(u))*r1
   r=b+(x*math.cos(t)+y*math.sin(t))*r2;s=b+(x*math.cos(u)+y*math.sin(u))*r2
   tri(tuple(p),tuple(q),tuple(r),col);tri(tuple(q),tuple(s),tuple(r),col)
 height=3.5+seed*.18
 tube((0,0,0),(.035,0,height),.075,.007,(.23,.14,.075,1),7)
 tiers=8 if far else 11
 for layer in range(tiers):
  z=.48+layer*(height-.65)/tiers;rad=(1-z/height)*1.24
  branches=4 if far else 5
  for j in range(branches):
   angle=j*math.tau/branches+layer*2.4+seed
   direction=Vector((math.cos(angle),math.sin(angle),0));start=Vector((0,0,z));end=start+direction*rad+Vector((0,0,-.12+layer*.013))
   tube(start,end,.023*(1-z/height),.003,(.22,.14,.075,1),4)
   for branchside in [-1,1]:
    for k in range(2 if far else 3):
     t=.22+k*(.35 if far else .25);point=start.lerp(end,t);side=Vector((-direction.y,direction.x,.24))*branchside
     tip=point+side*rad*(.34*(1-t)+.08)+direction*.15
     if not far:tube(point,tip,.006,.001,(.20,.14,.075,1),3)
     # Small three-dimensional needle boughs supply continuous foliage at play distance.
     center=point.lerp(tip,.62);axis=(tip-point).normalized();cross=Vector((-axis.y,axis.x,0)).normalized()
     size=.18*(1-z/height)+.055;sides=4 if far else 6
     top=center+Vector((0,0,size*.32));bottom=center-Vector((0,0,size*.21))
     for ci in range(sides):
      a=ci*math.tau/sides;b=(ci+1)*math.tau/sides
      va=center+axis*(math.cos(a)*size*1.7)+cross*(math.sin(a)*size*.8)
      vb=center+axis*(math.cos(b)*size*1.7)+cross*(math.sin(b)*size*.8)
      color=(.09+rng.random()*.035,.20+rng.random()*.065,.10+rng.random()*.035,1)
      tri(tuple(top),tuple(va),tuple(vb),color);tri(tuple(bottom),tuple(vb),tuple(va),color)
     for s in range(2 if far else 3):
      p=point.lerp(tip,(s+1)/3);length=.25*(1-z/height)+.055
      for a in range(3 if far else 5):
       theta=angle+a*math.tau/(3 if far else 5);d=Vector((math.cos(theta),math.sin(theta),.28+rng.random()*.28));w=Vector((-d.y,d.x,0))*.016
       col=(rng.uniform(.08,.15),rng.uniform(.19,.30),rng.uniform(.09,.16),1)
       tri(tuple(p-w),tuple(p+w),tuple(p+d*length),col)
       tri(tuple(p+d*length),tuple(p+w),tuple(p-w),col)
 mesh=bpy.data.meshes.new('PineNeedles');mesh.from_pydata(v,[],f);mesh.update()
 attr=mesh.color_attributes.new(name='Col',type='FLOAT_COLOR',domain='POINT')
 for i,c in enumerate(colors):attr.data[i].color=c
 obj=bpy.data.objects.new('Conifer'+str(seed)+('_LOD1' if far else '_LOD0'),mesh);bpy.context.collection.objects.link(obj)
 return obj
for seed in range(3):
 objs=[tree(seed,False),tree(seed,True)]
 bpy.ops.object.select_all(action='DESELECT')
 for o in objs:o.select_set(True)
 bpy.context.view_layer.objects.active=objs[0]
 bpy.ops.export_scene.fbx(filepath=os.path.join(out,'Conifer'+str(seed)+'.fbx'),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=False,colors_type='LINEAR')
 for o in objs:o.hide_set(True);o.select_set(False)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(base,'SketchfabReports','OpenWorld','Conifers.blend'))
print('Three conifers with near/far branch-and-needle meshes exported for Island Life.')


