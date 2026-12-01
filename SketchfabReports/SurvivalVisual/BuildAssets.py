import bpy, math, os, random
from mathutils import Vector
import numpy as np
OUT=r'D:/SQL/DUANLON/IslandSurvival3D/Assets/IslandLifeFinal/SurvivalVisual'
os.makedirs(OUT+'/Models',exist_ok=True);os.makedirs(OUT+'/Textures',exist_ok=True)
random.seed(301130)
col=bpy.data.collections.new('IslandLife_Survival_Production');bpy.context.scene.collection.children.link(col)
def material(name,color):
 m=bpy.data.materials.get(name) or bpy.data.materials.new(name);m.use_nodes=True
 n=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED');n.inputs['Base Color'].default_value=(*color,1);n.inputs['Roughness'].default_value=.78
 return m
leather=material('SurvivalLeather',(.24,.15,.08));metal=material('SurvivalBrass',(.31,.26,.15));canvas=material('SurvivalCanvas',(.32,.35,.20))
def link(o):
 for c in list(o.users_collection):c.objects.unlink(o)
 col.objects.link(o);return o
def weight(o,bone):o.vertex_groups.new(name=bone).add(list(range(len(o.data.vertices))),1,'REPLACE')
def box(name,at,scale,mat,bone):
 bpy.ops.mesh.primitive_cube_add(size=1,location=at);o=link(bpy.context.object);o.name=name;o.scale=scale;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
 mod=o.modifiers.new('Mép may mềm','BEVEL');mod.width=min(scale)*.19;mod.segments=3;bpy.ops.object.modifier_apply(modifier=mod.name)
 o.data.materials.append(mat);weight(o,bone);return o
def tube(name,a,b,r,mat,bone,n=8):
 a,b=Vector(a),Vector(b);bpy.ops.mesh.primitive_cylinder_add(vertices=n,radius=r,depth=(b-a).length,location=(a+b)*.5)
 o=link(bpy.context.object);o.name=name;o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler();bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);o.data.materials.append(mat);weight(o,bone)
 for p in o.data.polygons:p.use_smooth=True
 return o
def export(objs,name):
 bpy.ops.object.select_all(action='DESELECT')
 for o in objs:o.hide_set(False);o.select_set(True)
 bpy.context.view_layer.objects.active=objs[0]
 bpy.ops.export_scene.fbx(filepath=OUT+'/Models/'+name+'.fbx',use_selection=True,add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_ALL')
for model in ['ExplorerMale','VillagerFemale']:
 root=bpy.data.objects[model];parts=[bpy.data.objects[model+s] for s in ['_Body','_Hat','_Pack']]
 for o in [root]+parts:
  if o.name not in bpy.context.view_layer.objects:col.objects.link(o)
 root.location=(0,0,0)
 for bone in root.pose.bones:bone.rotation_euler=(0,0,0);bone.location=(0,0,0)
 body=parts[0];low=body.copy();low.data=body.data.copy();low.name=model+'_Body_LOD1';col.objects.link(low);parts.append(low);bpy.context.view_layer.objects.active=body
 # Chia mịn nhẹ, không đổi rest pose hoặc cấu trúc xương.
 mod=body.modifiers.new('Bề mặt cơ thể mềm','SUBSURF');mod.levels=1;mod.render_levels=1
 bpy.ops.object.modifier_move_up(modifier=mod.name);bpy.ops.object.modifier_apply(modifier=mod.name)
 # Thêm túi áo, nẹp cổ, ngón tay và chi tiết giày; gắn vào đúng xương sẵn có.
 details=[]
 for s,sg in [('L',-1),('R',1)]:
  details.append(box('Túi ngực', (sg*.096,-.107,1.30),(.075,.016,.083),canvas,'Chest'))
  details.append(box('Nắp túi', (sg*.096,-.12,1.342),(.079,.018,.020),leather,'Chest'))
  details.append(box('Bàn tay', (sg*.312,-.006,.784),(.071,.052,.073),body.data.materials[1],'Hand_'+s))
  for f in range(4):
   x=sg*.312+(f-1.5)*.015;top=.765;bottom=top-(.061 if f in (1,2) else .049)
   details.append(tube('Ngón tay', (x,-.011,top),(x,-.022,bottom),.008,body.data.materials[1],'Hand_'+s))
  details.append(tube('Ngón cái',(sg*.279,-.012,.80),(sg*.266,-.044,.758),.011,body.data.materials[1],'Hand_'+s))
  details.append(box('Đế giày',(sg*.11,-.055,.039),(.15,.285,.035),leather,'Foot_'+s))
  for l in range(4):details.append(tube('Dây giày',(sg*.11-.041,-.108-l*.018,.17-l*.018),(sg*.11+.041,-.11-l*.018,.17-l*.018),.004,canvas,'Foot_'+s,6))
 for z in [1.12,1.22,1.32,1.42]:details.append(box('Khuy áo',(0,-.115,z),(.015,.013,.015),metal,'Chest' if z>1.25 else 'Spine'))
 # Ba lô có nắp, hai túi, dây và cuộn chăn; không tạo collider.
 details.append(box('Nắp ba lô',(0,.246,1.38),(.269,.042,.10),canvas,'Chest'))
 for sg in [-1,1]:
  details.append(box('Túi ba lô',(sg*.085,.25,1.18),(.089,.065,.13),leather,'Chest'))
  details.append(tube('Dây vai',(sg*.13,.13,1.40),(sg*.14,-.114,1.40),.016,leather,'Chest'))
  details.append(tube('Dây lưng',(sg*.14,-.114,1.40),(sg*.12,-.112,1.10),.013,leather,'Chest'))
 details.append(tube('Cuộn chăn',(-.17,.20,1.48),(.17,.20,1.48),.061,canvas,'Chest',16))
 for sg in [-1,1]:details.append(box('Dây buộc chăn',(sg*.11,.20,1.48),(.023,.128,.128),leather,'Chest'))
 bpy.ops.object.select_all(action='DESELECT');body.select_set(True)
 for o in details:o.select_set(True)
 bpy.context.view_layer.objects.active=body;bpy.ops.object.join()
 # Chỉ unwrap các mặt mới; UV gốc được giữ cùng cấu trúc, không dùng atlas da lên quần áo.
 bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(island_margin=.012);bpy.ops.object.mode_set(mode='OBJECT')
 for p in body.data.polygons:p.use_smooth=True
 export([root]+parts,model+'Detailed')
 print(model,'vertices',len(body.data.vertices),'bones',len(root.data.bones))
# Một cụm cỏ có lá cong và đầu nhỏ dần, xuất để rải với seed trong Scene thật.
vs=[];fs=[];uv=[]
for i in range(26):
 a=random.random()*math.tau;r=random.random()**.5*.17;base=Vector((math.cos(a)*r,math.sin(a)*r,0));h=random.uniform(.14,.37);w=random.uniform(.008,.018);lean=Vector((math.cos(a)*h*.42,math.sin(a)*h*.42,0));side=Vector((-math.sin(a)*w,math.cos(a)*w,0));start=len(vs)
 for k in range(5):
  t=k/4;mid=base+Vector((0,0,h*t))+lean*t*t;width=side*(1-t)**.7
  vs.extend([tuple(mid-width),tuple(mid+width)]);uv.extend([(0,t),(1,t)])
 for k in range(4):q=start+k*2;fs.extend([(q,q+1,q+3),(q,q+3,q+2)])
mesh=bpy.data.meshes.new('Cỏ lá cong');mesh.from_pydata(vs,[],fs);mesh.update();o=bpy.data.objects.new('SurvivalGrass',mesh);col.objects.link(o);mesh.materials.append(material('SurvivalGrass',(.18,.24,.10)))
layer=mesh.uv_layers.new()
for p in mesh.polygons:
 for j in p.loop_indices:layer.data[j].uv=uv[mesh.loops[j].vertex_index]
export([o],'SurvivalGrass')
# Texture vải và da gốc tự tạo; không tải tài nguyên bên ngoài hoặc dùng dịch vụ AI.
N=512;y,x=np.mgrid[0:N,0:N];rng=np.random.default_rng(301130);noise=rng.random((N,N));weave=(np.sin(x*math.pi)*.04+np.sin(y*math.pi*.8)*.04+noise*.07)
def png(name,rgb):
 rgba=np.ones((N,N,4),dtype=np.float32);rgba[:,:,:3]=np.clip(rgb,0,1);im=bpy.data.images.new(name,width=N,height=N,alpha=True);im.pixels.foreach_set(rgba.flatten());im.filepath_raw=OUT+'/Textures/'+name+'.png';im.file_format='PNG';im.save();bpy.data.images.remove(im)
stripe=((x%128<18)|(y%128<18));thin=((x%64<3)|(y%64<3));v=.85+weave-stripe*.43-thin*.2
png('PlaidCloth',np.stack([v,v*.97,v*.91],axis=2))
v=.73+noise*.16+np.sin(x*.06)*np.sin(y*.05)*.05
png('WornCanvas',np.stack([v,v*.98,v*.93],axis=2))
v=.61+noise*.22+np.sin(x*.13+y*.08)*.04
png('WornLeather',np.stack([v,v*.93,v*.82],axis=2))
height=rng.random((N,N)).astype(np.float32)*.15+np.sin(x*math.pi*.75)*.05+np.sin(y*math.pi*.75)*.05
dx=(np.roll(height,1,1)-np.roll(height,-1,1))*.7;dy=(np.roll(height,1,0)-np.roll(height,-1,0))*.7
png('FabricNormal',np.stack([dx*.5+.5,dy*.5+.5,np.ones_like(dx)],axis=2))
bpy.ops.wm.save_as_mainfile(filepath=r'D:/SQL/DUANLON/IslandSurvival3D/SketchfabReports/SurvivalVisual/SurvivalProduction.blend')
print('Production assets exported')
