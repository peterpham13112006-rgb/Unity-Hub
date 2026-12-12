import bpy,json,math
from pathlib import Path
BASE=Path(r'D:/SQL/DUANLON/IslandSurvival3D');REPORT=BASE/'SketchfabReports/SMGSlum';OUT=REPORT/'Motion';OUT.mkdir(exist_ok=True)
def pose(m):
 p,q,s=m.decompose()
 return {'p':{'x':round(p.x,7),'y':round(p.y,7),'z':round(p.z,7)},'q':{'x':round(q.x,7),'y':round(q.y,7),'z':round(q.z,7),'w':round(q.w,7)}}
manifest=json.loads((REPORT/'Manifest.json').read_text())
for info in manifest['characters']:
 key=info['key'];bpy.ops.wm.open_mainfile(filepath=str(REPORT/(key+'.blend')));rig=bpy.data.objects[key+'_Rig'];scene=bpy.context.scene
 bones=sorted(rig.data.bones,key=lambda b:len(b.parent_recursive));data={'key':key,'bones':[dict(name=b.name,**pose(rig.matrix_world@b.matrix_local)) for b in bones],'clips':[]}
 for state in ['Idle','Walk','Run','Jump','Swim']:
  action=bpy.data.actions[key+'_'+state];rig.animation_data.action=action;frames=[];start,end=[int(x) for x in action.frame_range]
  fps=scene.render.fps/scene.render.fps_base
  for f in range(start,end+1):
   scene.frame_set(f);deps=bpy.context.evaluated_depsgraph_get();evaluated=rig.evaluated_get(deps)
   frames.append({'time':round((f-start)/fps,7),'poses':[pose(evaluated.matrix_world@evaluated.pose.bones[b.name].matrix) for b in bones]})
  data['clips'].append({'name':state,'frames':frames})
 (OUT/(key+'.json')).write_text(json.dumps(data,separators=(',',':')),encoding='utf8');print('MOTION_EXPORTED',key,flush=True)
print('ALL_MOTION_READY',flush=True)
