import bpy,json
from pathlib import Path
from mathutils import Vector
BASE=Path(r'D:/SQL/DUANLON/IslandSurvival3D')
result={}
for label,file in [('npc','SketchfabReports/NPCVariety/NPCWardrobe.blend'),('hero','SketchfabReports/HeroLink/IslandLinkProduction.blend')]:
 bpy.ops.wm.open_mainfile(filepath=str(BASE/file))
 result[label]={'rigs':[],'meshes':[]}
 for rig in [o for o in bpy.data.objects if o.type=='ARMATURE']:
  result[label]['rigs'].append({'name':rig.name,'bones':len(rig.data.bones),'head':{n:list(rig.data.bones[n].head_local) for n in ['Head','Neck','Chest'] if n in rig.data.bones}})
 for obj in [o for o in bpy.data.objects if o.type=='MESH' and ('Wardrobe' in o.name or 'Body' in o.name or o.name.startswith('Mt_')) and not o.name.endswith('_Far')]:
  points=[obj.matrix_world@Vector(c) for c in obj.bound_box]
  result[label]['meshes'].append({'name':obj.name,'parent':obj.parent.name if obj.parent else None,'verts':len(obj.data.vertices),'bounds':[[min(v[i] for v in points),max(v[i] for v in points)] for i in range(3)],'mats':[m.name for m in obj.data.materials],'groups':len(obj.vertex_groups)})
(BASE/'SketchfabReports/NPCLineage/ModelAudit.json').write_text(json.dumps(result,indent=2),encoding='utf8')
print('Model audit saved')
