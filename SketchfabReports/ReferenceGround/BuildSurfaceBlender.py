import bpy, bmesh, json, math, random, os
from mathutils import Vector
base=r'D:\SQL\DUANLON\IslandSurvival3D'
out=os.path.join(base,'Assets','IslandLifeFinal','ReferenceGround','Models')
os.makedirs(out,exist_ok=True)
name='IslandLife Reference Ground Production'
if bpy.data.collections.get(name):
    raise RuntimeError('Collection đã có, không tạo trùng tài nguyên.')
collection=bpy.data.collections.new(name);bpy.context.scene.collection.children.link(collection)
data=json.load(open(os.path.join(base,'SketchfabReports','ReferenceGround','SurfaceSurvey.json'),encoding='utf-8-sig'))
route=[(-10,-6.4),(-13,-6.5),(-16.6,-7.1),(-18.2,-10.3),(-16.73,-10.66)]
branch=[(-18.2,-10.3),(-18.4,-14),(-16.2,-17.8),(-12.8,-17.03)]
def distance(x,z):
    best=999
    for path in [route,branch]:
        for a,b in zip(path,path[1:]):
            dx,dz=b[0]-a[0],b[1]-a[1];t=max(0,min(1,((x-a[0])*dx+(z-a[1])*dz)/(dx*dx+dz*dz)))
            best=min(best,math.hypot(x-a[0]-t*dx,z-a[1]-t*dz))
    return best
def smooth(a,b,t):
    q=max(0,min(1,(t-a)/(b-a)));return q*q*(3-2*q)
vertices=[];colors=[];faces=[]
for sample in data['samples']:
    p=sample['p'];x,y,z=p['x'],p['y'],p['z']
    # FBX importer của dự án đảo dấu X; bù đúng theo tọa độ đã kiểm tra trong Unity.
    vertices.append((-x,-z,y+.018))
    noise=math.sin(x*5.7+math.sin(z*3.2))*math.sin(z*4.3)*.075
    dirt=1-smooth(.42,.83,distance(x,z)+noise)
    edge=min(x+23,-6-x,z+23,-6-z)
    colors.append((dirt,0,0,smooth(0,1,edge)))
nx,nz=data['nx'],data['nz']
for z in range(nz-1):
    for x in range(nx-1):
        a=z*nx+x;b=a+1;c=a+nx;d=c+1
        for tri in [(a,b,c),(b,d,c)]:
            if all(data['samples'][i]['valid'] for i in tri):faces.append(tri)
mesh=bpy.data.meshes.new('VongTrieu_ReferenceSurface');mesh.from_pydata(vertices,[],faces);mesh.update()
surface=bpy.data.objects.new('VongTrieu_ReferenceSurface',mesh);collection.objects.link(surface)
color=mesh.color_attributes.new(name='RoadBlend',type='FLOAT_COLOR',domain='POINT')
for i,c in enumerate(colors):color.data[i].color=c
uv=mesh.uv_layers.new(name='WorldMeters')
for poly in mesh.polygons:
    poly.use_smooth=True
    for li in poly.loop_indices:
        v=vertices[mesh.loops[li].vertex_index];uv.data[li].uv=(v[0],-v[1])
material=bpy.data.materials.new('ReferenceGroundPreview');material.use_nodes=True
bsdf=next(n for n in material.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bsdf.inputs['Base Color'].default_value=(.28,.34,.12,1);bsdf.inputs['Roughness'].default_value=.95
mesh.materials.append(material)
bm=bmesh.new();bm.from_mesh(mesh);bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS');bm.to_mesh(mesh);bm.free();mesh.update()
def export(obj,file):
    bpy.ops.object.select_all(action='DESELECT');obj.select_set(True);bpy.context.view_layer.objects.active=obj
    bpy.ops.export_scene.fbx(filepath=os.path.join(out,file+'.fbx'),use_selection=True,add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_ALL')
export(surface,'VongTrieuReferenceSurface')
rng=random.Random(281126);stones=[]
stone_mat=bpy.data.materials.new('ReferenceStone');stone_mat.use_nodes=True
next(n for n in stone_mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'].default_value=(.29,.31,.23,1)
for i in range(5):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2,radius=1)
    obj=bpy.context.object
    for c in list(obj.users_collection):c.objects.unlink(obj)
    collection.objects.link(obj);obj.name='Đá suối '+str(i)
    sx=rng.uniform(.028,.075);sy=rng.uniform(.025,.055);sz=rng.uniform(.012,.029)
    for v in obj.data.vertices:
        v.co.x*=sx*rng.uniform(.9,1.1);v.co.y*=sy*rng.uniform(.9,1.1);v.co.z*=sz*rng.uniform(.9,1.1)
    obj.location=(rng.uniform(-.17,.17),rng.uniform(-.09,.09),sz*.6)
    for p in obj.data.polygons:p.use_smooth=True
    obj.data.materials.append(stone_mat);stones.append(obj)
bpy.ops.object.select_all(action='DESELECT')
for obj in stones:obj.select_set(True)
bpy.context.view_layer.objects.active=stones[0];bpy.ops.object.join();cluster=bpy.context.object;cluster.name='WaystoneCluster'
bpy.context.scene.cursor.location=(0,0,0);bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
export(cluster,'WaystoneCluster')
bpy.data.libraries.write(os.path.join(base,'SketchfabReports','ReferenceGround','ReferenceGroundProduction.blend'),{collection},fake_user=True)
print(json.dumps({'ground_vertices':len(vertices),'ground_triangles':len(faces),'stone_vertices':len(cluster.data.vertices),'files':['VongTrieuReferenceSurface.fbx','WaystoneCluster.fbx']},ensure_ascii=False))
