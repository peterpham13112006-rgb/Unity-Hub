import bpy,json
from pathlib import Path
out=Path(__file__).resolve().parent
rows=[]
for f in sorted((out/'Exports').glob('*.fbx')):
 bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
 bpy.ops.import_scene.fbx(filepath=str(f))
 meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
 missing=[o.name for o in meshes if not o.data.uv_layers or len(o.data.uv_layers.active.data)!=len(o.data.loops)]
 rows.append({'file':f.name,'meshes':len(meshes),'meshesWithUV':len(meshes)-len(missing),'missingUV':missing})
report={'passed':all(not x['missingUV'] for x in rows),'assets':rows}
(out/'UVValidation.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print(json.dumps(report))
