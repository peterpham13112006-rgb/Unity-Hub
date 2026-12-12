import bpy,bmesh,json
from pathlib import Path
BASE=Path('D:/SQL/DUANLON/IslandSurvival3D');OUT=BASE/'Assets/IslandLifeFinal/FirstPersonArms';(OUT/'Models').mkdir(parents=True,exist_ok=True)
rig=bpy.data.objects['IslandLinkRig'];rig.animation_data_clear()
for p in rig.pose.bones:p.rotation_quaternion=(1,0,0,0);p.location=(0,0,0);p.scale=(1,1,1)
arm_names=set()
for n in ['Left arm','Right arm']:
 b=rig.data.bones[n];arm_names.add(n);arm_names.update(c.name for c in b.children_recursive)
chosen=[];report=[]
for o in list(bpy.data.objects):
 if o.type!='MESH' or not o.name.startswith('Mt_') or o.name.endswith('_Far') or 'Weapon' in o.name:continue
 group_ids={g.index for g in o.vertex_groups if g.name in arm_names}
 keep={v.index for v in o.data.vertices if sum(g.weight for g in v.groups if g.group in group_ids)>.60}
 if len(keep)<3:continue
 mesh=o.data.copy();copy=o.copy();copy.data=mesh;bpy.context.collection.objects.link(copy);copy.name=o.name+'_FPS'
 bm=bmesh.new();bm.from_mesh(mesh);bm.verts.ensure_lookup_table();bmesh.ops.delete(bm,geom=[v for v in bm.verts if v.index not in keep],context='VERTS');bm.to_mesh(mesh);bm.free();mesh.update()
 if len(mesh.polygons)==0:continue
 chosen.append(copy);report.append({'mesh':copy.name,'vertices':len(mesh.vertices),'materials':[m.name for m in mesh.materials]})
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True)
for o in chosen:o.hide_set(False);o.hide_render=False;o.select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.fbx(filepath=str(OUT/'Models/LinkFirstPersonArms.fbx'),use_selection=True,add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_ALL')
(BASE/'SketchfabReports/FirstPersonArms/Meshes.json').write_text(json.dumps(report,indent=2))
bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'SketchfabReports/FirstPersonArms/LinkFirstPersonArms.blend'))
print('Arm meshes',report)
