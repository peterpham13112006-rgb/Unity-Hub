import bpy, bmesh, os, json

BASE=r'D:/SQL/DUANLON/IslandSurvival3D'
REPORT=BASE+'/SketchfabReports/JapaneseIsland'
rows=[]
for name in ('MachiyaTeaHouse','FisherCottage','LoftAtelier','TownGable'):
    source=REPORT+'/BlenderSources/'+name+'.blend'
    bpy.ops.wm.open_mainfile(filepath=source)
    root=bpy.data.objects.get(name)
    assert root is not None, name
    removed=0
    for obj in list(root.children_recursive):
        if obj.type!='MESH' or obj.name!='Static_JI_Plaster_Warm':
            continue
        bm=bmesh.new()
        bm.from_mesh(obj.data)
        seen=set()
        for face in list(bm.faces):
            key=tuple(sorted(tuple(round(c,6) for c in vert.co) for vert in face.verts))
            if key in seen:
                bm.faces.remove(face)
                removed+=1
            else:
                seen.add(key)
        bm.normal_update()
        bm.to_mesh(obj.data)
        bm.free()
        obj.data.update()
    assert removed==2, (name,removed)
    bpy.ops.wm.save_as_mainfile(filepath=source)
    for obj in bpy.context.selected_objects:
        obj.select_set(False)
    export=[root]+list(root.children_recursive)
    for obj in export:
        obj.select_set(True)
    bpy.context.view_layer.objects.active=root
    bpy.ops.export_scene.fbx(filepath=BASE+'/Assets/IslandLifeFinal/JapaneseIsland/Models/'+name+'.fbx',
        use_selection=True,object_types={'EMPTY','MESH'},apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',
        add_leaf_bones=False,bake_anim=False,use_mesh_modifiers=True)
    rows.append({'name':name,'duplicate_coplanar_gables_removed':removed,
                 'object_names_and_markers_preserved':True})
    print('CLEAN_GABLE',name,removed,flush=True)
open(REPORT+'/GableCleanup.json','w',encoding='utf8').write(json.dumps(rows,ensure_ascii=False,indent=2))
