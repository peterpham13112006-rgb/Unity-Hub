import bpy,math,os
from mathutils import Vector
BASE=r'D:/SQL/DUANLON/IslandSurvival3D'
OUT=BASE+'/Assets/IslandLifeFinal/NPCVariety'
os.makedirs(OUT+'/Models',exist_ok=True)
def mat(n,c):
 m=bpy.data.materials.new(n);m.diffuse_color=(*c,1);return m
mats={n:mat(n,c) for n,c in [('Cloth',(.32,.39,.28)),('Leather',(.25,.15,.08)),('Hair',(.12,.06,.025)),('Metal',(.40,.39,.30))]}
def mesh(n,vs,fs,material,bone):
 me=bpy.data.meshes.new(n);me.from_pydata(vs,[],fs);me.update();o=bpy.data.objects.new(n,me);bpy.context.collection.objects.link(o);me.materials.append(mats[material]);o.vertex_groups.new(name=bone).add(list(range(len(vs))),1,'REPLACE')
 for p in me.polygons:p.use_smooth=True
 return o
def shell(n,zs,material,bone):
 vs=[];fs=[];N=24
 for z,rx,ry,cy in zs:
  if n=='BrimHat':z-=.07
  for j in range(N):
   a=j*math.tau/N;vs.append((rx*math.cos(a),cy+ry*math.sin(a),z))
 for i in range(len(zs)-1):
  for j in range(N):
   a=i*N+j;b=i*N+(j+1)%N;fs.append((a,b,b+N,a+N))
 return mesh(n,vs,fs,material,bone)
def panel(n,z0,z1,w,material,bone):
 # Curved cloth panel, overlapping sewn edges; follows the torso, above the knees.
 return mesh(n,[(-w,-.12,z0),(w,-.12,z0),(w*.75,-.135,z1),(-w*.75,-.135,z1)],[(0,1,2,3),(3,2,1,0)],material,bone)
for model in ['ExplorerMale','VillagerFemale']:
 rig=bpy.data.objects[model];rig.location=(0,0,0);rig.animation_data_clear()
 for p in rig.pose.bones:p.rotation_euler=(0,0,0);p.location=(0,0,0)
 outfits=[]
 for k in range(6):
  parts=[]
  if k in [0,3]:parts.append(panel('WorkApron',.79,1.39,.18,'Leather' if k==3 else 'Cloth','Spine'))
  if k in [1,2,4]:
   parts.append(shell('Waistcoat',[(.94,.171,.121,0),(1.18,.16,.12,0),(1.39,.219,.127,0)],'Leather' if k==2 else 'Cloth','Chest'))
  if k in [1,4]:parts.append(shell('LongHair',[(1.52,.11,.085,.075),(1.74,.153,.12,.03),(1.90,.147,.12,.025),(1.97,.04,.04,.02)],'Hair','Head'))
  elif k==2:parts.append(shell('WatchCap',[(1.79,.151,.129,.015),(1.92,.154,.13,.015),(2.02,.09,.09,.015),(2.04,.01,.01,.015)],'Cloth','Head'))
  elif k==3:parts.append(shell('ShortHair',[(1.80,.15,.123,.015),(1.93,.145,.125,.015),(1.99,.08,.07,.015),(2.0,.01,.01,.015)],'Hair','Head'))
  elif k==5:
   # Beard wraps lower cheeks, without filling the mouth or eyes.
   parts.append(shell('Beard',[(1.55,.055,.05,-.025),(1.60,.103,.083,-.015),(1.67,.128,.103,.0)],'Hair','Head'))
  if k in [0,5]:parts.append(shell('BrimHat',[(1.93,.235,.215,0),(1.95,.235,.215,0),(1.955,.15,.14,0),(2.07,.125,.12,0),(2.08,.01,.01,0)],'Cloth','Head'))
  bpy.ops.object.select_all(action='DESELECT')
  for o in parts:o.select_set(True)
  bpy.context.view_layer.objects.active=parts[0];bpy.ops.object.join();o=parts[0];o.name='Wardrobe_'+str(k);o.parent=rig;mod=o.modifiers.new('Existing skeleton','ARMATURE');mod.object=rig;outfits.append(o)
  bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(island_margin=.015);bpy.ops.object.mode_set(mode='OBJECT')
 bpy.ops.object.select_all(action='DESELECT');rig.select_set(True)
 for o in outfits:o.select_set(True)
 bpy.context.view_layer.objects.active=rig
 bpy.ops.export_scene.fbx(filepath=OUT+'/Models/'+model+'Wardrobe.fbx',use_selection=True,add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_ALL')
bpy.ops.wm.save_as_mainfile(filepath=BASE+'/SketchfabReports/NPCVariety/NPCWardrobe.blend')
print('12 wardrobe meshes exported; existing skeletons retained')


