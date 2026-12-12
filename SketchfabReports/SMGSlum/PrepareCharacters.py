import bpy,bmesh,math,json,re
from pathlib import Path
from mathutils import Vector,Quaternion
BASE=Path(r'D:/SQL/DUANLON/IslandSurvival3D');OUT=BASE/'Assets/IslandLifeFinal/SMGSlum';REPORT=BASE/'SketchfabReports/SMGSlum'
for f in ['Models','Textures','Materials','Prefabs']:(OUT/f).mkdir(parents=True,exist_ok=True)
manifest={'characters':[],'materials':[],'source':'User-provided SMG4 Character Pack.blend and Citizen NPC.fbx; original UV/textures retained. No external paid services.'}
def safe(s):return re.sub(r'[^a-zA-Z0-9_-]','_',s)
def materials(meshes,prefix,texture_dir):
 for mat in set(m for o in meshes for m in o.data.materials if m):
  old=mat.name;mat.name=prefix+'_'+safe(old)
  node=next((n for n in mat.node_tree.nodes if n.type=='TEX_IMAGE' and n.image),None) if mat.use_nodes and 'invis' not in old.lower() else None
  tex=''
  if node:
   im=node.image;fname=im.filepath.replace('\\','/').split('/')[-1];candidate=texture_dir/fname
   if not candidate.exists():
    short=[p for p in texture_dir.glob('*.png') if Path(fname).stem.startswith(p.stem) and len(p.stem)>26]
    if len(short)==1:candidate=short[0] # Some supplied filenames are truncated, but uniquely match the source texture stem.
   if candidate.exists():im=bpy.data.images.load(str(candidate),check_existing=False);node.image=im
   if len(im.pixels)==0:raise Exception('Missing image '+old+' '+str(im.filepath))
   tex=mat.name+'.png';im.filepath_raw=str(OUT/'Textures'/tex);im.file_format='PNG';im.save()
  alpha=any(t in old.lower() for t in ['hair','pupil','eyelash','ahoge'])
  if mat.use_nodes:
   bs=next((n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED'),None)
   if bs:
    bs.inputs['Roughness'].default_value=.7
    if node and alpha:mat.node_tree.links.new(node.outputs['Alpha'],bs.inputs['Alpha'])
  manifest['materials'].append({'name':mat.name,'texture':tex,'cutout':alpha})
def normalize(rig,meshes):
 for o in meshes+[rig]:
  w=o.matrix_world.copy();o.parent=None;o.matrix_world=w
 bpy.ops.object.select_all(action='DESELECT')
 for o in meshes+[rig]:o.hide_set(False);o.hide_viewport=False;o.select_set(True)
 bpy.context.view_layer.objects.active=rig;bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
 pts=[o.matrix_world@Vector(c) for o in meshes for c in o.bound_box];lo=Vector((min(p.x for p in pts),min(p.y for p in pts),min(p.z for p in pts)));hi=Vector((max(p.x for p in pts),max(p.y for p in pts),max(p.z for p in pts)))
 center=Vector(((lo.x+hi.x)*.5,(lo.y+hi.y)*.5,lo.z));factor=1.9/(hi.z-lo.z)
 for o in meshes+[rig]:o.scale=(factor,)*3;o.location=-center*factor
 bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
 for o in meshes:o.parent=rig;o.matrix_parent_inverse=rig.matrix_world.inverted()
 return factor
def join(meshes,rig,name):
 bpy.ops.object.select_all(action='DESELECT')
 for o in meshes:o.select_set(True)
 bpy.context.view_layer.objects.active=meshes[0];bpy.ops.object.join();obj=bpy.context.object;obj.name=name+'_Body'
 for m in obj.modifiers:
  if m.type=='ARMATURE':m.object=rig
 return obj
def animate(rig,key):
 rest={b.name:b.matrix_local.to_quaternion() for b in rig.data.bones};rig.animation_data_clear();rig.animation_data_create()
 names=['Pelvis','Spine','Chest','Neck','Head']+[p+'_'+s for s in ['L','R'] for p in ['UpperArm','Forearm','Hand','Thigh','Shin','Foot']]
 for p in rig.pose.bones:p.rotation_mode='QUATERNION'
 down={}
 for s in ['L','R']:
  v=rig.data.bones['Hand_'+s].head_local-rig.data.bones['UpperArm_'+s].head_local
  down[s]=v.normalized().rotation_difference(Vector(((-1 if s=='L' else 1)*.10,-.02,-1)).normalized())
 def delta(n,axis,angle):
  r=rest[n];rig.pose.bones[n].rotation_quaternion=r.inverted()@Quaternion(axis,angle)@r
 for state,length in [('Idle',72),('Walk',40),('Run',28),('Jump',42),('Swim',48)]:
  action=bpy.data.actions.new(key+'_'+state);action.use_fake_user=True;rig.animation_data.action=action
  for frame in range(1,length+1):
   phase=(frame-1)/(length-1)*math.tau;t=(frame-1)/(length-1)
   for p in rig.pose.bones:p.rotation_quaternion=(1,0,0,0);p.location=(0,0,0)
   for s,offset in [('L',0),('R',math.pi)]:
    a=math.sin(phase+offset);swing=math.sin(phase)*.01;bend=-.08
    if state in ['Walk','Run']:
     amp=.39 if state=='Walk' else .65;knee=.07+max(0,-a)*(.55 if state=='Walk' else .9)
     delta('Thigh_'+s,(1,0,0),-a*amp);delta('Shin_'+s,(1,0,0),knee);delta('Foot_'+s,(1,0,0),a*amp*.45-knee*.45)
     swing=a*(.30 if state=='Walk' else .55);bend=-.16-(.10 if state=='Walk' else .4)*max(0,a)
    elif state=='Jump':
     f=math.sin(math.pi*t);delta('Thigh_'+s,(1,0,0),-.35*f);delta('Shin_'+s,(1,0,0),.75*f);delta('Foot_'+s,(1,0,0),-.3*f);swing=-.8*f;bend=-.2
    elif state=='Swim':
     delta('Thigh_'+s,(1,0,0),a*.23);delta('Shin_'+s,(1,0,0),max(0,-a)*.25);swing=-1.2+a*.4;bend=-.24
    r=rest['UpperArm_'+s];rig.pose.bones['UpperArm_'+s].rotation_quaternion=r.inverted()@Quaternion((1,0,0),swing)@down[s]@r
    axis=down[s].inverted()@Vector((1,0,0));delta('Forearm_'+s,axis,bend)
   delta('Chest',(1,0,0),math.sin(phase)*.008)
   if state=='Swim':delta('Pelvis',(1,0,0),1.12)
   for n in names:rig.pose.bones[n].keyframe_insert(data_path='rotation_quaternion',frame=frame,group=n)
  # These are in-place skeletal clips. Player/NPC navigation remains authoritative.
 rig.animation_data.action=None
 for p in rig.pose.bones:p.rotation_quaternion=(1,0,0,0)
 return names
def export(rig,body,key,origin):
 rig.name=key+'_Rig';body.name=key+'_Body'
 lo=body.copy();lo.data=body.data.copy();bpy.context.collection.objects.link(lo);lo.name=key+'_Far'
 if lo.data.shape_keys:lo.shape_key_clear()
 bpy.ops.object.select_all(action='DESELECT');lo.select_set(True);bpy.context.view_layer.objects.active=lo
 dec=lo.modifiers.new('Distant LOD','DECIMATE');dec.ratio=.55
 while list(lo.modifiers).index(dec)>0:bpy.ops.object.modifier_move_up(modifier=dec.name)
 bpy.ops.object.modifier_apply(modifier=dec.name)
 animate(rig,key)
 bpy.ops.object.select_all(action='DESELECT')
 for o in [rig,body,lo]:o.select_set(True)
 bpy.context.view_layer.objects.active=rig
 bpy.ops.export_scene.fbx(filepath=str(OUT/'Models'/(key+'.fbx')),use_selection=True,add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=True,bake_anim_use_all_bones=False,bake_anim_use_nla_strips=False,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_ALL')
 if key=='SMG4':
  arms=body.copy();arms.data=body.data.copy();bpy.context.collection.objects.link(arms);arms.name='SMG4_FirstPersonArms'
  if arms.data.shape_keys:arms.shape_key_clear()
  groups={g.index:g.name for g in arms.vertex_groups};bm=bmesh.new();bm.from_mesh(arms.data);bm.verts.ensure_lookup_table()
  keep=[]
  for v in arms.data.vertices:
   weight=sum(g.weight for g in v.groups if any(x in groups[g.group] for x in ['UpperArm_','Forearm_','Hand_','Finger']))
   if weight<.75:keep.append(bm.verts[v.index])
  bmesh.ops.delete(bm,geom=keep,context='VERTS');bm.to_mesh(arms.data);bm.free()
  bpy.ops.object.select_all(action='DESELECT');arms.select_set(True);rig.select_set(True);bpy.context.view_layer.objects.active=rig
  bpy.ops.export_scene.fbx(filepath=str(OUT/'Models/SMG4Arms.fbx'),use_selection=True,add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_ALL')
  bpy.data.objects.remove(arms,do_unlink=True)
 manifest['characters'].append({'key':key,'source':origin,'vertices':len(body.data.vertices),'bones':len(rig.data.bones),'height':1.9})
 # Keep a source-rig production file, useful for future animation revisions.
 bpy.ops.wm.save_as_mainfile(filepath=str(REPORT/(key+'.blend')))
 print('CHARACTER_READY',key,len(body.data.vertices),flush=True)
source=BASE/'Assets/3d/smg4-character-pack/source/SMG4 Character Pack.blend'
sets=[('SMG4','smg4_2023_ARM',['body_SMG4_Body.dmx','head_SMG4_Head.smd','Hat_SMG4_HatHair.smd']),('Kaizo','kaizo_ARM',['body_Kaizo_Body.smd','head_Kaizo_Head.dmx']),('Saiko','saiko_ARM',['body_Saiko_Body.smd','hair_Saiko_Hair.smd','head_Saiko_Head.dmx']),('Tari','Enhanced_tari_PM_ARM',['tari_ref.smd','Tari_Head.smd','Tari_Hair.smd','Tari_HairAhogePiece.smd','Tari_MRArm.smd','Tari_Hoodie.smd','Tari_Sandal_L.smd','Tari_Sandal_R.smd']),('Karen','smg4_karenstoreclerk_pm_ARM',['body_Karen_Body.smd','head_Karen_Head.dmx','hair_Karen_Hair.smd','hat_Karen_Hat.smd','apron_Karen_Apron.smd','glasses_Karen_Glasses.smd','tail_Karen_Tail.smd'])]
for key,rigname,parts in sets:
 if key=='Tari':continue # Source GamerCloth texture is missing; do not fabricate a replacement.
 bpy.ops.wm.open_mainfile(filepath=str(source));rig=bpy.data.objects[rigname];meshes=[bpy.data.objects[n] for n in parts]
 for o in list(bpy.data.objects):
  if o not in meshes+[rig]:bpy.data.objects.remove(o,do_unlink=True)
 for o in meshes:
  for mod in list(o.modifiers):
   if mod.type=='ARMATURE' and mod.object!=rig:o.modifiers.remove(mod)
  bm=bmesh.new();bm.from_mesh(o.data);bad=[f for f in bm.faces if o.data.materials[f.material_index] and 'invis' in o.data.materials[f.material_index].name.lower()]
  bmesh.ops.delete(bm,geom=bad,context='FACES');bm.to_mesh(o.data);bm.free()
 normalize(rig,meshes)
 rename={'Pelvis':'Pelvis','Spine':'Spine','Spine1':'Chest' if key=='SMG4' else 'Spine1','Spine2':'Chest','Neck1':'Neck','Head1':'Head'}
 for b in list(rig.data.bones):
  tail=b.name.replace('ValveBiped.Bip01_','');name=rename.get(tail)
  for s in ['L','R']:
   # Legacy job IK expects left/right names to follow negative/positive X respectively.
   suffix='R' if s=='L' else 'L'
   for src,dst in [('UpperArm','UpperArm'),('Forearm','Forearm'),('Hand','Hand'),('Thigh','Thigh'),('Calf','Shin'),('Foot','Foot')]:
    if tail==s+'_'+src:name=dst+'_'+suffix
  if name:
   old=b.name;b.name=name
   for o in meshes:
    if old in o.vertex_groups:o.vertex_groups[old].name=name
 materials(meshes,'SMG',BASE/'Assets/3d/smg4-character-pack/textures');body=join(meshes,rig,key);export(rig,body,key,'SMG4 Character Pack.blend')

citizen=BASE/'Assets/3d/citizen-npc-pack-1-character-lowpoly-mobile/source/Citizen NPC.fbx'
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(citizen));names=sorted(o.name for o in bpy.data.objects if o.type=='MESH')
for idx,n in enumerate(names):
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(citizen));body=bpy.data.objects[n]
 for o in list(bpy.data.objects):
  if o!=body:bpy.data.objects.remove(o,do_unlink=True)
 bpy.context.view_layer.objects.active=body;body.select_set(True);bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
 pts=[v.co for v in body.data.vertices];lo=min(v.z for v in pts);h=max(v.z for v in pts)-lo;cx=(min(v.x for v in pts)+max(v.x for v in pts))*.5;cy=(min(v.y for v in pts)+max(v.y for v in pts))*.5
 for v in body.data.vertices:v.co=(v.co-Vector((cx,cy,lo)))*(1.9/h)
 body.data.update();key='Citizen'+str(idx+1).zfill(2)
 bpy.ops.object.armature_add();rig=bpy.context.object;bpy.ops.object.mode_set(mode='EDIT');eb=rig.data.edit_bones;eb.remove(eb[0])
 def bone(n,h,t,parent=None):
  b=eb.new(n);b.head=h;b.tail=t
  if parent:b.parent=eb[parent]
  return b
 bone('Pelvis',(0,0,.94),(0,0,1.10));bone('Spine',(0,0,1.10),(0,0,1.31),'Pelvis');bone('Chest',(0,0,1.31),(0,0,1.52),'Spine');bone('Neck',(0,0,1.52),(0,0,1.64),'Chest');bone('Head',(0,0,1.64),(0,0,1.88),'Neck')
 for s,sign in [('L',-1),('R',1)]:
  side=[v.co for v in body.data.vertices if v.co.x*sign>.20 and v.co.z>.93];xmax=max(v.x*sign for v in side);wristverts=[v for v in side if v.x*sign>xmax-.075]
  wrist=Vector((sign*(xmax-.025),sum(v.y for v in wristverts)/len(wristverts),sum(v.z for v in wristverts)/len(wristverts)+.025));shoulder=Vector((sign*.175,0,1.48));elbow=shoulder.lerp(wrist,.50);elbow.y-=.025
  bone('UpperArm_'+s,shoulder,elbow,'Chest');bone('Forearm_'+s,elbow,wrist,'UpperArm_'+s);bone('Hand_'+s,wrist,wrist+Vector((sign*.055,0,-.055)),'Forearm_'+s)
  bone('Thigh_'+s,(sign*.10,0,.96),(sign*.11,0,.53),'Pelvis');bone('Shin_'+s,(sign*.11,0,.53),(sign*.11,.01,.12),'Thigh_'+s);bone('Foot_'+s,(sign*.11,.01,.12),(sign*.11,-.16,.065),'Shin_'+s)
 bpy.ops.object.mode_set(mode='OBJECT');bpy.ops.object.select_all(action='DESELECT');body.select_set(True);rig.select_set(True);bpy.context.view_layer.objects.active=rig;bpy.ops.object.parent_set(type='ARMATURE_AUTO')
 # Repair only any unweighted vertices, then limit/normalize for Unity's four-weight skinning.
 for v in body.data.vertices:
  if not v.groups:
   b=min(rig.data.bones,key=lambda b:(v.co-(b.head_local+b.tail_local)*.5).length);g=body.vertex_groups.get(b.name) or body.vertex_groups.new(name=b.name);g.add([v.index],1,'REPLACE')
 bpy.context.view_layer.objects.active=body;bpy.ops.object.vertex_group_limit_total(limit=4);bpy.ops.object.vertex_group_normalize_all(lock_active=False)
 materials([body],'C'+str(idx+1).zfill(2),BASE/'Assets/3d/citizen-npc-pack-1-character-lowpoly-mobile/textures');export(rig,body,key,'Citizen NPC.fbx / '+n)
(REPORT/'Manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf8')
print('COMPLETE',len(manifest['characters']),flush=True)
