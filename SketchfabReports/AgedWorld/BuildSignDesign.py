import bpy,math,json
from pathlib import Path
BASE=Path(r'D:/SQL/DUANLON/IslandSurvival3D')
OUT=BASE/'Assets/IslandLifeFinal/AgedWorld/Models/WeatheredSignBoard.fbx'
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
def material(name,color,metal=0):
 m=bpy.data.materials.new(name);m.use_nodes=True
 bs=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
 bs.inputs['Base Color'].default_value=(*color,1);bs.inputs['Roughness'].default_value=.80;bs.inputs['Metallic'].default_value=metal
 return m
oak=material('WeatheredOak',(.48,.34,.20));frame=material('DarkFrame',(.25,.17,.10))
iron=material('ForgedIron',(.12,.14,.14),.7);hemp=material('HempRope',(.52,.41,.25))
parts=[]
def box(name,at,size,mat,bevel=.005):
 bpy.ops.mesh.primitive_cube_add(size=1,location=at);o=bpy.context.object;o.name=name;o.dimensions=size
 bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);o.data.materials.append(mat)
 if bevel:
  mod=o.modifiers.new('Hand worn edge','BEVEL');mod.width=bevel;mod.segments=3;bpy.ops.object.modifier_apply(modifier=mod.name)
 parts.append(o);o.select_set(False);return o
# Four distinct planks sit inside a deep, bevelled joinery frame.
for row in range(4):
 low=-.435+row*.192;high=low+.174
 xs=[-.442+i*.884/14 for i in range(15)]
 ring=[(xx,-.045,high+.0025*math.sin(i*2.9+row)) for i,xx in enumerate(xs)]
 ring += [(xx,-.045,low+.0022*math.sin(i*3.3+row)) for i,xx in reversed(list(enumerate(xs)))]
 n=len(ring);verts=ring+[(xx,.045,zz) for xx,yy,zz in ring]
 faces=[tuple(range(n-1,-1,-1)),tuple(range(n,n*2))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
 mesh=bpy.data.meshes.new('Panel plank');mesh.from_pydata(verts,[],faces);mesh.update()
 o=bpy.data.objects.new('Panel '+str(row+1),mesh);bpy.context.collection.objects.link(o);o.data.materials.append(oak)
 bpy.context.view_layer.objects.active=o;o.select_set(True);mod=o.modifiers.new('Soft chipped edge','BEVEL');mod.width=.003;mod.segments=2;bpy.ops.object.modifier_apply(modifier=mod.name)
 parts.append(o);o.select_set(False)
for xx in (-.473,.473):box('Rebated side stile',(xx,0,-.047),(.054,.132,.846),frame,.008)
box('Top carved rail',(0,0,.365),(.998,.14,.073),frame,.008)
box('Lower carved rail',(0,0,-.471),(.998,.14,.058),frame,.008)
for side in (-1,1):
 for xx in (-.393,.393):
  box('Forged retaining strap',(xx,side*.056,-.052),(.019,.009,.754),iron,.003)
  for zz in (-.365,-.055,.265):
   bpy.ops.mesh.primitive_uv_sphere_add(segments=10,ring_count=5,radius=1,location=(xx,side*.066,zz))
   rivet=bpy.context.object;rivet.name='Hammered rivet';rivet.scale=(.0045,.004,.014)
   bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);rivet.data.materials.append(iron);parts.append(rivet);rivet.select_set(False)
# Hemp loops and collars make the support hardware read as a built object.
for center in (-.28,.28):
 path=[]
 for i in range(33):
  angle=i/32*math.tau
  path.append((center+.025*math.cos(angle),-.062+.003*math.sin(angle*3),.432+.061*math.sin(angle)))
 vertices=[];faces=[]
 for i,(xx,yy,zz) in enumerate(path):
  tangent=(math.cos(i/32*math.tau),0,math.sin(i/32*math.tau))
  for j in range(8):
   a=j/8*math.tau;vertices.append((xx+.005*math.cos(a)*tangent[0],yy+.006*math.sin(a),zz+.012*math.cos(a)*tangent[2]))
 for i in range(32):
  for j in range(8):faces.append((i*8+j,i*8+(j+1)%8,(i+1)*8+(j+1)%8,(i+1)*8+j))
 mesh=bpy.data.meshes.new('Twisted hemp loop');mesh.from_pydata(vertices,[],faces);mesh.update()
 o=bpy.data.objects.new('Hemp hanger',mesh);bpy.context.collection.objects.link(o);o.data.materials.append(hemp)
 for p in mesh.polygons:p.use_smooth=True
 parts.append(o)
bpy.ops.object.select_all(action='DESELECT')
for o in parts:o.select_set(True)
bpy.context.view_layer.objects.active=parts[0];bpy.ops.object.join();o=bpy.context.object;o.name='WeatheredSignBoard'
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
bpy.ops.export_scene.fbx(filepath=str(OUT),use_selection=True,bake_anim=False,add_leaf_bones=False,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_ALL')
bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'SketchfabReports/AgedWorld/SignDesign.blend'))
print(json.dumps({'vertices':len(o.data.vertices),'polygons':len(o.data.polygons),'materials':[m.name for m in o.data.materials]}))
