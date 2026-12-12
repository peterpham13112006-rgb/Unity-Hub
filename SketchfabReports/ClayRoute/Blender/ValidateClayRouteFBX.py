import bpy,bmesh,json
from pathlib import Path
from mathutils import Vector,Matrix
out=Path(__file__).resolve().parent
results=[]
for file in sorted((out/"Exports").glob("*.fbx")):
    bpy.ops.object.select_all(action="SELECT");bpy.ops.object.delete(use_global=False)
    bpy.ops.import_scene.fbx(filepath=str(file),use_custom_normals=True)
    origin=bpy.data.objects.get("U_Origin")
    up=bpy.data.objects.get("U_Up")
    bow=bpy.data.objects.get("U_Bow")
    assert origin and up and bow,"Missing exact basis markers: "+file.name
    o=origin.matrix_world.translation
    u=up.matrix_world.translation-o
    b=bow.matrix_world.translation-o
    right=b.cross(u).normalized()
    # Coordinates in X-right, Y-up, Z-bow, directly matching the Unity installer contract.
    def canonical(p):
        d=p-o
        return (d.dot(right),d.dot(u.normalized()),d.dot(b.normalized()))
    meshes=[x for x in bpy.context.scene.objects if x.type=="MESH"]
    vertices=[canonical(ob.matrix_world@v.co) for ob in meshes for v in ob.data.vertices]
    lo=[min(v[i] for v in vertices) for i in range(3)]
    hi=[max(v[i] for v in vertices) for i in range(3)]
    bad=[]
    for ob in meshes:
        bm=bmesh.new();bm.from_mesh(ob.data)
        if any(not e.is_manifold for e in bm.edges):bad.append(ob.name)
        bm.free()
    note=bpy.data.objects.get("NoteAnchor")
    entry={"file":file.name,"mesh_count":len(meshes),"unit_up_length":u.length,"unit_bow_length":b.length,"basis_orthogonality":u.normalized().dot(b.normalized()),"bounds_min_unity":lo,"bounds_max_unity":hi,"dimensions_unity":[hi[i]-lo[i] for i in range(3)],"unclosed_meshes":bad,"non_mesh_objects":[o.name for o in bpy.context.scene.objects if o.type not in {"MESH","EMPTY"}],"note_anchor_unity":canonical(note.matrix_world.translation) if note else None,"material_names":sorted({m.name.split('.')[0] for ob in meshes for m in ob.data.materials})}
    assert abs(u.length-1)<.0001 and abs(b.length-1)<.0001,"FBX marker units changed"
    assert abs(u.normalized().dot(b.normalized()))<.0001,"Marker basis not orthogonal"
    assert not bad,"Nonmanifold solid production mesh: "+str(bad)
    assert not entry["non_mesh_objects"],"Lights/cameras/other assets leaked into FBX"
    if file.stem.startswith("FlatStone"):
        assert abs(hi[1])<.00001 and -.125<lo[1]<-.11,"Stone top/bottom contract wrong"
    if file.stem=="AbandonedWatchHut":assert note is not None,"Missing actual table note anchor"
    results.append(entry)
(out/"FBXValidation.json").write_text(json.dumps({"passed":True,"assets":results},indent=2),encoding="utf-8")
print("CLAY_FBX_VALIDATION_PASSED",json.dumps(results))
