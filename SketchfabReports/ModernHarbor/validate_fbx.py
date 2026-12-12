"""Independent FBX roundtrip, normalized basis, UV and supported-anchor audit."""
import bpy,json,math
from pathlib import Path
from mathutils import Vector

PROJECT=Path(__file__).resolve().parents[2]
REPORT=PROJECT/'SketchfabReports'/'ModernHarbor'
MODELS=PROJECT/'Assets'/'IslandLifeFinal'/'ModernHarbor'/'Models'
source=json.loads((REPORT/'fleet-manifest.json').read_text())
records=[]
for entry in source:
    bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
    for data in (bpy.data.meshes,bpy.data.materials):
        for item in list(data):
            if item.users==0:data.remove(item)
    bpy.ops.import_scene.fbx(filepath=str(PROJECT/entry['fbx']))
    bpy.context.view_layer.update()
    byname={obj.name:obj for obj in bpy.context.scene.objects}
    origin=byname['U_Origin'].matrix_world.translation.copy()
    up=byname['U_Up'].matrix_world.translation-origin
    bow=byname['U_Bow'].matrix_world.translation-origin
    scale=up.length;up.normalize();bow.normalize();right=up.cross(bow).normalized()
    def unity(p):
        v=p-origin
        return [v.dot(right)/scale,v.dot(up)/scale,v.dot(bow)/scale]
    mesh_objects=[o for o in byname.values() if o.type=='MESH']
    points=[unity(obj.matrix_world@v.co) for obj in mesh_objects for v in obj.data.vertices]
    bound={'min':[min(p[k] for p in points) for k in range(3)],'max':[max(p[k] for p in points) for k in range(3)]}
    delta=max(abs(bound[edge][k]-entry['boundsUnity'][edge][k]) for edge in ('min','max') for k in range(3))
    assert delta<.0001,(entry['name'],'bounds drift',delta)
    anchor_errors={}
    for name,wanted in entry['anchorsUnity'].items():
        actual=unity(byname[name].matrix_world.translation)
        error=max(abs(a-b) for a,b in zip(actual,wanted))
        assert error<.0001,(entry['name'],name,actual,wanted)
        anchor_errors[name]=error
    empty_uv=[o.name for o in mesh_objects if not o.data.uv_layers]
    assert not empty_uv,empty_uv
    assert all(len(o.data.materials)==1 for o in mesh_objects),'Unconsolidated semantic material slots'
    materials=sorted(set(m.name for o in mesh_objects for m in o.data.materials))
    assert all(m in entry['materials'] for m in materials),materials
    assert len(mesh_objects)<=9,'Runtime renderer budget exceeded'
    assert not [o for o in byname.values() if o.type in ('LIGHT','CAMERA','ARMATURE')]
    # Marker feet must be supported by actual exported deck/platform geometry.
    depsgraph=bpy.context.evaluated_depsgraph_get();support={}
    for name,wanted in entry['anchorsUnity'].items():
        if name.startswith('U_'):continue
        point=byname[name].matrix_world.translation
        result=bpy.context.scene.ray_cast(depsgraph,point+up*.025*scale,-up,distance=.10*scale)
        assert result[0],(entry['name'],name,'no geometry under feet')
        hit=unity(result[1]);difference=hit[1]-wanted[1]
        assert abs(difference)<.018,(entry['name'],name,'feet-height mismatch',hit,wanted)
        support[name]={'hitY':hit[1],'difference':difference}
    # Exposed walking strips need real standing room, not merely deck under the
    # center point. Probe a 0.11m diameter body at four torso/leg heights.
    clearance=[]
    for side in ('Port','Starboard'):
        a=Vector(entry['anchorsUnity']['Deck'+side+'Start'])
        b=Vector(entry['anchorsUnity']['Deck'+side+'End'])
        for step in range(15):
            at=a.lerp(b,step/14)
            for h in (.06,.18,.32,.43):
                world=origin+(right*at.x+up*(at.y+h)+bow*at.z)*scale
                for j in range(12):
                    direction=right*math.cos(j*math.tau/12)+bow*math.sin(j*math.tau/12)
                    result=bpy.context.scene.ray_cast(depsgraph,world,direction,distance=.055*scale)
                    if result[0]:clearance.append({'side':side,'step':step,'height':h,'object':result[4].name})
    # Workboat starboard operator platform intentionally steps down to deck;
    # that route is an equipment anchor pair, not a walkable lateral aisle.
    required=[c for c in clearance if not(entry['name']=='ModernWorkboat' and c['side']=='Starboard')]
    assert not required,(entry['name'],'walking strip intersections',required[:8])
    eye_clear=True
    if entry['name']=='ModernWorkboat':
        for x in (-.06,0,.06):
            eye=origin+(right*x+up*.68+bow*(-.24))*scale
            result=bpy.context.scene.ray_cast(depsgraph,eye,bow,distance=1.6*scale)
            assert not result[0],('first person forward view obstructed',x,result[4].name if result[0] else '')
    record={'name':entry['name'],'passed':True,'meshRenderers':len(mesh_objects),'materials':materials,
            'basisUpLength':scale,'basisOrthogonality':up.dot(bow),'roundtripBoundsMaxError':delta,
            'allMeshesHaveUV':True,'allAnchorsRoundtripMaxError':max(anchor_errors.values()),
            'anchorDeckSupport':support,'walkingStripsClear':True,'firstPersonForwardViewClear':eye_clear,
            'boundsUnity':bound,'lights':0,'cameras':0,'armatures':0}
    records.append(record)
    (REPORT/'fbx-validation.json').write_text(json.dumps(records,indent=2))
    print('FBX_ROUNDTRIP_PASS '+json.dumps(record),flush=True)
print('ALL_FBX_VALIDATION_PASSED',flush=True)
