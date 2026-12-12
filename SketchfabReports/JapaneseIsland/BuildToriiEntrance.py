import bpy, math, os, json
from mathutils import Vector

BASE=r'D:/SQL/DUANLON/IslandSurvival3D'
REPORT=BASE+'/SketchfabReports/JapaneseIsland'
OUT=BASE+'/Assets/IslandLifeFinal/JapaneseIsland/Models'
SRC=REPORT+'/BlenderSources'
os.makedirs(SRC,exist_ok=True);os.makedirs(OUT,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
root=bpy.data.objects.new('ToriiEntrance',None);bpy.context.collection.objects.link(root)
palette={'JI_Red':((.43,.14,.085),.75,0),'JI_Wood_Cedar':((.34,.18,.085),.75,0),
         'JI_Wood_Dark':((.11,.065,.04),.75,0),'JI_Metal':((.16,.19,.17),.45,.6),
         'JI_Stone_Gray':((.30,.33,.31),.75,0)}
mats={}
for name,(color,rough,metal) in palette.items():
    m=bpy.data.materials.new(name);m.use_nodes=True;m.diffuse_color=(*color,1)
    p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    p.inputs['Base Color'].default_value=(*color,1);p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal
    if 'Wood' in name or name=='JI_Red':
        n=m.node_tree.nodes.new('ShaderNodeTexNoise');n.inputs['Scale'].default_value=28
        b=m.node_tree.nodes.new('ShaderNodeBump');b.inputs['Strength'].default_value=.10;b.inputs['Distance'].default_value=.018
        m.node_tree.links.new(n.outputs['Fac'],b.inputs['Height']);m.node_tree.links.new(b.outputs['Normal'],p.inputs['Normal'])
    mats[name]=m

def marker(name,p):
    o=bpy.data.objects.new(name,None);bpy.context.collection.objects.link(o);o.parent=root;o.location=p;return o
marker('BaseCenter',(0,0,0));marker('ForwardMarker',(0,-1,0));marker('TopMarker',(0,0,3.8))

def mesh(name,verts,faces,mat):
    me=bpy.data.meshes.new(name);me.from_pydata(verts,[],faces);me.update()
    o=bpy.data.objects.new(name,me);bpy.context.collection.objects.link(o);o.parent=root
    me.materials.append(mats[mat]);uv=me.uv_layers.new(name='UVMap')
    for p in me.polygons:
        for li in p.loop_indices:
            v=me.vertices[me.loops[li].vertex_index].co;uv.data[li].uv=(v.x,v.z) if abs(p.normal.y)>.5 else (v.y,v.z)
    return o
def box(name,p,sz,mat,bevel=.012):
    x,y,z=[s/2 for s in sz];vs=[(-x,-y,-z),(x,-y,-z),(x,y,-z),(-x,y,-z),(-x,-y,z),(x,-y,z),(x,y,z),(-x,y,z)]
    o=mesh(name,vs,[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],mat);o.location=p
    if bevel:
        mod=o.modifiers.new('Worn edges','BEVEL');mod.width=bevel;mod.segments=2
    return o
def tapered(name,x,z0,z1,r0,r1,mat,segments=16):
    verts=[(x+r*math.cos(i*2*math.pi/segments),r*math.sin(i*2*math.pi/segments),z) for z,r in [(z0,r0),(z1,r1)] for i in range(segments)]
    faces=[tuple(reversed(range(segments))),tuple(range(segments,segments*2))]+[(i,(i+1)%segments,(i+1)%segments+segments,i+segments) for i in range(segments)]
    o=mesh(name,verts,faces,mat)
    for p in o.data.polygons[2:]:p.use_smooth=True
    return o

for side,label in [(-1,'L'),(1,'R')]:
    x=side*2.95
    box('StoneFoot_'+label,(x,0,.11),(.48,.54,.22),'JI_Stone_Gray',.025)
    tapered('CedarPost_'+label,x,.20,3.57,.235,.185,'JI_Red')
    tapered('PostBaseIron_'+label,x,.21,.39,.238,.234,'JI_Metal')
    tapered('PostCollar_'+label,x,2.84,2.95,.199,.197,'JI_Metal')
    col=box('COL_Post_'+label,(x,0,1.79),(.48,.54,3.58),'JI_Stone_Gray',0);col.hide_render=True;col.display_type='WIRE'

def curved_beam(name,width,depth,z,thick,sweep,mat):
    n=24;verts=[]
    for i in range(n+1):
        x=-width/2+i*width/n;up=sweep*(abs(x)/(width/2))**6
        for y,h in [(-depth/2,-thick/2),(depth/2,-thick/2),(-depth/2,thick/2),(depth/2,thick/2)]:
            verts.append((x,y,z+up+h))
    faces=[(0,2,3,1),(n*4,n*4+1,n*4+3,n*4+2)]
    for i in range(n):
        a=i*4;b=(i+1)*4;faces.extend([(a,b,b+2,a+2),(a+1,a+3,b+3,b+1),(a,a+1,b+1,b),(a+2,b+2,b+3,a+3)])
    return mesh(name,verts,faces,mat)

curved_beam('UpperSweptLintel',6.4,.40,3.49,.22,.18,'JI_Red')
curved_beam('BlackWeatherCap',6.4,.44,3.625,.045,.18,'JI_Metal')
box('LowerCedarLintel',(0,0,2.98),(6.25,.25,.22),'JI_Wood_Cedar',.018)
box('CenterTie',(0,0,3.27),(.18,.24,.40),'JI_Red',.015)
box('WayfindingPlaque',(0,-.16,3.25),(.58,.045,.30),'JI_Wood_Dark',.012)
for x in (-2.95,2.95):
    for sy in (-1,1):
        box('JoineryPeg',(x,sy*.155,2.98),(.12,.065,.12),'JI_Metal',.012)

# Fixed geometry merges by material; separate collision boxes and markers remain explicit.
groups={}
for o in list(root.children):
    if o.type!='MESH' or o.hide_render:continue
    bpy.context.view_layer.update();ev=o.evaluated_get(bpy.context.evaluated_depsgraph_get())
    me=bpy.data.meshes.new_from_object(ev,depsgraph=bpy.context.evaluated_depsgraph_get());key=o.data.materials[0].name
    g=groups.setdefault(key,[[],[]]);offset=len(g[0]);g[0].extend([tuple(o.matrix_local@v.co) for v in me.vertices]);g[1].extend([tuple(offset+i for i in p.vertices) for p in me.polygons]);bpy.data.meshes.remove(me);bpy.data.objects.remove(o,do_unlink=True)
for key,(vs,faces) in groups.items():mesh('Static_'+key,vs,faces,key)
bpy.context.view_layer.update()
export=[root]+list(root.children_recursive)
for o in bpy.context.selected_objects:o.select_set(False)
for o in export:o.select_set(True)
bpy.context.view_layer.objects.active=root
triangles=sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in export if o.type=='MESH' and not o.hide_render)
assert triangles<5000,triangles
bpy.ops.export_scene.fbx(filepath=OUT+'/ToriiEntrance.fbx',use_selection=True,object_types={'EMPTY','MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=False,use_mesh_modifiers=True)
bpy.ops.wm.save_as_mainfile(filepath=SRC+'/ToriiEntrance.blend')
coords=[o.matrix_world@Vector(c) for o in export if o.type=='MESH' and not o.hide_render for c in o.bound_box]
row={'name':'ToriiEntrance','purpose':'West bridge entrance landmark for the Japanese Bến Đông village','native_axes':'X width,+Y behind gate,Z up; front -Y',
     'origin':'BaseCenter=(0,0,0)','forward_marker':[0,-1,0],'top_marker':[0,0,3.8],'clear_span_native':5.42,'clear_height_native':2.87,
     'recommended_scale':.32,'visible_triangles':triangles,'render_objects':len(groups),'collision_meshes':['COL_Post_L','COL_Post_R'],
     'bounds':{'min':[min(v[i] for v in coords) for i in range(3)],'max':[max(v[i] for v in coords) for i in range(3)]},'material_names':list(groups),
     'license':'Original project-specific procedural Blender model; no third-party download or paid service.'}
open(REPORT+'/ToriiManifest.json','w',encoding='utf8').write(json.dumps(row,ensure_ascii=False,indent=2))

# Preview only: the studio lights and camera are never exported or saved as game resources.
scene=bpy.context.scene
try:scene.render.engine='CYCLES';scene.cycles.samples=20;scene.cycles.use_denoising=True
except TypeError:pass
scene.render.resolution_x=1100;scene.render.resolution_y=780;scene.render.resolution_percentage=100
scene.world=bpy.data.worlds.new('Preview world');scene.world.use_nodes=True
bg=next(n for n in scene.world.node_tree.nodes if n.type=='BACKGROUND');bg.inputs['Color'].default_value=(.36,.43,.41,1);bg.inputs['Strength'].default_value=.7
for name,loc,energy,size in [('Key',(3,-5,7),1000,6),('Fill',(-4,-2,4),650,5)]:
    d=bpy.data.lights.new(name,'AREA');d.energy=energy;d.shape='DISK';d.size=size;o=bpy.data.objects.new(name,d);bpy.context.collection.objects.link(o);o.location=loc;o.rotation_euler=(Vector((0,0,1.8))-o.location).to_track_quat('-Z','Y').to_euler()
d=bpy.data.cameras.new('Preview camera');camera=bpy.data.objects.new('Preview camera',d);bpy.context.collection.objects.link(camera);camera.location=(8,-12,6);camera.rotation_euler=(Vector((0,0,1.85))-camera.location).to_track_quat('-Z','Y').to_euler();d.type='ORTHO';d.ortho_scale=8.2;scene.camera=camera
scene.render.filepath=REPORT+'/ToriiEntrance.png';scene.render.image_settings.file_format='PNG';bpy.ops.render.render(write_still=True)
print('TORII_COMPLETE',triangles,flush=True)
