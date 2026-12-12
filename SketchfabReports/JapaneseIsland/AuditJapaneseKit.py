import bpy,json,os
from mathutils import Vector
BASE='D:/SQL/DUANLON/IslandSurvival3D/SketchfabReports/JapaneseIsland'
report=[]
for name,W,D in [('MachiyaTeaHouse',4.6,4.4),('FisherCottage',4.2,3.8),('LoftAtelier',4.8,4.8),('TownGable',4.2,4.3)]:
    bpy.ops.wm.open_mainfile(filepath=BASE+'/BlenderSources/'+name+'.blend')
    bpy.context.view_layer.update()
    colliders=[o for o in bpy.data.objects if o.type=='MESH' and o.name.startswith('COL_') and 'DoorLeaf' not in o.name]
    def occupied(point):
        v=Vector(point);result=[]
        for o in colliders:
            local=o.matrix_world.inverted()@v
            lo=[min(p[a] for p in o.bound_box) for a in range(3)]
            hi=[max(p[a] for p in o.bound_box) for a in range(3)]
            if all(lo[a]+.0001<local[a]<hi[a]-.0001 for a in range(3)):result.append(o.name)
        return result
    checks={}
    for z in (.30,1.,1.85):
        for x in (-.40,0,.40):checks['door_'+str((x,z))]=occupied((x,0,z))
    for x in (-1.4,1.4):checks['front_window_'+str(x)]=occupied((x,0,1.45))
    for x in (-W/2,W/2):checks['side_window_'+str(x)]=occupied((x,D/2,1.45))
    checks['back_window']=occupied((0,D,1.45))
    markers={k:list(bpy.data.objects[k].matrix_world.translation) for k in ('DoorThreshold','DoorOutside','RoomCenter','DoorHinge')}
    failed={k:v for k,v in checks.items() if v}
    report.append({'name':name,'aperture_checks':len(checks),'blocked_checks':failed,'markers':markers,'passed':not failed})
open(BASE+'/ApertureAudit.json','w',encoding='utf-8').write(json.dumps(report,indent=2))
print('APERTURE_AUDIT',json.dumps(report))
if any(not row['passed'] for row in report):raise RuntimeError('Aperture collision check failed')
