import bpy,bmesh,math,json
from pathlib import Path
from mathutils import Vector
BASE=Path(r'D:/SQL/DUANLON/IslandSurvival3D');OUT=BASE/'Assets/IslandLifeFinal/NPCLineage'
(OUT/'Models').mkdir(parents=True,exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(BASE/'SketchfabReports/NPCVariety/NPCWardrobe.blend'))
rigs={n:bpy.data.objects[n] for n in ['ExplorerMale','VillagerFemale']}
wardrobes={n:[o for o in bpy.data.objects if o.type=='MESH' and o.parent==rigs[n] and o.name.startswith('Wardrobe_')] for n in rigs}
bodies={n:bpy.data.objects[n+'_Body'] for n in rigs}
with bpy.data.libraries.load(str(BASE/'SketchfabReports/HeroLink/IslandLinkProduction.blend'),link=False) as (src,dst):
 dst.objects=[n for n in src.objects if n in ['Mt_Face_SoftEdge','Mt_Eye_Inner','Mt_Eyebrow','Mt_Eyelashes','Mt_Hairs','Mt_Teeth']]
hero=[]
for obj in dst.objects:
 if obj: bpy.context.collection.objects.link(obj);hero.append(obj)
manifest={'headVariants':8,'genders':[],'source':'User-provided Link facial topology/UVs, existing 17-bone NPC rigs. No autorig.'}

def clear_pose(rig):
 rig.location=(0,0,0);rig.animation_data_clear()
 for p in rig.pose.bones:p.rotation_mode='QUATERNION';p.rotation_quaternion=(1,0,0,0);p.location=(0,0,0);p.scale=(1,1,1)
def select(obj):
 bpy.ops.object.select_all(action='DESELECT');obj.select_set(True);bpy.context.view_layer.objects.active=obj
def remove_vertices(obj,test):
 bm=bmesh.new();bm.from_mesh(obj.data);bm.verts.ensure_lookup_table();remove=[v for v in bm.verts if test(v.index,v.co)]
 bmesh.ops.delete(bm,geom=remove,context='VERTS');bm.to_mesh(obj.data);bm.free();obj.data.update()
def attach(obj,rig):
 obj.parent=rig;obj.matrix_parent_inverse.identity();obj.location=(0,0,0);obj.rotation_euler=(0,0,0);obj.scale=(1,1,1)
 for mod in list(obj.modifiers):obj.modifiers.remove(mod)
 mod=obj.modifiers.new('Existing NPC skeleton','ARMATURE');mod.object=rig
def skin(obj):
 for p in obj.data.polygons:p.use_smooth=True
def decimate(obj,ratio):
 select(obj);mod=obj.modifiers.new('Budgeted LOD','DECIMATE');mod.ratio=ratio
 while list(obj.modifiers).index(mod)>0:bpy.ops.object.modifier_move_up(modifier=mod.name)
 bpy.ops.object.modifier_apply(modifier=mod.name)
def copy(obj,name):
 new=obj.copy();new.data=obj.data.copy();bpy.context.collection.objects.link(new);new.name=name;return new
def neutralize_head_part(source,rig,variant,female):
 obj=copy(source,source.name+'_Part');matrix=source.matrix_world.copy()
 for v in obj.data.vertices:v.co=matrix@v.co
 obj.parent=None;obj.matrix_world.identity()
 for mod in list(obj.modifiers):obj.modifiers.remove(mod)
 for group in list(obj.vertex_groups):obj.vertex_groups.remove(group)
 head=obj.vertex_groups.new(name='Head');neck=obj.vertex_groups.new(name='Neck')
 # Mesh-level anatomical differences move eyes, face and hair together, preserving UVs and seams.
 widths=[.94,1.035,1.07,.97,1.01,.93,1.045,.985];jaw=[.91,1.05,1.08,.98,.94,1.015,1.04,.97]
 for v in obj.data.vertices:
  x,y,z=v.co;cheek=math.exp(-((z-1.63)/.12)**2);nose=math.exp(-((x/.033)**2+((z-1.655)/.065)**2))*max(0,min(1,(-y-.07)/.055))
  x*=widths[variant]*(1+(jaw[variant]-1)*cheek)
  if female:x*=1-.065*cheek
  y-=nose*([-.004,.008,.012,-.006,.002,.006,-.002,.010][variant])
  if female:y+=nose*.005
  z+=(variant%3-1)*.007*math.exp(-((z-1.61)/.13)**2)
  x*=.88;y*=.88;z=(z-1.61395276)*.88+1.65
  # Change the hair silhouette with the facial family; long back locks for selected women.
  if 'Hairs' in source.name:
   back=max(0,min(1,(y+.025)/.13));low=max(0,min(1,(1.76-z)/.20));z-=back*low*(.13 if female and variant%3!=1 else .02*(variant%3))
   x*=1+(variant%3-1)*.035
  v.co=(x,y,z)
  w=max(0,min(1,(z-1.505)/.085));head.add([v.index],w,'REPLACE');neck.add([v.index],1-w,'REPLACE')
 attach(obj,rig);skin(obj)
 if 'Hairs' in source.name:decimate(obj,.16)
 return obj
def join(parts,name):
 bpy.ops.object.select_all(action='DESELECT')
 for p in parts:p.select_set(True)
 bpy.context.view_layer.objects.active=parts[0];bpy.ops.object.join();obj=parts[0];obj.name=name;return obj
def blink(obj):
 obj.shape_key_add(name='Basis');key=obj.shape_key_add(name='Blink')
 material_by_vertex={}
 for p in obj.data.polygons:
  for i in p.vertices:material_by_vertex.setdefault(i,obj.data.materials[p.material_index].name)
 for i,v in enumerate(obj.data.vertices):
  name=material_by_vertex.get(i,'');x,y,z=v.co
  if not any(n in name for n in ['Face_SoftEdge','Eye_Inner','Eyelashes']):continue
  center=(1.685-1.61395276)*.88+1.65;dx=min(abs(x-.053*.88),abs(x+.053*.88))
  if dx>.045 or y>-.045 or abs(z-center)>.050:continue
  weight=max(0,1-(dx/.047)**4)*max(0,1-(abs(z-center)/.054)**4)
  key.data[i].co.z=z+(center-z)*weight*.96
for name,rig in rigs.items():
 clear_pose(rig);female=name=='VillagerFemale';exported=[]
 body=copy(bodies[name],'NPCBody_High');attach(body,rig)
 # Remove the old assembled face, eyes, ears and hair. Existing torso/limb weights remain intact.
 remove_vertices(body,lambda i,co:co.z>1.548)
 select(body);sub=body.modifiers.new('Soft cloth and anatomy','SUBSURF');sub.levels=1;sub.render_levels=1
 while list(body.modifiers).index(sub)>0:bpy.ops.object.modifier_move_up(modifier=sub.name)
 bpy.ops.object.modifier_apply(modifier=sub.name);skin(body);exported.append(body)
 low=copy(body,'NPCBody_Low');decimate(low,.24);exported.append(low)
 for source in wardrobes[name]:
  outfit=int(source.name.split('_')[1].split('.')[0]);clothing=copy(source,'NPCWardrobe_'+str(outfit));attach(clothing,rig)
  headgroup=clothing.vertex_groups.get('Head');headindex=headgroup.index if headgroup else -1
  remove=set(v.index for v in clothing.data.vertices if any(g.group==headindex and g.weight>.8 for g in v.groups))
  remove_vertices(clothing,lambda i,co:i in remove);skin(clothing)
  if len(clothing.data.polygons):exported.append(clothing)
  else:bpy.data.objects.remove(clothing,do_unlink=True)
 for variant in range(8):
  head=join([neutralize_head_part(source,rig,variant,female) for source in hero],'NPCHead_'+str(variant)+'_High');attach(head,rig)
  low=copy(head,'NPCHead_'+str(variant)+'_Low');decimate(low,.32)
  for obj in [head,low]:blink(obj);exported.append(obj)
 bpy.ops.object.select_all(action='DESELECT');rig.select_set(True)
 for obj in exported:obj.select_set(True)
 bpy.context.view_layer.objects.active=rig
 bpy.ops.export_scene.fbx(filepath=str(OUT/'Models'/('ElfFemale.fbx' if female else 'ElfMale.fbx')),use_selection=True,bake_anim=False,add_leaf_bones=False,use_mesh_modifiers=False,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_ALL',path_mode='AUTO')
 manifest['genders'].append({'model':'Female' if female else 'Male','bones':len(rig.data.bones),'bodyHigh':len(body.data.vertices),'bodyLow':len(exported[1].data.vertices),'headHigh':len(head.data.vertices),'headLow':len(low.data.vertices),'meshes':len(exported)})
 print(manifest['genders'][-1],flush=True)
(BASE/'SketchfabReports/NPCLineage/Build.json').write_text(json.dumps(manifest,indent=2),encoding='utf8')
# Keep the editable production rigs and actually exported meshes; discard unrelated source scenery.
keepers={rig for rig in rigs.values()}|{o for o in bpy.data.objects if o.type=='MESH' and o.name.startswith(('NPCBody_','NPCWardrobe_','NPCHead_'))}
for obj in list(bpy.data.objects):
 if obj not in keepers:bpy.data.objects.remove(obj,do_unlink=True)
bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'SketchfabReports/NPCLineage/NPCLineageProduction.blend'))
print('Two NPC rigs, sixteen head families, two LODs and cleaned occupation clothing exported',flush=True)
