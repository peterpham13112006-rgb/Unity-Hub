import bpy,json
from pathlib import Path
from mathutils import Vector
BASE=Path(r'D:/SQL/DUANLON/IslandSurvival3D');report={}
sources=[('smg','Assets/3d/smg4-character-pack/source/SMG4 Character Pack.blend'),('citizen','Assets/3d/citizen-npc-pack-1-character-lowpoly-mobile/source/Citizen NPC.fbx'),('slum','Assets/3d/slum-area-village-lowpoly/source/__Geometry (1).fbx')]
for key,path in sources:
 if path.endswith('.blend'):bpy.ops.wm.open_mainfile(filepath=str(BASE/path))
 else:
  bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(BASE/path))
 data={'rigs':[],'meshes':[],'materials':[],'actions':[a.name for a in bpy.data.actions]}
 for rig in [o for o in bpy.data.objects if o.type=='ARMATURE']:
  data['rigs'].append({'name':rig.name,'location':list(rig.location),'rotation':list(rig.rotation_euler),'scale':list(rig.scale),'bones':[{'name':b.name,'head':list(rig.matrix_world@b.head_local),'tail':list(rig.matrix_world@b.tail_local),'parent':b.parent.name if b.parent else None,'deform':b.use_deform} for b in rig.data.bones]})
 for obj in [o for o in bpy.data.objects if o.type=='MESH']:
  pts=[obj.matrix_world@Vector(c) for c in obj.bound_box]
  data['meshes'].append({'name':obj.name,'parent':obj.parent.name if obj.parent else None,'verts':len(obj.data.vertices),'faces':len(obj.data.polygons),'bounds':[[min(p[i] for p in pts),max(p[i] for p in pts)] for i in range(3)],'materials':[m.name if m else None for m in obj.data.materials],'armatures':[m.object.name if m.object else None for m in obj.modifiers if m.type=='ARMATURE'],'groups':[g.name for g in obj.vertex_groups]})
 for m in bpy.data.materials:
  data['materials'].append({'name':m.name,'images':[{'name':n.image.name,'path':n.image.filepath,'packed':n.image.packed_file is not None,'size':list(n.image.size)} for n in m.node_tree.nodes if n.type=='TEX_IMAGE' and n.image] if m.use_nodes else []})
 report[key]=data
 print(key,'rigs',len(data['rigs']),'meshes',len(data['meshes']),'materials',len(data['materials']),'actions',len(data['actions']),flush=True)
(BASE/'SketchfabReports/SMGSlum/SourceAudit.json').write_text(json.dumps(report,indent=2),encoding='utf8')
print('Source audit saved',flush=True)
