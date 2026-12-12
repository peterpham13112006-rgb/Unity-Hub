import bpy,math,json,os
from pathlib import Path
from mathutils import Vector,Quaternion
BASE=Path(r'D:/SQL/DUANLON/IslandSurvival3D')
OUT=BASE/'Assets/IslandLifeFinal/HeroLink'
for folder in ['Models','Textures','Materials','Prefabs']:(OUT/folder).mkdir(parents=True,exist_ok=True)
rig=bpy.data.objects['Armature'];meshes=[o for o in bpy.data.objects if o.type=='MESH' and o.name.startswith('Mt_')]
# Bỏ parent trung gian nhưng giữ nguyên world matrix và skin từ GLB.
for o in meshes+[rig]:
 w=o.matrix_world.copy();o.parent=None;o.matrix_world=w
bpy.ops.object.select_all(action='DESELECT')
for o in meshes+[rig]:o.select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
points=[o.matrix_world@Vector(c) for o in meshes for c in o.bound_box]
low=min(p.z for p in points);high=max(p.z for p in points);factor=1.90/(high-low)
for o in meshes+[rig]:o.scale=(factor,)*3;o.location.z=-low*factor
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
rig.name='IslandLinkRig'
for o in meshes:o.parent=rig;o.matrix_parent_inverse=rig.matrix_world.inverted()
cutouts=['AlphaMask','Eyebrow','Eyelashes','Feather','Hairs','Shield']
manifest=[]
for index,m in enumerate([m for m in bpy.data.materials if any(m==x for o in meshes for x in o.data.materials)]):
 bsdf=next((n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED'),None)
 imageNode=next((n for n in m.node_tree.nodes if n.type=='TEX_IMAGE' and n.image),None)
 if imageNode:
  im=imageNode.image;im.filepath_raw=str(OUT/'Textures'/f'{index:02d}_{m.name}.png');im.file_format='PNG';im.save()
  alpha=any(s in m.name for s in cutouts)
  if bsdf:
   bsdf.inputs['Roughness'].default_value=.68 if 'Eye_Inner' not in m.name else .25
   if alpha:m.node_tree.links.new(imageNode.outputs['Alpha'],bsdf.inputs['Alpha'])
  manifest.append({'name':m.name,'texture':f'{index:02d}_{m.name}.png','cutout':alpha})
  if alpha:
   try:m.surface_render_method='DITHERED'
   except (TypeError,AttributeError):pass
# LOD xa giữ trọng số gốc; không remesh hoặc gán xương lại.
lods=[]
for o in meshes:
 lo=o.copy();lo.data=o.data.copy();bpy.context.collection.objects.link(lo);lo.name=o.name+'_Far'
 bpy.ops.object.select_all(action='DESELECT');lo.select_set(True);bpy.context.view_layer.objects.active=lo
 dec=lo.modifiers.new('LOD xa giữ skin','DECIMATE');dec.ratio=.30 if 'Hairs' in o.name else .58
 for _ in range(len(lo.modifiers)-1):bpy.ops.object.modifier_move_up(modifier=dec.name)
 bpy.ops.object.modifier_apply(modifier=dec.name);lods.append(lo)
rest={b.name:b.matrix_local.to_quaternion() for b in rig.data.bones}
def delta(name,axis,angle):
 if name not in rig.pose.bones:return
 r=rest[name];rig.pose.bones[name].rotation_quaternion=r.inverted()@Quaternion(axis,angle)@r
def arms(side,base,swing,bend):
 name=side+' arm';r=rest[name];q=Quaternion((1,0,0),swing)@Quaternion((0,1,0),base)
 rig.pose.bones[name].rotation_quaternion=r.inverted()@q@r
 # Trục gập khuỷu sau khi đưa tay từ A pose xuống tư thế nghỉ.
 hinge=Quaternion((0,1,0),base).inverted()@Vector((1,0,0));delta(side+' elbow',hinge,bend)
for p in rig.pose.bones:p.rotation_mode='QUATERNION'
animated=['Hips','Spine','Chest','Neck','Head']+[side+' '+part for side in ['Left','Right'] for part in ['arm','elbow','wrist','leg','knee','ankle','toe']]
rig.animation_data_create();bpy.context.scene.render.fps=30
for state,length in [('Idle',72),('Walk',40),('Run',28),('Jump',42),('Swim',48)]:
 action=bpy.data.actions.new('Link_'+state);action.use_fake_user=True;rig.animation_data.action=action
 for frame in range(1,length+1):
  t=(frame-1)/(length-1);phase=t*math.tau
  for p in rig.pose.bones:p.rotation_quaternion=(1,0,0,0);p.location=(0,0,0);p.scale=(1,1,1)
  for side,sgn,offset in [('Left',1,0),('Right',-1,math.pi)]:
   a=math.sin(phase+offset);base=sgn*math.radians(42);swing=0;bend=-.10
   if state in ['Walk','Run']:
    amp=.42 if state=='Walk' else .68
    delta(side+' leg',(1,0,0),-a*amp);knee=.10+max(0,-a)*(.55 if state=='Walk' else .95)
    delta(side+' knee',(1,0,0),knee);delta(side+' ankle',(1,0,0),a*amp*.55-knee*.55)
    swing=a*(.32 if state=='Walk' else .60);bend=-.17-(.15 if state=='Walk' else .50)*max(0,a)
   elif state=='Jump':
    jump=math.sin(math.pi*t);delta(side+' leg',(1,0,0),-.32*jump);delta(side+' knee',(1,0,0),.70*jump);delta(side+' ankle',(1,0,0),-.30*jump);swing=-.85*jump;bend=-.25*jump
   elif state=='Swim':
    delta(side+' leg',(1,0,0),a*.23);delta(side+' knee',(1,0,0),max(0,-a)*.25);swing=-1.30+a*.35;base=sgn*.48;bend=-.28
   else:swing=math.sin(phase)*.012
   arms(side,base,swing,bend)
  if state=='Swim':delta('Hips',(1,0,0),1.18)
  else:
   delta('Chest',(1,0,0),math.sin(phase)*.012)
   rig.pose.bones['Hips'].location=rest['Hips'].inverted()@Vector((0,0,abs(math.sin(phase))*(.013 if state=='Walk' else .022 if state=='Run' else .002)))
  for name in animated:
   p=rig.pose.bones[name];p.keyframe_insert(data_path='rotation_quaternion',frame=frame,group=name)
   if name=='Hips':p.keyframe_insert(data_path='location',frame=frame,group=name)
rig.animation_data.action=None
for p in rig.pose.bones:p.rotation_quaternion=(1,0,0,0);p.location=(0,0,0)
bpy.ops.object.select_all(action='DESELECT')
for o in [rig]+meshes+lods:o.select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.fbx(filepath=str(OUT/'Models/IslandLinkAnimated.fbx'),use_selection=True,add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=True,bake_anim_use_all_bones=False,bake_anim_use_nla_strips=False,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_ALL',path_mode='AUTO')
(BASE/'SketchfabReports/HeroLink/Materials.json').write_text(json.dumps({'materials':manifest,'height':1.90,'boneCount':len(rig.data.bones),'highTriangles':sum(len(o.data.loop_triangles) for o in meshes)},indent=2))
# Duyệt hình thật từ Blender bằng tư thế Idle và một góc nhìn cận.
rig.animation_data.action=bpy.data.actions['Link_Idle'];bpy.context.scene.frame_set(1)
for o in lods:o.hide_render=True
for o in list(bpy.data.objects):
 if o.type=='MESH' and o not in meshes+lods:o.hide_render=True
scene=bpy.context.scene
try:scene.render.engine='BLENDER_EEVEE'
except TypeError:pass
scene.render.resolution_x=700;scene.render.resolution_y=900;scene.render.resolution_percentage=100
world=bpy.data.worlds.new('HeroReviewWorld');scene.world=world;world.use_nodes=True;world.node_tree.nodes.get('Background').inputs[0].default_value=(.12,.15,.17,1);world.node_tree.nodes.get('Background').inputs[1].default_value=.45
for name,at,energy,size in [('Key',(3,-4,5),350,4),('Fill',(-3,-2,3),180,3),('Rim',(0,3,4),250,3)]:
 data=bpy.data.lights.new(name,'AREA');data.energy=energy;data.shape='DISK';data.size=size;ob=bpy.data.objects.new(name,data);scene.collection.objects.link(ob);ob.location=at;ob.rotation_euler=(Vector((0,0,1))-ob.location).to_track_quat('-Z','Y').to_euler()
data=bpy.data.cameras.new('ReviewCamera');cam=bpy.data.objects.new('ReviewCamera',data);scene.collection.objects.link(cam);cam.location=(2,-4.2,1.8);cam.rotation_euler=(Vector((0,0,1.02))-cam.location).to_track_quat('-Z','Y').to_euler();data.type='ORTHO';data.ortho_scale=2.25;scene.camera=cam
scene.render.filepath=str(BASE/'SketchfabReports/HeroLink/blender-idle.png');bpy.ops.render.render(write_still=True)
bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'SketchfabReports/HeroLink/IslandLinkProduction.blend'))
print('Exported rig:',len(rig.data.bones),'materials',len(manifest),'actions',[a.name for a in bpy.data.actions])
