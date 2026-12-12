import bpy, math, json, os, random, sys
from mathutils import Vector

BASE=r'D:/SQL/DUANLON/IslandSurvival3D'
OUT=BASE+'/Assets/IslandLifeFinal/JapaneseIsland/Models'
REPORT=BASE+'/SketchfabReports/JapaneseIsland'
SOURCE=REPORT+'/BlenderSources'
os.makedirs(OUT,exist_ok=True);os.makedirs(REPORT,exist_ok=True);os.makedirs(SOURCE,exist_ok=True)
random.seed(650412)
manifest={'native_axes':'Blender X width, +Y interior, Z up; derive Unity facing from DoorOutside and RoomCenter markers','origin':'DoorThreshold at floor origin (0,0,0); front facade Y=0; interior +Y','door_width':1.15,'door_height':2.1,'recommended_scale_new_island':.29,'materials':{},'models':[]}
skip_completed='--resume' in sys.argv
if skip_completed and os.path.isfile(REPORT+'/Manifest.json'):
    manifest=json.load(open(REPORT+'/Manifest.json',encoding='utf-8'))
M={};root=None;static=None;objects=[]

def material(name,color,rough=.75,metal=0,alpha=1):
    if name in M:return M[name]
    m=bpy.data.materials.new(name);m.use_nodes=True;m.diffuse_color=(*color,alpha)
    n=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    n.inputs['Base Color'].default_value=(*color,alpha);n.inputs['Roughness'].default_value=rough;n.inputs['Metallic'].default_value=metal;n.inputs['Alpha'].default_value=alpha
    if alpha<1:
        try:m.surface_render_method='DITHERED'
        except:pass
    if 'Glass' not in name and 'LanternPaper' not in name:
        noise=m.node_tree.nodes.new('ShaderNodeTexNoise');noise.inputs['Scale'].default_value=24 if 'Wood' in name else 7;noise.inputs['Detail'].default_value=2
        bump=m.node_tree.nodes.new('ShaderNodeBump');bump.inputs['Strength'].default_value=.12;bump.inputs['Distance'].default_value=.035
        m.node_tree.links.new(noise.outputs['Fac'],bump.inputs['Height']);m.node_tree.links.new(bump.outputs['Normal'],n.inputs['Normal'])
    M[name]=m;manifest['materials'][name]={'base_color':list(color),'roughness':rough,'metallic':metal,'alpha':alpha,'detail_hint':'SaltOak' if 'Wood' in name else 'OldLimestone' if 'Stone' in name else 'LimePlaster' if 'Plaster' in name else 'none'}
    return m

def palette():
    material('JI_Wood_Dark',(.11,.065,.04));material('JI_Wood_Cedar',(.34,.18,.085));material('JI_Wood_Honey',(.49,.31,.15))
    material('JI_Plaster_Warm',(.82,.75,.58));material('JI_Stone_Gray',(.30,.33,.31));material('JI_Stone_Moss',(.26,.33,.22))
    material('JI_Tatami',(.46,.49,.28));material('JI_Tatami_Edge',(.16,.23,.15));material('JI_Linen',(.78,.72,.58));material('JI_Indigo',(.12,.23,.30));material('JI_Red',(.43,.14,.085))
    material('JI_Metal',(.16,.19,.17),.45,.6);material('JI_WindowGlass',(.57,.76,.78),.15,0,.17);material('JI_LanternPaper',(.95,.73,.37),.8)
    material('JI_Bamboo_Stem',(.36,.45,.16));material('JI_Bamboo_Leaf',(.16,.32,.12));material('JI_Pottery',(.39,.22,.12))
    for family,color in [('Teal',(.09,.34,.30)),('Slate',(.16,.23,.31)),('Jade',(.17,.37,.25))]:
        for k in range(3):material('JI_Roof_'+family+'_'+str(k),tuple(c*(.86+k*.12) for c in color),.78)

def empty(name,p=(0,0,0),parent=None):
    o=bpy.data.objects.new(name,None);bpy.context.collection.objects.link(o);o.location=p;o.parent=parent if parent is not None else root;objects.append(o);return o

def mesh_obj(name,verts,faces,mat,parent=None):
    me=bpy.data.meshes.new(name);me.from_pydata(verts,[],faces);me.update();o=bpy.data.objects.new(name,me);bpy.context.collection.objects.link(o);o.parent=parent if parent is not None else static
    if mat:me.materials.append(M[mat])
    # Every surface carries ordinary UVs; Unity can keep these or use existing triplanar PBR detail.
    uv=me.uv_layers.new(name='UVMap')
    for p in me.polygons:
        n=p.normal
        for li in p.loop_indices:
            v=me.vertices[me.loops[li].vertex_index].co
            uv.data[li].uv=(v.x,v.y) if abs(n.z)>.6 else (v.x,v.z) if abs(n.y)>.6 else (v.y,v.z)
    objects.append(o);return o

def box(name,p,size,mat,parent=None,bevel=.015):
    x,y,z=[v*.5 for v in size]
    vs=[(-x,-y,-z),(x,-y,-z),(x,y,-z),(-x,y,-z),(-x,-y,z),(x,-y,z),(x,y,z),(-x,y,z)]
    fs=[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]
    o=mesh_obj(name,vs,fs,mat,parent);o.location=p
    if bevel and not name.startswith('COL_'):
        mod=o.modifiers.new('Soft worn edge','BEVEL');mod.width=min(bevel,min(size)*.18);mod.segments=1
    return o

def collision(name,p,size,rot=None):
    o=box('COL_'+name,p,size,'JI_Stone_Gray',root,0);o.hide_render=True;o.display_type='WIRE'
    if rot:o.rotation_euler=rot
    return o

def beam(name,a,b,width,mat='JI_Wood_Dark',depth=None,parent=None):
    a,b=Vector(a),Vector(b);v=b-a;o=box(name,(a+b)*.5,(width,depth or width,v.length),mat,parent,.012);o.rotation_euler=v.to_track_quat('Z','Y').to_euler();return o

def cylinder(name,p,r,depth,mat,vertices=10,parent=None):
    vs=[]
    for z in (-depth/2,depth/2):
        vs += [(r*math.cos(i*2*math.pi/vertices),r*math.sin(i*2*math.pi/vertices),z) for i in range(vertices)]
    fs=[tuple(range(vertices-1,-1,-1)),tuple(range(vertices,vertices*2))]+[(i,(i+1)%vertices,(i+1)%vertices+vertices,i+vertices) for i in range(vertices)]
    o=mesh_obj(name,vs,fs,mat,parent);o.location=p;return o

def wall_panel(name,lo,hi,depth,mat='JI_Plaster_Warm',axis='front',plane=0,collide=True):
    # lo/hi are horizontal interval and vertical interval. Axis front: X/Z at givenY; side:Y/Z at givenX.
    u0,z0=lo;u1,z1=hi
    if u1-u0<.01 or z1-z0<.01:return
    p=((u0+u1)/2,plane,(z0+z1)/2) if axis=='front' else (plane,(u0+u1)/2,(z0+z1)/2)
    size=(u1-u0,depth,z1-z0) if axis=='front' else (depth,u1-u0,z1-z0)
    box(name,p,size,mat)
    if collide:collision(name,p,size)

def wall_with_holes(name,start,end,height,holes,axis,plane):
    cuts=sorted(set([start,end]+[x for h in holes for x in h[:2]]))
    for a,b in zip(cuts,cuts[1:]):
        mid=(a+b)/2;hole=next((h for h in holes if h[0]-.001<mid<h[1]+.001),None)
        if hole:
            if hole[2]>0:wall_panel(name,(a,0),(b,hole[2]),.14,axis=axis,plane=plane)
            if hole[3]<height:wall_panel(name,(a,hole[3]),(b,height),.14,axis=axis,plane=plane)
        else:wall_panel(name,(a,0),(b,height),.14,axis=axis,plane=plane)

def window(name,u,plane,z,w=1.15,h=1.0,axis='front'):
    # Genuine aperture: all trim/glass/lattice remains inside the wall opening.
    def p(a,b,c):return (a,b,c) if axis=='front' else (b,a,c)
    def sz(a,b,c):return (a,b,c) if axis=='front' else (b,a,c)
    glass=box(name+'_WindowGlass',p(u,plane,z),sz(w,.014,h),'JI_WindowGlass',bevel=0)
    for side in (-1,1):
        box(name+'_Jamb',p(u+side*(w/2+.025),plane,z),sz(.075,.22,h+.15),'JI_Wood_Dark')
        box(name+'_Rail',p(u,plane,z+side*(h/2+.025)),sz(w+.15,.22,.075),'JI_Wood_Cedar')
    box(name+'_Sill',p(u,plane-.05,z-h/2-.08),sz(w+.25,.35,.08),'JI_Wood_Honey')
    for k in range(1,5):box(name+'_Lattice',p(u-w/2+k*w/5,plane-.025,z),sz(.025,.04,h),'JI_Wood_Cedar',bevel=0)
    box(name+'_LatticeRail',p(u,plane-.026,z),sz(w,.04,.025),'JI_Wood_Cedar',bevel=0)
    empty(name+'_ViewMarker',p(u,plane,z),root)

def tile(name,pts,mat):
    # Hexagonal lower edge is a family resemblance, not the reference's exact tile pattern.
    if (Vector(pts[1])-Vector(pts[0])).cross(Vector(pts[2])-Vector(pts[0])).z<0:pts=list(reversed(pts))
    n=len(pts);vs=pts+[(x,y,z-.055) for x,y,z in pts];fs=[tuple(range(n)),tuple(range(2*n-1,n-1,-1))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
    return mesh_obj(name,vs,fs,mat)

def roof(name,W,D,wallH,family='Teal',rise=1.6,front=-.68,rear=None,canopy=False):
    rear=D+.65 if rear is None else rear;eave=W*.5+.58
    def profile(t):return wallH+rise*((1-t)**1.18)+.28*(t**8)
    for side in (-1,1):
        vs=[]
        for t in [i/24 for i in range(25)]:
            for y in (front,rear):vs.append((side*t*eave,y,profile(t)))
        fs=[]
        for i in range(24):
            a=i*2;fs.append((a,a+2,a+3,a+1) if side>0 else (a+1,a+3,a+2,a))
        o=mesh_obj(name+'_Underlay',vs,fs,'JI_Wood_Dark');mod=o.modifiers.new('Roof thickness','SOLIDIFY');mod.thickness=.10
        if not canopy and side == -1:
            # Gable end infill; an open central attic window on the taller fourth type.
            for y in (0,D):
                xs=[-W*.5+i*W/24 for i in range(25)];outline=[(x,y,profile(abs(x)/eave)-.075) for x in xs]+[(W*.5,y,wallH-.02),(-W*.5,y,wallH-.02)]
                mesh_obj(name+'_Gable',outline,[tuple(reversed(range(len(outline)))) if y==0 else tuple(range(len(outline)))],'JI_Plaster_Warm')
        for y in (front,rear):
            points=[(side*(i/18)*eave,y,profile(i/18)+.07) for i in range(19)]
            for a,b in zip(points,points[1:]):beam(name+'_CurvedFascia',a,b,.13,'JI_Wood_Cedar')
        rows=9 if not canopy else 4;cols=math.ceil((rear-front)/.48)
        for row in range(rows):
            t0=row/rows;t1=min(1,(row+1.15)/rows)
            for col in range(cols):
                ya=front+(col+(row%2)*.15)*(rear-front)/cols;yb=min(rear,ya+(rear-front)/cols*.98)
                if yb-ya<.05:continue
                x0,x1=side*t0*eave,side*t1*eave;ym=(ya+yb)/2
                pts=[(x0,ya,profile(t0)+.09),(x0,yb,profile(t0)+.09),(x1,yb,profile(t1)+.09),(x1+side*.045,ym,profile(t1)+.07),(x1,ya,profile(t1)+.09)]
                if side<0:pts.reverse()
                tile(name+'_Tile',pts,'JI_Roof_'+family+'_'+str((row+col)%3))
        beam(name+'_EaveLip',(side*eave,front,profile(1)),(side*eave,rear,profile(1)),.12,'JI_Wood_Dark')
    beam(name+'_Ridge',(0,front-.06,wallH+rise+.12),(0,rear+.06,wallH+rise+.12),.17,'JI_Wood_Cedar')
    # Roof collision is a compact pair of sloping solid panels; no aperture/furniture physics cost.
    for side in (-1,1):
        a=Vector((0,(front+rear)/2,wallH+rise-.08));b=Vector((side*eave,(front+rear)/2,profile(1)-.10));v=b-a
        o=box('COL_'+name+'_Roof',(a+b)/2,(v.length,rear-front,.12),'JI_Stone_Gray',root,0);o.rotation_euler[1]=-math.atan2(v.z,v.x) if side>0 else math.atan2(v.z,-v.x);o.hide_render=True

def table(p,w=.95,d=.70,h=.42,name='LowTable'):
    x,y,z=p;box(name+'_Top',(x,y,z+h),(w,d,.09),'JI_Wood_Honey')
    for sx in (-1,1):
        for sy in (-1,1):box(name+'_Leg',(x+sx*w*.38,y+sy*d*.35,z+h*.5),(.08,.08,h),'JI_Wood_Dark')
    collision(name,(x,y,z+h*.5),(w,d,h))

def interior(W,D,kind,upper=False):
    # The central 1.3m path from door to back stays clear; furniture is set into side zones.
    for sx in (-1,1):
        box('TatamiMat',(sx*1.05,D*.47,.022),(.95,1.65,.035),'JI_Tatami')
        for x in (-.455,.455):box('TatamiBorder',(sx*1.05+x,D*.47,.046),(.035,1.65,.013),'JI_Tatami_Edge',bevel=0)
    if kind=='tea':
        table((-1.25,1.75,0),.82,.72,.42,'TeaTable')
        for y in (1.15,2.35):box('SittingCushion',(-1.25,y,.10),(.55,.43,.17),'JI_Indigo')
        cylinder('TeaPot',(-1.25,1.75,.55),.12,.16,'JI_Pottery',12)
        for y in (1.53,1.96):cylinder('TeaCup',(-1.42,y,.53),.055,.11,'JI_Linen',10)
        box('Futon',(1.25,D-.95,.13),(.95,1.55,.22),'JI_Linen');box('FutonBlanket',(1.25,D-1.10,.26),(.99,1.03,.08),'JI_Red')
    elif kind=='fisher':
        table((-1.25,D-.75,0),1.2,.65,.78,'FishPreparationBench')
        for z in (.25,.68):
            box('StorageShelf',(-1.65,1.7,z),(.65,1.3,.07),'JI_Wood_Cedar')
        for y in (1.3,1.7,2.1):cylinder('FishingBasket',(-1.65,y,.37),.17,.22,'JI_Wood_Honey',12)
        box('Futon',(1.2,D-.95,.12),(.9,1.55,.20),'JI_Indigo');box('Pillow',(1.2,D-.30,.26),(.62,.34,.15),'JI_Linen')
        for i in range(3):beam('FishingPole',(W/2-.23,.8+i*.13,.15),(W/2-.23,1+i*.13,2.15),.025,'JI_Wood_Honey')
    elif kind=='atelier':
        table((-1.45,D-.85,0),1.3,.8,.82,'CarpenterWorkbench')
        for k in range(4):box('WoodStock',(-1.55,1.35,.15+k*.07),(.70,1.35,.055),'JI_Wood_Cedar')
        for z in (.65,1.15,1.65):box('ToolShelf',(-W/2+.25,D-.25,z),(.38,1.1,.065),'JI_Wood_Honey')
    else:
        table((-1.2,D-.7,0),1.05,.65,.73,'WritingDesk');box('Journal',(-1.2,D-.7,.81),(.38,.28,.06),'JI_Indigo')
        box('Futon',(1.15,D-1,.12),(.92,1.45,.20),'JI_Linen');box('Blanket',(1.15,D-1.1,.25),(.95,1.00,.07),'JI_Red')
        for z in (.55,1.0,1.45):box('BookShelf',(-W/2+.3,1.5,z),(.42,1.0,.06),'JI_Wood_Cedar')
        for k in range(5):box('Books',(-W/2+.3,1.2+k*.13,.68),(.28,.10,.20+k%2*.04),'JI_Indigo' if k%2 else 'JI_Red')

def lantern(p,stone=False):
    x,y,z=p
    if stone:
        box('LanternFoot',(x,y,z+.10),(.72,.72,.20),'JI_Stone_Gray');box('LanternStem',(x,y,z+.58),(.26,.26,.88),'JI_Stone_Gray')
        box('LanternPlatform',(x,y,z+1.04),(.65,.65,.14),'JI_Stone_Moss');box('LanternLight',(x,y,z+1.27),(.38,.38,.38),'JI_LanternPaper')
        for sx in (-1,1):
            for sy in (-1,1):box('LanternCorner',(x+sx*.23,y+sy*.23,z+1.27),(.07,.07,.46),'JI_Stone_Gray')
        box('LanternCap',(x,y,z+1.56),(.86,.86,.16),'JI_Stone_Moss');cylinder('LanternFinial',(x,y,z+1.74),.09,.20,'JI_Stone_Gray',8)
    else:
        box('LanternPaper',(x,y,z),(.28,.28,.45),'JI_LanternPaper')
        for sz in (-1,1):box('LanternCap',(x,y,z+sz*.26),(.38,.38,.07),'JI_Wood_Dark')
        for sx in (-1,1):
            for sy in (-1,1):box('LanternFrame',(x+sx*.15,y+sy*.15,z),(.035,.035,.48),'JI_Wood_Cedar')

def build_house(name,W,D,H,kind,family,rise):
    global root,static,objects,M
    if skip_completed and any(m['name']==name and 'blender_bounds' in m for m in manifest['models']):return
    bpy.ops.wm.read_factory_settings(use_empty=True);M={};objects=[];root=None;palette();root=empty(name,parent=None);root.parent=None;static=empty('LOD0',parent=root)
    empty('DoorThreshold',(0,0,0));empty('DoorOutside',(0,-1,0));empty('RoomCenter',(0,D*.52,.05));empty('RoofShelterCenter',(0,D*.5,H+.4))
    box('StonePlinth',(0,D*.5,-.24),(W+.30,D+.25,.44),'JI_Stone_Gray');collision('Foundation',(0,D*.5,-.24),(W+.30,D+.25,.44))
    box('TimberFloor',(0,(D-.85)/2,-.055),(W+.12,D+.85,.11),'JI_Wood_Cedar');collision('Floor',(0,(D-.85)/2,-.055),(W+.12,D+.85,.11))
    for j in range(16):box('FloorboardSeam',(0,-.78+j*(D+.72)/16,.008),(W-.08,.013,.012),'JI_Wood_Dark',bevel=0)
    wall_with_holes('FrontWall',-W/2,W/2,H,[(-.575,.575,0,2.1),(-1.85,-.95,.95,1.95),(.95,1.85,.95,1.95)],'front',0)
    for u in (-1.40,1.40):window('FrontWindow',u,-.025,1.45,.90,1.0)
    for side in (-1,1):
        wall_with_holes('SideWall',0,D,H,[(D*.5-.70,D*.5+.70,.9,2.05)],'side',side*W/2)
        window('SideWindow',D*.5,side*W/2,1.475,1.4,1.15,'side')
    wall_with_holes('BackWall',-W/2,W/2,H,[(-.70,.70,.95,2.0)],'front',D)
    window('BackWindow',0,D,1.475,1.4,1.05)
    for x in (-W/2,W/2):
        for y in (0,D):box('CornerPost',(x,y,H/2),(.18,.18,H+.15),'JI_Wood_Dark');box('PostStoneBase',(x,y,.06),(.29,.29,.22),'JI_Stone_Gray')
    for y in (0,D):box('FacadeHeader',(0,y,H-.08),(W+.25,.19,.20),'JI_Wood_Cedar')
    for x in (-W/2,W/2):box('SideHeader',(x,D/2,H-.08),(.19,D,.20),'JI_Wood_Cedar')
    for x in (-.66,.66):box('DoorJamb',(x,-.02,1.08),(.13,.24,2.20),'JI_Wood_Dark')
    box('DoorLintel',(0,-.03,2.18),(1.48,.27,.15),'JI_Wood_Cedar')
    hinge=empty('DoorHinge',(-.575,-.035,0));leaf=box('DoorLeaf',(.575,0,1.05),(1.15,.075,2.1),'JI_Wood_Cedar',hinge,.015)
    for k in range(6):box('DoorPlank',(.10+k*.19,-.045,1.05),(.012,.02,2.03),'JI_Wood_Dark',hinge,0)
    box('DoorLatch',(1.0,-.10,1.02),(.08,.10,.18),'JI_Metal',hinge)
    # Separate marker is reliable even if FBX axis conversion changes local hinge axes.
    empty('DoorCenter',(0,-.035,1.05));collision('DoorLeaf', (0,-.035,1.05),(1.15,.075,2.1)).parent=hinge
    # Reset door collider to hinge-local position (the collision name lets Unity attach/move it).
    objects[-1].location=(.575,0,1.05)
    for x in (-1.0,1.0):
        box('PorchPost',(x,-.72,1.14),(.13,.13,2.3),'JI_Wood_Cedar');box('PorchPostFoot',(x,-.72,.06),(.24,.24,.20),'JI_Stone_Gray')
        beam('PorchKneeBrace',(x,-.72,1.8),(x+math.copysign(.35,x),-.72,2.24),.10,'JI_Wood_Dark')
    for k in range(3):
        py=-1.55+k*.24;pz=-.23+k*.075;box('EntryStoneStep',(0,py,pz),(1.55,.32,.14),'JI_Stone_Gray');collision('EntryStep',(0,py,pz),(1.55,.32,.14))
    box('LanternBracket',(-1.75,-.45,2.35),(.12,.85,.12),'JI_Wood_Cedar');lantern((-1.75,-.79,2.0))
    interior(W,D,kind)
    if kind=='atelier':
        level=2.55;upperH=2.25
        # Upper-floor opening follows the stairs on the right-hand side.
        box('UpperFloor',(-.68,D/2,level-.07),(W-1.36,D,.14),'JI_Wood_Cedar');collision('UpperFloor',(-.68,D/2,level-.07),(W-1.36,D,.14))
        box('StairLanding',(W/2-.65,D-.40,level-.07),(1.3,.8,.14),'JI_Wood_Cedar');collision('StairLanding',(W/2-.65,D-.40,level-.07),(1.3,.8,.14))
        run=D-1.15
        for k in range(16):
            yy=.65+(k+.5)*run/16;zz=(k+.5)*level/16;box('StairTread',(W/2-.68,yy,zz-.05),(1.04,run/16+.04,.10),'JI_Wood_Honey')
        a=Vector((W/2-.68,.60,0));b=Vector((W/2-.68,D-.55,level));v=b-a;col=collision('StairRamp',(a+b)/2,(1.03,v.length,.10));col.rotation_euler[0]=math.atan2(v.z,v.y)
        for side in (-1,1):beam('StairHandrail',(W/2-.68+side*.56,.62,.85),(W/2-.68+side*.56,D-.55,level+.85),.06,'JI_Wood_Dark')
        for axis,plane,start,end in [('front',0,-W/2,W/2),('front',D,-W/2,W/2),('side',-W/2,0,D),('side',W/2,0,D)]:
            # Upper walls/window apertures at level+height; local panel helper uses absolute heights.
            holes=[(-.75,.75,level+.65,level+1.7)] if axis=='front' else [(D/2-.75,D/2+.75,level+.65,level+1.7)]
            cuts=sorted(set([start,end]+[x for h in holes for x in h[:2]]))
            for aa,bb in zip(cuts,cuts[1:]):
                hole=next((h for h in holes if h[0]<(aa+bb)/2<h[1]),None)
                if hole:
                    wall_panel('UpperWall',(aa,level),(bb,hole[2]),.14,axis=axis,plane=plane);wall_panel('UpperWall',(aa,hole[3]),(bb,level+upperH),.14,axis=axis,plane=plane)
                else:wall_panel('UpperWall',(aa,level),(bb,level+upperH),.14,axis=axis,plane=plane)
            window('UpperWindow',0 if axis=='front' else D/2,plane,level+1.175,1.5,1.05,axis)
        for x in (-W/2,W/2):
            for y in (0,D):box('UpperPost',(x,y,level+upperH/2),(.18,.18,upperH+.10),'JI_Wood_Dark')
        box('LoftFuton',(-1.3,D-1.0,level+.12),(1.0,1.5,.20),'JI_Indigo');table((-1.25,1.4,level),.8,.65,.38,'LoftTable')
        H=level+upperH
    roof('MainRoof',W,D,H,family,rise)
    # An independent curved porch canopy adds a recognisable entry instead of copying a reference facade.
    if kind in ('tea','town'):
        # Shed canopy, with raised lower eave and carved corner supports.
        vs=[]
        for x in (-1.22,1.22):
            for i in range(9):
                t=i/8;vs.append((x,-.04-t*1.1,2.28-.32*t+.16*t**6))
        faces=[(i,i+1,i+10,i+9) for i in range(8)];o=mesh_obj('EntryCanopy',vs,faces,'JI_Roof_'+family+'_1');mod=o.modifiers.new('Canopy thickness','SOLIDIFY');mod.thickness=.07
        for x in (-1.22,1.22):
            pp=[(x,-.04-i/10*1.1,2.28-.32*(i/10)+.16*(i/10)**6) for i in range(11)]
            for a,b in zip(pp,pp[1:]):beam('CanopyCurvedEdge',a,b,.11,'JI_Wood_Cedar')
    finalize(name,kind)

def merge_static():
    # Bake modifiers and merge fixed visible geometry by material. Dynamic door/markers/COL_* remain separate.
    groups={}
    for o in list(objects):
        if o.type!='MESH' or o.hide_render or o.parent!=static:continue
        deps=bpy.context.evaluated_depsgraph_get();evaluated=o.evaluated_get(deps);me=bpy.data.meshes.new_from_object(evaluated,depsgraph=deps)
        name=o.data.materials[0].name if len(o.data.materials) else 'JI_Wood_Cedar';g=groups.setdefault(name,[[],[]]);offset=len(g[0]);matrix=o.matrix_local
        g[0].extend([tuple(matrix@v.co) for v in me.vertices]);g[1].extend([tuple(offset+i for i in p.vertices) for p in me.polygons]);bpy.data.meshes.remove(me);bpy.data.objects.remove(o,do_unlink=True);objects.remove(o)
    for name,(vs,fs) in groups.items():mesh_obj('Static_'+name,vs,fs,name,static)

def render_preview(name):
    scene=bpy.context.scene
    try:scene.render.engine='CYCLES';scene.cycles.samples=24;scene.cycles.use_denoising=True
    except TypeError:pass
    scene.render.resolution_x=1000;scene.render.resolution_y=900;scene.render.resolution_percentage=100
    scene.world=bpy.data.worlds.new('Production Preview World');scene.world.use_nodes=True;next(n for n in scene.world.node_tree.nodes if n.type=='BACKGROUND').inputs['Color'].default_value=(.38,.47,.48,1);next(n for n in scene.world.node_tree.nodes if n.type=='BACKGROUND').inputs['Strength'].default_value=.65
    real=[o for o in objects if o.type=='MESH' and not o.hide_render];coords=[o.matrix_world@Vector(v) for o in real for v in o.bound_box];low=Vector(tuple(min(p[i] for p in coords) for i in range(3)));high=Vector(tuple(max(p[i] for p in coords) for i in range(3)));center=(low+high)*.5;span=max(high-low)
    cam_data=bpy.data.cameras.new('ProductionPreviewCamera');cam=bpy.data.objects.new('ProductionPreviewCamera',cam_data);bpy.context.collection.objects.link(cam);cam.location=center+Vector((span*.90,-span*1.12,span*.64));cam.rotation_euler=(center-cam.location).to_track_quat('-Z','Y').to_euler();cam_data.type='ORTHO';cam_data.ortho_scale=span*1.48;scene.camera=cam
    for label,at,energy,size in [('Key',(span*.7,-span*.8,span*1.8),1100,span),('Fill',(-span,0,span),700,span)]:
        data=bpy.data.lights.new(label,'AREA');data.energy=energy;data.shape='DISK';data.size=size;light=bpy.data.objects.new(label,data);bpy.context.collection.objects.link(light);light.location=center+Vector(at);light.rotation_euler=(center-light.location).to_track_quat('-Z','Y').to_euler()
    scene.render.image_settings.file_format='PNG';scene.render.filepath=REPORT+'/'+name+'.png';bpy.ops.render.render(write_still=True)
    # An open-door interior view for actual furnishing/aperture review.
    hinge=bpy.data.objects.get('DoorHinge')
    if hinge:
        hinge.rotation_euler[2]=math.radians(-105);cam.location=(0,-1.0,1.55);target=Vector((0,2.3,1.15));cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler();cam_data.type='PERSP';cam_data.lens=22;scene.render.resolution_x=1000;scene.render.resolution_y=720;scene.render.filepath=REPORT+'/'+name+'-interior.png';bpy.ops.render.render(write_still=True);hinge.rotation_euler[2]=0
    return low,high

def finalize(name,kind):
    bpy.context.view_layer.update();merge_static();bpy.context.view_layer.update()
    export=[o for o in objects if o.name in bpy.data.objects]
    for o in bpy.context.selected_objects:o.select_set(False)
    for o in export:o.select_set(True)
    bpy.context.view_layer.objects.active=root
    bpy.ops.export_scene.fbx(filepath=OUT+'/'+name+'.fbx',use_selection=True,object_types={'EMPTY','MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=False,use_mesh_modifiers=True)
    bpy.ops.wm.save_as_mainfile(filepath=SOURCE+'/'+name+'.blend')
    tris=sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in export if o.type=='MESH' and not o.hide_render)
    collisions=[o.name for o in export if o.name.startswith('COL_')]
    entry={'name':name,'kind':kind,'fbx':name+'.fbx','blend':'BlenderSources/'+name+'.blend','triangles_visible':tris,'render_objects':sum(o.type=='MESH' and not o.hide_render for o in export),'collision_objects':len(collisions),'door_hinge':'DoorHinge' if kind not in ('prop','bamboo') else None,'door_leaf':'DoorLeaf' if kind not in ('prop','bamboo') else None,'threshold_marker':'DoorThreshold' if kind not in ('prop','bamboo') else None,'outside_marker':'DoorOutside' if kind not in ('prop','bamboo') else None,'room_marker':'RoomCenter' if kind not in ('prop','bamboo') else None,'collision_meshes':collisions}
    manifest['models'].append(entry);open(REPORT+'/Manifest.json','w',encoding='utf-8').write(json.dumps(manifest,ensure_ascii=False,indent=2))
    low,high=render_preview(name);entry['blender_bounds']={'min':list(low),'max':list(high)};open(REPORT+'/Manifest.json','w',encoding='utf-8').write(json.dumps(manifest,ensure_ascii=False,indent=2));print('PRODUCTION_MODEL',name,'TRIS',tris,'MESHES',entry['render_objects'],flush=True)

build_house('MachiyaTeaHouse',4.6,4.4,2.6,'tea','Teal',1.35)
build_house('FisherCottage',4.2,3.8,2.55,'fisher','Slate',1.15)
build_house('LoftAtelier',4.8,4.8,2.55,'atelier','Jade',1.45)
build_house('TownGable',4.2,4.3,2.6,'town','Teal',2.05)

# Two purposeful reusable Japanese garden props, used directly on Bến Đông by the layout pass.
bpy.ops.wm.read_factory_settings(use_empty=True);M={};objects=[];root=None;palette();root=empty('StoneLantern');root.parent=None;static=empty('LOD0',parent=root);lantern((0,0,0),True);finalize('StoneLantern','prop')
bpy.ops.wm.read_factory_settings(use_empty=True);M={};objects=[];root=None;palette();root=empty('BambooClump');root.parent=None;static=empty('LOD0',parent=root)
for j,(x,y,h) in enumerate([(-.38,-.2,3.1),(.15,-.15,3.65),(.42,.26,2.85),(-.10,.42,3.4)]):
    cylinder('BambooStem',(x,y,h/2),.055,h,'JI_Bamboo_Stem',8)
    for z in [k*.4+.2 for k in range(int(h/.4))]:cylinder('BambooNode',(x,y,z),.068,.035,'JI_Bamboo_Stem',8)
    for k in range(7):
        z=h*.45+k*.19;a=j*1.4+k*2.5;end=Vector((x+math.cos(a)*.65,y+math.sin(a)*.65,z+.13));start=Vector((x,y,z));beam('BambooBranch',start,end,.014,'JI_Bamboo_Stem')
        for leaf in range(3):
            c=start.lerp(end,.48+leaf*.17);direction=Vector((math.cos(a+leaf*.45),math.sin(a+leaf*.45),.1));side=Vector((-direction.y,direction.x,0))*.07;tip=c+direction*.38
            mesh_obj('BambooLeaf',[tuple(c),tuple(c+direction*.13+side),tuple(tip),tuple(c+direction*.13-side)],[(0,1,2,3),(3,2,1,0)],'JI_Bamboo_Leaf')
finalize('BambooClump','bamboo')
open(REPORT+'/SourceNotes.txt','w',encoding='utf-8').write('Original procedural Blender production kit for ISLAND LIFE. No copied source model, network download, paid service or AI generator. Human-scale dimensions; use imported marker empties to resolve axes. All windows/doors are real openings; separate COL_* meshes are collider-only and must have renderers disabled after Unity import. DoorHinge+DoorLeaf stay dynamic; fixed visible geometry is merged by material. Source .blend files and generation script retained.\n')
print('KIT_COMPLETE',flush=True)
