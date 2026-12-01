import bpy, bmesh, json, math, os
base=r'D:\SQL\DUANLON\IslandSurvival3D'
data=json.load(open(os.path.join(base,'SketchfabReports','ReferenceGround','EastSurvey.json'),encoding='utf-8-sig'))
name='IslandLife East Shore Production'
if bpy.data.collections.get(name):raise RuntimeError('Collection đã có; không tạo bản trùng.')
collection=bpy.data.collections.new(name);bpy.context.scene.collection.children.link(collection)
def raw(x,z):
    fx=(x-48)/.5;fz=(z+25)/.5
    if fx<0 or fz<0 or fx>data['nx']-1 or fz>data['nz']-1:return 2.5
    a=min(data['nx']-2,int(fx));b=min(data['nz']-2,int(fz));tx=fx-a;tz=fz-b
    y=lambda xx,zz:data['samples'][zz*data['nx']+xx]['p']['y']
    return (y(a,b)*(1-tx)+y(a+1,b)*tx)*(1-tz)+(y(a,b+1)*(1-tx)+y(a+1,b+1)*tx)*tz
edges=[]
for row in range(data['nz']):
    values=[s['p']['x'] for s in data['samples'][row*data['nx']:(row+1)*data['nx']] if s['p']['y']>=5.42]
    edges.append(max(values) if values else 48.0)
def edge(z):
    f=max(0,min(len(edges)-1,(z+25)/.5));i=min(len(edges)-2,int(f));t=f-i
    return edges[i]*(1-t)+edges[i+1]*t
def smooth(a,b,t):
    q=max(0,min(1,(t-a)/(b-a)));return q*q*(3-2*q)
def width(z):return 29*max(0,math.sin(math.pi*max(0,min(1,(z+23)/28))))**1.3
def height(x,z):
    old=raw(x,z);w=width(z);e=edge(z)
    if w<.15 or x<e:return old
    t=(x-e)/w
    if t>1:return 4.84*(1-smooth(1,1.20,t))+old*smooth(1,1.20,t)
    h=5.42+1.15*max(0,math.sin(math.pi*t))**.7
    h=h*(1-smooth(.74,1,t))+4.84*smooth(.74,1,t)
    blend=smooth(0,.8/max(w,.8),t)
    return old*(1-blend)+h*blend
nx,nz=169,129;step=.25
vertices=[];heights=[];oldheights=[];coords=[]
for row in range(nz):
    z=-25+row*step
    for col in range(nx):
        x=48+col*step;h=height(x,z);coords.append((x,z));heights.append(h);oldheights.append(raw(x,z));vertices.append((-x,-z,h))
faces=[];indices=[];collision=[];area=0;dry=[]
for row in range(nz-1):
    for col in range(nx-1):
        a=row*nx+col;b=a+1;c=a+nx;d=c+1
        for tri in [(a,b,c),(b,d,c)]:
            x=sum(coords[i][0] for i in tri)/3;z=sum(coords[i][1] for i in tri)/3
            added=max(heights[i]-oldheights[i] for i in tri)
            if added<.015 or max(heights[i] for i in tri)<4.7:continue
            h=sum(heights[i] for i in tri)/3
            route=-9+math.sin((x-edge(-9))*.22)*1.1
            material=2 if h<5.55 else 1 if abs(z-route)<.68 else 0
            faces.append(tri);indices.append(material);collision.append(tri)
            if h>5.3 and raw(x,z)<5.3:area+=step*step*.5;dry.append((x,z))
materials=[]
for label,color in [('Grass',(.31,.43,.15,1)),('Path',(.42,.28,.14,1)),('Beach',(.63,.53,.32,1))]:
    m=bpy.data.materials.new('EastShore_'+label);m.use_nodes=True
    bsdf=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bsdf.inputs['Base Color'].default_value=color;bsdf.inputs['Roughness'].default_value=.95;materials.append(m)
def make(label,triangles):
    mesh=bpy.data.meshes.new(label);mesh.from_pydata(vertices,[],triangles);mesh.update()
    obj=bpy.data.objects.new(label,mesh);collection.objects.link(obj)
    for material in materials:mesh.materials.append(material)
    uv=mesh.uv_layers.new(name='Meters')
    for i,poly in enumerate(mesh.polygons):
        poly.use_smooth=True;poly.material_index=indices[i]
        for li in poly.loop_indices:
            vid=mesh.loops[li].vertex_index;uv.data[li].uv=(coords[vid][0]*1.3,coords[vid][1]*1.3)
    bm=bmesh.new();bm.from_mesh(mesh);bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS');bm.to_mesh(mesh);bm.free();mesh.update()
    return obj
top=make('EastShoreSurface',faces);physics=make('EastShoreCollision',collision)
physics.hide_render=True
bpy.ops.object.select_all(action='DESELECT');top.select_set(True);physics.select_set(True);bpy.context.view_layer.objects.active=top
folder=os.path.join(base,'Assets','IslandLifeFinal','ReferenceGround','Models');os.makedirs(folder,exist_ok=True)
bpy.ops.export_scene.fbx(filepath=os.path.join(folder,'EastShoreExtension.fbx'),use_selection=True,bake_anim=False,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_ALL')
report={'addedDryArea':area,'dryMaxX':max(p[0] for p in dry),'triangles':len(faces),'surfaceVertices':len(top.data.vertices),'walkStart':{'x':edge(-9)-1,'z':-9},'walkEnd':{'x':edge(-9)+21,'z':-9+math.sin(21*.22)*1.1},'edges':edges,'oldMainBoundsMaxX':67.42,'oldMainWidth':120.84}
json.dump(report,open(os.path.join(base,'SketchfabReports','ReferenceGround','EastGeometry.json'),'w',encoding='utf-8'),ensure_ascii=False,indent=2)
bpy.data.libraries.write(os.path.join(base,'SketchfabReports','ReferenceGround','EastShoreProduction.blend'),{collection},fake_user=True)
print(json.dumps({k:v for k,v in report.items() if k!='edges'},ensure_ascii=False))
