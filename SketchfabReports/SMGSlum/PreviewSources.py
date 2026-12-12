import bpy,math,json
from pathlib import Path
from mathutils import Vector
BASE=Path(r'D:/SQL/DUANLON/IslandSurvival3D')
def camera(at,target,ortho):
 scene=bpy.context.scene
 bpy.ops.object.camera_add(location=at);cam=bpy.context.object;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.type='ORTHO';cam.data.ortho_scale=ortho;scene.camera=cam
 for position,power,size in [((0,-6,9),1700,8),((5,3,7),900,6)]:
  bpy.ops.object.light_add(type='AREA',location=position);lamp=bpy.context.object;lamp.data.energy=power;lamp.data.shape='DISK';lamp.data.size=size;lamp.rotation_euler=(Vector(target)-lamp.location).to_track_quat('-Z','Y').to_euler()
 scene.world=bpy.data.worlds.new('Preview World');scene.world.color=(.28,.28,.28);scene.render.resolution_x=1100;scene.render.resolution_y=650;scene.render.resolution_percentage=100;scene.render.image_settings.file_format='PNG';scene.render.film_transparent=False
 scene.render.filepath=str(BASE/'SketchfabReports/SMGSlum/citizen-source.png');bpy.ops.render.render(write_still=True)
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(BASE/'Assets/3d/citizen-npc-pack-1-character-lowpoly-mobile/source/Citizen NPC.fbx'))
for im in bpy.data.images:
 if im.packed_file:continue
 found=BASE/'Assets/3d/citizen-npc-pack-1-character-lowpoly-mobile/textures'/Path(im.filepath).name
 if found.exists():im.filepath=str(found);im.reload()
camera((0,-13,5.5),(0,-.5,.95),12)
d=json.loads((BASE/'SketchfabReports/SMGSlum/SourceAudit.json').read_text())
for key in ['smg','citizen','slum']:
 m=d[key]['meshes'];print(key,'bounds',[[min(o['bounds'][i][0] for o in m),max(o['bounds'][i][1] for o in m)] for i in range(3)],'vertices',sum(o['verts'] for o in m),flush=True)
print('slum textures',[(m['name'],[(i['name'],i['packed'],i['path']) for i in m['images'][:1]]) for m in d['slum']['materials']],flush=True)

