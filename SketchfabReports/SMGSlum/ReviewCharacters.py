import bpy,math
from pathlib import Path
from mathutils import Vector
BASE=Path(r'D:/SQL/DUANLON/IslandSurvival3D');REPORT=BASE/'SketchfabReports/SMGSlum'
bpy.ops.wm.read_factory_settings(use_empty=True)
keys=['SMG4','Kaizo','Saiko','Karen','Citizen01','Citizen07','Citizen11','Citizen14']
for i,key in enumerate(keys):
 with bpy.data.libraries.load(str(REPORT/(key+'.blend')),link=False) as (src,dst):
  dst.objects=[n for n in src.objects if n in [key+'_Rig',key+'_Body']];dst.actions=[n for n in src.actions if n.endswith('_Walk')]
 for o in dst.objects:
  if o:o.hide_render=False;bpy.context.scene.collection.objects.link(o)
 rig=next(o for o in dst.objects if o and o.type=='ARMATURE');rig.animation_data_create();rig.animation_data.action=next(a for a in dst.actions if a)
 rig.location=Vector(((i%4)*2.25-3.375,(i//4)*3.2,0))
 # Parent is identity at export; place the body with its rig.
 for o in dst.objects:
  if o and o.type=='MESH':o.parent=rig
scene=bpy.context.scene;scene.frame_set(10);scene.world=bpy.data.worlds.new('ReviewWorld');scene.world.color=(.22,.22,.22)
for at,power in [((2,-6,10),1700),((-5,0,6),1000)]:
 bpy.ops.object.light_add(type='AREA',location=at);o=bpy.context.object;o.data.energy=power;o.data.shape='DISK';o.data.size=8;o.rotation_euler=(Vector((0,1.5,.9))-o.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add(location=(0,-12,6.9));cam=bpy.context.object;cam.rotation_euler=(Vector((0,1.4,.9))-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.type='ORTHO';cam.data.ortho_scale=10;scene.camera=cam
scene.render.resolution_x=1300;scene.render.resolution_y=850;scene.render.resolution_percentage=100;scene.render.filepath=str(REPORT/'walking-review.png');bpy.ops.render.render(write_still=True)
print('Review complete',flush=True)
