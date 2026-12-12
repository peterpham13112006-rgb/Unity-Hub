"""Original route props, built in Blender metres (X right, Y bow, Z up).
FBX marker basis, rather than exporter assumptions, defines Unity X/Y/Z.
No external models, paid services, humanoids, or collider meshes are used.
"""
import bpy
import json
import math
import random
from pathlib import Path
from mathutils import Vector

OUT = Path(__file__).resolve().parent
EXPORT = OUT / "Exports"
EXPORT.mkdir(parents=True, exist_ok=True)
bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete(use_global=False)
for collection in list(bpy.data.collections):
    if collection.name != "Collection": bpy.data.collections.remove(collection)
scene = bpy.context.scene
scene.unit_settings.system = "METRIC"
scene.unit_settings.scale_length = 1
random.seed(12112026)

def material(name, color, roughness=.85, metal=0):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*color, 1)
    m.use_nodes = True
    shader = m.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Base Color"].default_value = (*color, 1)
    shader.inputs["Roughness"].default_value = roughness
    shader.inputs["Metallic"].default_value = metal
    # Preview relief only. Unity installer maps these semantic materials to existing PBR assets.
    if name in {"WoodWeathered", "WoodCut", "StoneDry", "StoneWet", "Roof"}:
        nodes = m.node_tree.nodes
        tex = nodes.new("ShaderNodeTexNoise")
        tex.inputs["Scale"].default_value = 24 if name.startswith("Stone") else 9
        tex.inputs["Detail"].default_value = 3
        coord = nodes.new("ShaderNodeTexCoord")
        mapping = nodes.new("ShaderNodeVectorMath")
        mapping.operation = "MULTIPLY"
        mapping.inputs[1].default_value = (1, 30, 5) if name.startswith("Wood") else (1, 1, 1)
        m.node_tree.links.new(coord.outputs["Generated"], mapping.inputs[0])
        m.node_tree.links.new(mapping.outputs[0], tex.inputs["Vector"])
        bump = nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value = .19
        bump.inputs["Distance"].default_value = .008 if name.startswith("Stone") else .002
        m.node_tree.links.new(tex.outputs["Fac"], bump.inputs["Height"])
        m.node_tree.links.new(bump.outputs["Normal"], shader.inputs["Normal"])
    return m

M = {
    "WoodWeathered": material("WoodWeathered", (.24, .215, .17)),
    "WoodCut": material("WoodCut", (.36, .29, .205)),
    "StoneDry": material("StoneDry", (.37, .37, .32)),
    "StoneWet": material("StoneWet", (.14, .18, .17), .4),
    "Moss": material("Moss", (.19, .245, .105)),
    "Iron": material("Iron", (.105, .105, .09), .65, .65),
    "Roof": material("Roof", (.16, .155, .13)),
    "Paper": material("Paper", (.69, .62, .43), .97),
}
assets = {}

def asset(name):
    col = bpy.data.collections.new(name)
    scene.collection.children.link(col)
    root = bpy.data.objects.new(name + "_Root", None)
    col.objects.link(root)
    root["source"] = "Original Blender procedural mesh, ClayRoute 2026-12-11"
    root["canonical_basis"] = "U_Origin origin; U_Up Unity +Y; U_Bow Unity +Z; marker distances=1 metre"
    for label, p in [("U_Origin", (0, 0, 0)), ("U_Up", (0, 0, 1)), ("U_Bow", (0, 1, 0))]:
        marker = bpy.data.objects.new(name + "__" + label, None)
        col.objects.link(marker)
        marker.parent = root
        marker.location = p
        marker.empty_display_type = "PLAIN_AXES"
        marker.empty_display_size = .065
        marker["unity_marker"] = label
    assets[name] = (col, root)
    return col, root

def add_mesh(name, vertices, faces, mat, col, root, bevel=0):
    mesh = bpy.data.meshes.new(name + "_Mesh")
    mesh.from_pydata(vertices, [], faces)
    mesh.materials.append(M[mat])
    mesh.update()
    ob = bpy.data.objects.new(name, mesh)
    col.objects.link(ob)
    ob.parent = root
    if bevel:
        mod = ob.modifiers.new("Worn solid edges", "BEVEL")
        mod.width = bevel
        mod.segments = 2
        mod.affect = "EDGES"
        mod = ob.modifiers.new("Weighted face normals", "WEIGHTED_NORMAL")
        mod.keep_sharp = True
    return ob

def box(name, center, size, mat, col, root, bevel=.004, rz=0):
    x, y, z = [s / 2 for s in size]
    vertices = [(a*x, b*y, c*z) for a,b,c in [(-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1),(-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1)]]
    ob = add_mesh(name, vertices, [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)], mat, col, root, bevel)
    ob.location = center
    ob.rotation_euler.z = rz
    return ob

def beam_between(name, a, b, width, depth, mat, col, root, bevel=.004):
    a, b = Vector(a), Vector(b)
    ob = box(name, (a+b)/2, (width, depth, (b-a).length), mat, col, root, bevel)
    ob.rotation_euler = (b-a).to_track_quat("Z", "Y").to_euler()
    return ob

def worn_board(name, center, length, width, thick, mat, col, root, seed, axis="X"):
    rng = random.Random(seed)
    # Actual chipped corners/end grain, with a non-rectangular top and bottom perimeter.
    outline = [(-.5,.0),(-.49,-.38),(-.39,-.5),(.35,-.5),(.50,-.39),(.49,.24),(.41,.49),(-.35,.50),(-.50,.32)]
    ring = [(x*length + rng.uniform(-.012,.009), y*width + rng.uniform(-.004,.004)) for x,y in outline]
    top = [(x,y,0 if n==3 else -rng.uniform(.001,.004)) for n,(x,y) in enumerate(ring)]
    bottom = [(x*.99,y*.99,-thick-rng.uniform(0,.003)) for x,y in ring]
    faces = [tuple(range(len(ring))), tuple(reversed(range(len(ring),2*len(ring))))]
    for n in range(len(ring)):
        k=(n+1)%len(ring)
        faces.append((n,k,k+len(ring),n+len(ring)))
    ob = add_mesh(name, top+bottom, faces, mat, col, root, .002)
    ob.location = center
    if axis == "Y": ob.rotation_euler.z = math.pi/2
    return ob

def nail(name, p, col, root):
    bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=.007, depth=.003, location=p)
    ob=bpy.context.object
    for c in list(ob.users_collection): c.objects.unlink(ob)
    col.objects.link(ob)
    ob.name=name
    ob.parent=root
    ob.data.materials.append(M["Iron"])

def stone(name, sx, sy, thick, seed, col, root, origin=(0,0,0)):
    rng=random.Random(seed)
    n=11
    angles=[2*math.pi*i/n for i in range(n)]
    radii=[rng.uniform(.86,1) for _ in angles]
    # Broad level tread, worn chamfer, and a darker closed underside. Top is exactly zero.
    rings=[]
    for scale,z in [(.78,0),(1,-.023),(.98,-thick*.73),(.76,-thick)]:
        rings.append([(math.cos(a)*sx*.5*r*scale, math.sin(a)*sy*.5*r*scale, z) for a,r in zip(angles,radii)])
    vs=[p for ring in rings for p in ring]
    lo=[min(p[i] for p in vs) for i in range(2)]
    hi=[max(p[i] for p in vs) for i in range(2)]
    vs=[((x-(lo[0]+hi[0])*.5)*sx/(hi[0]-lo[0]),(y-(lo[1]+hi[1])*.5)*sy/(hi[1]-lo[1]),z) for x,y,z in vs]
    faces=[tuple(range(n))]
    for layer in range(3):
        for i in range(n):
            j=(i+1)%n
            faces.append((layer*n+i,layer*n+j,(layer+1)*n+j,(layer+1)*n+i))
    faces.append(tuple(reversed(range(3*n,4*n))))
    ob=add_mesh(name,vs,faces,"StoneDry",col,root,.004)
    ob.data.materials.append(M["StoneWet"])
    ob.data.materials.append(M["Moss"])
    for face in ob.data.polygons:
        face.material_index=1 if face.index>=1+2*n else 0
        if 1<=face.index<1+n and face.index%7==seed%7: face.material_index=2
    ob.location=origin
    return ob

# Bridge: eleven individual thick, uneven, eroded cross planks over two structural stringers.
col,root=asset("ErodedBridge")
for j in range(11):
    y=-.55+j*.11
    length=.60-random.uniform(0,.045)
    worn_board("Bridge_Deck_%02d"%j,(random.uniform(-.007,.007),y,0),length,.096,.052,"WoodWeathered" if j%4 else "WoodCut",col,root,100+j)
    for x in [-.21,.21]: nail("Bridge_IronPeg_%02d_%s"%(j,"L" if x<0 else "R"),(x,y,-.0005),col,root)
    if j in [1,4,7,9]:
        # Thin dark solid slits on the tread read as lengthwise weathering without spikes or floating parts.
        box("Bridge_WeatherSplit_%02d"%j,(random.uniform(-.08,.08),y-.014,.0002),(.18,.0025,.0008),"Iron",col,root,0,random.uniform(-.045,.045))
for x in [-.235,.235]:
    box("Bridge_MainStringer",(x,0,-.10),(.055,1.18,.10),"WoodWeathered",col,root,.006)
    for y in [-.43,.43]:
        beam_between("Bridge_LowerStilt",(x,y,-.60),(x+.012,y-.008,-.064),.065,.068,"WoodWeathered",col,root,.005)
        box("Bridge_MossWetPost",(x+.003,y,-.48),(.068,.070,.17),"Moss",col,root,.008)
for y in [-.43,.43]:
    beam_between("Bridge_UnderCrossBrace",(-.245,y,-.48),(.245,y,-.14),.036,.034,"WoodCut",col,root,.003)
    beam_between("Bridge_ReverseCrossBrace",(-.245,y,-.14),(.245,y,-.48),.031,.030,"WoodWeathered",col,root,.003)
root["dimensions_unity"]="width .60, length 1.20; deck top 0; stilts -.60; no rails across traversal"

for i,(sx,sy,t,seed) in enumerate([(.46,.52,.12,201),(.45,.53,.115,312),(.48,.50,.12,423)]):
    col,root=asset("FlatStone-%d"%i)
    stone("WornTreadStone_%d"%i,sx,sy,t,seed,col,root)
    root["dimensions_unity"]="approx .46 x .52; level top exactly 0; solid beveled underside -.12"

# Abandoned watch hut. Overall roof footprint 1.2 x 1.2, ridge 1.0 above walking floor.
col,root=asset("AbandonedWatchHut")
for j in range(10):
    worn_board("Hut_Floor_%02d"%j,(0,-.495+j*.11,0),1.10,.105,.045,"WoodWeathered",col,root,500+j)
for x in [-.50,.50]:
    for y in [-.50,.50]: box("Hut_CornerPost",(x,y,.395),(.072,.072,.79),"WoodWeathered",col,root,.007)
for x in [-.50,.50]:
    # Side walls: broken upper slats and uneven lower boards, never across the front entrance.
    for j in range(9):
        y=-.45+j*.112
        high=.73 if j not in [2,6] else .50
        box("Hut_SideWeatheredSlat",(x,y,high*.5),(.034,.096,high),"WoodWeathered" if j%3 else "WoodCut",col,root,.004)
    for z in [.16,.66]: box("Hut_SideRail",(x,0,z),(.052,1.06,.052),"WoodWeathered",col,root,.004)
    beam_between("Hut_DiagonalWallBrace",(x+.023,-.44,.10),(x+.023,.42,.69),.035,.036,"WoodCut",col,root,.003)
for j in range(10):
    x=-.495+j*.11
    # A real rear observation opening, with a few broken partial boards beneath it.
    if -.23<x<.23:
        box("Hut_BackBelowWindow",(x,.50,.19),(.096,.035,.38),"WoodWeathered",col,root,.004)
        box("Hut_BackAboveWindow",(x,.50,.74),(.096,.035,.10),"WoodWeathered",col,root,.004)
    else: box("Hut_BackSlat",(x,.50,.395),(.096,.035,.79),"WoodWeathered",col,root,.004)
for x in [-.325,.325]: box("Hut_OpenDoorJamb",(x,-.51,.37),(.055,.065,.74),"WoodCut",col,root,.004)
box("Hut_OpenDoorHeader",(0,-.51,.775),(.71,.065,.08),"WoodWeathered",col,root,.005)
for x in [-.44,.44]:
    for offset in [-.042,.042]: box("Hut_FrontSideSlat",(x+offset,-.50,.36),(.074,.035,.72),"WoodWeathered",col,root,.004)
for y in [-.51,.51]:
    beam_between("Hut_RoofRafterLeft",(-.59,y,.80),(0,y,.985),.035,.04,"WoodWeathered",col,root,.003)
    beam_between("Hut_RoofRafterRight",(0,y,.985),(.59,y,.80),.035,.04,"WoodWeathered",col,root,.003)
# Each roof half is a closed, thick sagging sheet of individual overlapping timber shingles.
for side in [-1,1]:
    for row in range(5):
        x0=row*.12; x1=min(.60,x0+.145)
        for j in range(8):
            y0=-.60+j*.15; y1=min(.60,y0+.162)
            sag=-.020*math.sin((j+.5)/8*math.pi)
            z0=.997-x0*.31+sag; z1=.997-x1*.31+sag-random.uniform(0,.008)
            vs=[(side*x0,y0,z0),(side*x1,y0,z1),(side*x1,y1,z1),(side*x0,y1,z0)]
            vs += [(x,y,z-.025) for x,y,z in vs]
            ob=add_mesh("Hut_SaggingRoofShingle",vs,[(0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)],"Roof" if j%5 else "WoodWeathered",col,root,.002)
box("Hut_BrokenRidgeCap",(0,-.12,.984),(.05,.79,.027),"WoodCut",col,root,.004)
# A modest study/work table remains inside; the gameplay note attaches to the named anchor.
for x in [-.39,-.10]:
    for y in [.18,.37]: box("Hut_TableLeg",(x,y,.157),(.028,.028,.314),"WoodWeathered",col,root,.003)
worn_board("Hut_NoteTableTop",(-.245,.275,.35),.38,.25,.035,"WoodCut",col,root,701)
for x in [-.38,-.11]: nail("Hut_TableIronPin",(x,.275,.351),col,root)
note=bpy.data.objects.new("NoteAnchor",None)
col.objects.link(note);note.parent=root;note.location=(-.245,.275,.357)
note.empty_display_type="ARROWS";note.empty_display_size=.055
note["purpose"]="Attach clay-route handwritten note here; unobstructed approach from open front -Z in Unity"
# Give the document real closed thickness and a few broad ink strokes visible at player scale.
paper_top=[(-.095,-.065,0),(.078,-.067,.0005),(.095,-.052,.001),(.093,.058,0),(.073,.067,.002),(-.088,.061,.0005),(-.097,.035,.0015),(-.094,-.045,.001)]
paper = add_mesh("Hut_FoundWeatheredNote",paper_top+[(x,y,z-.0012) for x,y,z in paper_top],[tuple(range(8)),tuple(reversed(range(8,16))),*((i,(i+1)%8,(i+1)%8+8,i+8) for i in range(8))],"Paper",col,root)
paper.location=(-.245,.275,.356)
paper.rotation_euler.z=.045
for line in range(4): box("Hut_NoteFadedInk",(-.249,.245+line*.019,.3575),(.105-line*.009,.0018,.0004),"Iron",col,root,0,.045)
box("Hut_NoteRustyRetainingClip",(-.245,.325,.359),(.027,.009,.0025),"Iron",col,root,.001)
box("Hut_MossAtRearFoot",(-.42,.51,.035),(.14,.04,.07),"Moss",col,root,.01)
box("Hut_MossAtRearFoot",(.46,.50,.045),(.07,.045,.09),"Moss",col,root,.01)
root["entrance_clear_width"] = .595
root["entrance_clear_height"] = .735
root["dimensions_unity"]="roof footprint 1.20 x 1.20; ridge <=1.0; floor top0; entrance faces -Z; .595clear width .735clear height"

# Apply production bevels/normals, recalculate winding, and add a simple UV unwrap for reused PBR.
for col,root in assets.values():
    for ob in list(col.objects):
        if ob.type!="MESH":continue
        bpy.context.view_layer.objects.active=ob
        ob.select_set(True)
        for mod in list(ob.modifiers): bpy.ops.object.modifier_apply(modifier=mod.name)
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.mesh.normals_make_consistent(inside=False)
        bpy.ops.uv.smart_project(angle_limit=math.radians(66),island_margin=.02)
        bpy.ops.object.mode_set(mode="OBJECT")
        ob.select_set(False)

summary={"blender_version":bpy.app.version_string,"unit_metres":1,"basis":"Blender +X right,+Y bow,+Z up; normalize FBX using exact U_Origin/U_Up/U_Bow", "assets":[]}
for name,(col,root) in assets.items():
    bpy.ops.object.select_all(action="DESELECT")
    for ob in col.objects:ob.select_set(True)
    marker_names={}
    for ob in col.objects:
        if "unity_marker" in ob:
            marker_names[ob]=ob.name
            ob.name=ob["unity_marker"]
    meshes=[ob for ob in col.objects if ob.type=="MESH"]
    world=[ob.matrix_world@Vector(p) for ob in meshes for p in ob.bound_box]
    lo=[min(p[i] for p in world) for i in range(3)]
    hi=[max(p[i] for p in world) for i in range(3)]
    bpy.ops.export_scene.fbx(filepath=str(EXPORT/(name+".fbx")),use_selection=True,object_types={"MESH","EMPTY"},apply_unit_scale=True,global_scale=1,axis_forward="-Z",axis_up="Y",add_leaf_bones=False,bake_anim=False,use_custom_props=True,use_mesh_modifiers=True,path_mode="AUTO")
    summary["assets"].append({"name":name,"file":str(EXPORT/(name+".fbx")),"meshes":len(meshes),"vertices":sum(len(ob.data.vertices) for ob in meshes),"triangles":sum(sum(len(poly.vertices)-2 for poly in ob.data.polygons) for ob in meshes),"blender_bounds_min":lo,"blender_bounds_max":hi,"unity_dimensions_X_Y_Z":[hi[0]-lo[0],hi[2]-lo[2],hi[1]-lo[1]],"semantic_materials":sorted({m.name for ob in meshes for m in ob.data.materials}),"markers":{"U_Origin":[0,0,0],"U_Up":[0,0,1],"U_Bow":[0,1,0]},"note_anchor_blender":list(note.location) if name=="AbandonedWatchHut" else None})
    for ob,old in marker_names.items():ob.name=old
    col.hide_render=True

# Separate preview-only rig: never included in any FBX export.
preview=bpy.data.collections.new("PREVIEW_ONLY__NOT_EXPORTED")
scene.collection.children.link(preview)
def preview_object(ob):
    for c in list(ob.users_collection):c.objects.unlink(ob)
    preview.objects.link(ob)
    return ob
bpy.ops.object.camera_add(location=(1.65,-2.15,1.55))
camera=preview_object(bpy.context.object);camera.name="PreviewCamera_NOT_EXPORTED"
camera.data.type="ORTHO";scene.camera=camera
bpy.ops.object.light_add(type="AREA",location=(1.5,-2.5,3.5))
key=preview_object(bpy.context.object);key.data.energy=250;key.data.shape="DISK";key.data.size=3
bpy.ops.object.light_add(type="AREA",location=(-2,1,2))
fill=preview_object(bpy.context.object);fill.data.energy=110;fill.data.size=3
scene.world.color=(.30,.30,.30)
scene.render.engine="CYCLES";scene.cycles.device="CPU";scene.cycles.samples=24
scene.render.resolution_x=700;scene.render.resolution_y=700;scene.render.resolution_percentage=100
scene.view_settings.view_transform="AgX"
for name,(col,root) in assets.items():
    col.hide_render=False
    target=Vector((0,0,.36 if name=="AbandonedWatchHut" else -.18 if name=="ErodedBridge" else -.035))
    camera.location=target+Vector((1.8,-2.2,1.6))
    camera.rotation_euler=(target-camera.location).to_track_quat("-Z","Y").to_euler()
    camera.data.ortho_scale=1.75 if name=="AbandonedWatchHut" else 1.65 if name=="ErodedBridge" else .78
    scene.render.filepath=str(OUT/(name+"-preview.png"))
    bpy.ops.render.render(write_still=True)
    col.hide_render=True
assets["AbandonedWatchHut"][0].hide_render=False
camera.location=(.10,-1.75,.63)
camera.rotation_euler=(Vector((-.13,.25,.35))-camera.location).to_track_quat("-Z","Y").to_euler()
camera.data.ortho_scale=1.10
scene.render.filepath=str(OUT/"AbandonedWatchHut-interior-preview.png")
bpy.ops.render.render(write_still=True)
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/"ClayRouteProduction.blend"))
(OUT/"ProductionReport.json").write_text(json.dumps(summary,indent=2),encoding="utf-8")
print("CLAY_ROUTE_PRODUCTION_DONE",json.dumps(summary))
