"""Original harbor fleet. Logical coordinates throughout are Unity X/Y/Z.

Run with Blender --background --python this_file.py. No imported assets, add-ons,
network services, authored crew, lights, or collision objects are used.
"""
import bpy
import math
import json
import os
from pathlib import Path
from mathutils import Vector, Matrix

PROJECT = Path(__file__).resolve().parents[2]
REPORT = PROJECT / 'SketchfabReports' / 'ModernHarbor'
MODELS = PROJECT / 'Assets' / 'IslandLifeFinal' / 'ModernHarbor' / 'Models'
SOURCES = REPORT / 'source'
for directory in (REPORT, MODELS, SOURCES):
    directory.mkdir(parents=True, exist_ok=True)

# U coordinates are retained explicitly in the manifest; orientation empties make
# any FBX importer basis conversion measurable without guessing axis conventions.
def cv(p): return Vector((p[0], -p[2], p[1]))
def uv(p): return (p.x, p.z, -p.y)

PALETTE = {
    'HullNavy': ((.035,.105,.18,1), .30, .12),
    'HullTeal': ((.055,.29,.29,1), .30, .10),
    'Enamel': ((.88,.87,.78,1), .29, .12),
    'Steel': ((.48,.55,.58,1), .26, .72),
    'Teak': ((.38,.205,.087,1), .65, .0),
    'Glass': ((.10,.26,.31,.32), .16, .12),
    'Rubber': ((.025,.032,.036,1), .78, .0),
    'SafetyOrange': ((.95,.28,.045,1), .40, .0),
    'Dark': ((.055,.075,.083,1), .55, .12),
}
MATS = {}
ROOT = None
ANCHORS = {}
MANIFEST = []

def materials():
    global MATS
    MATS = {}
    for name,(color,roughness,metallic) in PALETTE.items():
        mat = bpy.data.materials.new(name)
        mat.diffuse_color = color
        mat.use_nodes = True
        bsdf = mat.node_tree.nodes.get('Principled BSDF')
        bsdf.inputs['Base Color'].default_value = color
        bsdf.inputs['Roughness'].default_value = roughness
        bsdf.inputs['Metallic'].default_value = metallic
        if name == 'Glass':
            bsdf.inputs['Alpha'].default_value = color[3]
            bsdf.inputs['Transmission Weight'].default_value = .16
            mat.surface_render_method = 'DITHERED'
        MATS[name] = mat

def attach(obj, mat=None):
    obj.parent = ROOT
    if mat is not None: obj.data.materials.append(MATS[mat])
    return obj

def mesh(name, verts, faces, mat, bevel=0):
    data=bpy.data.meshes.new(name)
    data.from_pydata([cv(p) for p in verts], [], faces)
    data.update()
    obj=bpy.data.objects.new(name,data)
    bpy.context.collection.objects.link(obj)
    attach(obj,mat)
    if bevel:
        mod=obj.modifiers.new('Manufactured edge radii','BEVEL')
        mod.width=bevel;mod.segments=3
        mod=obj.modifiers.new('Weighted corner normals','WEIGHTED_NORMAL')
        mod.keep_sharp=True
    return obj

def box(name, center, size, mat, bevel=.008):
    x,y,z=center; a,b,c=[v*.5 for v in size]
    return mesh(name,[(x+i*a,y+j*b,z+k*c) for k in (-1,1) for j in (-1,1) for i in (-1,1)],
        [(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)],mat,bevel)

def tube(name, points, radius, mat, cyclic=False, resolution=3):
    data=bpy.data.curves.new(name,'CURVE');data.dimensions='3D'
    data.resolution_u=1;data.bevel_depth=radius;data.bevel_resolution=resolution
    spline=data.splines.new('POLY');spline.points.add(len(points)-1)
    for p,q in zip(spline.points,points): p.co=(*cv(q),1)
    spline.use_cyclic_u=cyclic
    obj=bpy.data.objects.new(name,data);bpy.context.collection.objects.link(obj)
    return attach(obj,mat)

def cyl(name, center, radius, length, mat, axis=(0,1,0), vertices=24):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=length, location=cv(center))
    obj=bpy.context.object;obj.name=name
    obj.rotation_quaternion=cv(axis).normalized().to_track_quat('Z','Y')
    obj.rotation_mode='QUATERNION'
    attach(obj,mat)
    mod=obj.modifiers.new('Soft machined edge','BEVEL');mod.width=min(.005,radius*.15);mod.segments=2
    mod=obj.modifiers.new('Weighted cylinder normals','WEIGHTED_NORMAL')
    return obj

def ring(name,center,radius,tube_radius,mat,normal=(0,0,1),segments=40):
    n=Vector(normal).normalized();seed=Vector((0,1,0))
    if abs(n.dot(seed))>.9:seed=Vector((1,0,0))
    a=n.cross(seed).normalized();b=n.cross(a).normalized()
    c=Vector(center)
    points=[tuple(c+radius*(a*math.cos(i*math.tau/segments)+b*math.sin(i*math.tau/segments))) for i in range(segments)]
    return tube(name,points,tube_radius,mat,True)

def marker(name, point):
    obj=bpy.data.objects.new(name,None);bpy.context.collection.objects.link(obj)
    obj.empty_display_type='PLAIN_AXES';obj.empty_display_size=.07
    obj.location=cv(point);obj.parent=ROOT
    ANCHORS[name]=[round(float(q),6) for q in point]
    return obj

def label(name,body,point,size=.085,side=1,mat='Enamel'):
    data=bpy.data.curves.new(name,'FONT');data.body=body
    data.align_x='CENTER';data.align_y='CENTER';data.size=size
    data.extrude=.0004;data.bevel_depth=.00015;data.bevel_resolution=1
    obj=bpy.data.objects.new(name,data);bpy.context.collection.objects.link(obj)
    obj.location=cv(point)
    # Right side lettering reads from stern toward bow; left is reversed.
    bx=cv((0,0,-side));by=cv((0,1,0));bz=cv((side,0,0))
    obj.matrix_world=Matrix(((bx.x,by.x,bz.x,obj.location.x),(bx.y,by.y,bz.y,obj.location.y),
                            (bx.z,by.z,bz.z,obj.location.z),(0,0,0,1)))
    return attach(obj,mat)

def hull(name,beam,zs,factors,mat='HullNavy',deck=.18):
    verts=[]
    for z,f in zip(zs,factors):
        w=beam*.5*f
        lift=.055*max(0,(z-zs[-3])/(zs[-1]-zs[-3]))
        # Open upper edge; a separate recessed working deck closes the interior.
        for x,y in [(-w,.26+lift),(-w*.96,.055),(-w*.72,-.105),(0,-.18),
                    (w*.72,-.105),(w*.96,.055),(w,.26+lift)]:
            verts.append((x,y,z))
    faces=[]
    for i in range(len(zs)-1):
        for j in range(6):
            a=i*7+j;faces.append((a,a+1,a+8,a+7))
    faces.append(tuple(range(6,-1,-1)))
    faces.append(tuple(range((len(zs)-1)*7,len(zs)*7)))
    outer=mesh(name+' • formed chine hull',verts,faces,mat,.006)
    outline=[(-beam*.5*f*.94,deck,z) for z,f in zip(zs,factors)]
    outline += [(beam*.5*f*.94,deck,z) for z,f in reversed(list(zip(zs,factors)))]
    mesh(name+' • recessed working deck',outline,[tuple(range(len(outline)))],'Teak',.003)
    # Coaming has thickness and a contrasting cap; no flat lid across the cockpit.
    for side in (-1,1):
        v=[]
        for z,f in zip(zs,factors):
            w=beam*.5*f;lift=.055*max(0,(z-zs[-3])/(zs[-1]-zs[-3]))
            v.extend([(side*w,.26+lift,z),(side*w*.93,.26+lift,z),(side*w*.94,deck,z)])
        fs=[]
        for i in range(len(zs)-1):
            a=i*3;fs.extend([(a,a+3,a+4,a+1),(a+1,a+4,a+5,a+2)])
        mesh(name+' • '+('port' if side<0 else 'starboard')+' solid gunwale',v,fs,'Enamel',.003)
        tube(name+' • continuous rubber rubbing strake',[(side*beam*.5*f,.125,z) for z,f in zip(zs,factors)],.012,'Rubber')
        tube(name+' • sheer stripe',[(side*beam*.5*f*.985,.205,z) for z,f in zip(zs,factors)],.008,'Enamel')
    return outer

def planks(halfwidth,z0,z1,spacing=.07,deck=.18):
    # Fine inset caulking lines add timber rhythm without texture dependencies.
    count=int(halfwidth*2/spacing)
    for i in range(1,count):
        x=-halfwidth+i*halfwidth*2/count
        tube('Teak deck • caulking seam',[(x,deck+.002,z0),(x,deck+.002,z1)],.0012,'Dark',resolution=1)

def rail(name,x,zs,deck=.18,top=.56):
    tube(name+' top handrail',[(x,top,z) for z in zs],.009,'Steel')
    tube(name+' lower lifeline',[(x,deck+.13,z) for z in zs],.004,'Steel')
    for z in zs:
        tube(name+' welded stanchion',[(x,deck+.015,z),(x,top,z)],.007,'Steel')
        box(name+' stanchion foot',(x,deck+.012,z),(.035,.018,.04),'Steel',.003)

def cleat(x,z,deck=.26):
    box('Mooring cleat foot',(x,deck+.008,z),(.08,.018,.035),'Steel',.006)
    tube('Mooring cleat horns',[(x-.052,deck+.045,z),(x+.052,deck+.045,z)],.009,'Steel')
    for s in (-1,1):tube('Mooring cleat neck',[(x+s*.027,deck+.01,z),(x+s*.027,deck+.045,z)],.008,'Steel')

def fender(x,z,radius=.038,y=.07):
    # Vertical capsule body, rope, and contrasting retaining bands.
    cyl('Hanging rubber fender',(x,y,z),radius,.22,'Rubber')
    for yy in (y-.09,y+.09):ring('Fender retaining rib',(x,yy,z),radius,.004,'Dark',(0,1,0),24)
    tube('Fender lanyard',[(x,y+.11,z),(x*.97,.30,z)],.0025,'Teak',resolution=1)

def life_ring(point,r=.105,normal=(1,0,0)):
    ring('Lifebuoy orange body',point,r,.024,'SafetyOrange',normal)
    ring('Lifebuoy rescue line',point,r+.038,.003,'Enamel',normal)
    # Four broad white retaining bands visually distinguish safety equipment.
    n=Vector(normal);a=n.cross(Vector((0,1,0))).normalized();b=n.cross(a).normalized();c=Vector(point)
    for angle in (0,math.pi/2,math.pi,3*math.pi/2):
        v=a*math.cos(angle)+b*math.sin(angle)
        tube('Lifebuoy white retaining strap',[tuple(c+v*(r-.022)),tuple(c+v*(r+.022))],.009,'Enamel')

def rope_coil(center,r=.08):
    for i in range(4):
        ring('Coiled mooring rope',(center[0],center[1]+i*.004,center[2]),r-i*.012,.0035,'Teak',(0,1,0),32)

def engine(x,z,deck=.18):
    box('Outboard cowling',(x,deck+.17,z),(.18,.27,.20),'Dark',.045)
    label('Outboard HP badge','60',(x+.092,deck+.18,z),.035,1,'Enamel')
    box('Outboard mounting arm',(x,deck-.03,z+.055),(.055,.24,.065),'Steel',.008)
    box('Outboard submerged leg',(x,-.105,z),(.055,.15,.065),'Dark',.01)
    cyl('Outboard propeller hub',(x,-.15,z-.04),.025,.065,'Steel',(0,0,1))
    for j in range(3):
        a=j*math.tau/3
        tube('Outboard propeller blade',[(x,-.15,z-.07),(x+math.cos(a)*.065,-.15+math.sin(a)*.065,z-.07)],.012,'Steel')

def window(name,corners):
    mesh(name+' transparent glazing',corners,[(0,1,2,3)],'Glass')
    tube(name+' metal gasket',corners,.009,'Dark',True)

def cabin(name,xhalf,z0,z1,base=.18,sill=.48,top=.94,roof=1.0,front_rake=.16):
    # Side and front surfaces are individually modeled; windows are real panes.
    for side in (-1,1):
        x=side*xhalf
        mesh(name+' lower side enamel',[(x,base,z0),(x,base,z1),(x,sill,z1),(x,sill,z0)],[(0,1,2,3)],'Enamel',.004)
        span=(z1-z0)/3
        for j in range(3):
            a=z0+j*span+.018;b=z0+(j+1)*span-.018
            window(name+' side window',[(x,sill+.018,a),(x,sill+.018,b),(x,top-.025,b-front_rake*(j==2)),(x,top-.025,a)])
    # Front windshield is divided, lightly raked, and wrapped by a cream brow.
    mesh(name+' front lower enamel',[(-xhalf,base,z1),(xhalf,base,z1),(xhalf,sill,z1),(-xhalf,sill,z1)],[(0,1,2,3)],'Enamel',.005)
    for left,right in [(-xhalf+.015,-.018),(.018,xhalf-.015)]:
        window(name+' raked front windshield',[(left,sill+.018,z1+.001),(right,sill+.018,z1+.001),(right,top-.025,z1-front_rake),(left,top-.025,z1-front_rake)])
    # Back doorway remains open with visible jambs and a header.
    for side in (-1,1):
        x=side*(xhalf+.15)*.5
        box(name+' aft doorway wall',(x,(base+top)*.5,z0),((xhalf-.15),top-base,.028),'Enamel',.005)
    box(name+' aft doorway header',(0,top-.045,z0),(xhalf*2,.09,.035),'Enamel',.008)
    box(name+' weatherproof roof',(0,roof-.035,(z0+z1-front_rake)*.5),(xhalf*2+.12,.07,z1-z0-front_rake+.15),'Enamel',.035)
    for side in (-1,1):tube(name+' roof drip rail',[(side*(xhalf+.055),roof-.01,z0-.06),(side*(xhalf+.055),roof-.01,z1-front_rake+.06)],.006,'Steel')

def seat(name,center,width=.35,depth=.24,y=.35,mat='Enamel'):
    x,_,z=center
    box(name+' cushion',(x,y,z),(width,.065,depth),mat,.025)
    box(name+' backrest',(x,y+.13,z-depth*.42),(width,.24,.055),mat,.025)
    for side in (-1,1):tube(name+' pedestal',[(x+side*width*.30,.18,z),(x+side*width*.30,y-.03,z)],.012,'Steel')

def radar(center):
    x,y,z=center
    cyl('Radar mast',(x,y-.13,z),.017,.26,'Steel')
    box('Radome motor housing',(x,y+.02,z),(.14,.09,.14),'Enamel',.035)
    box('Marine radar scanner',(x,y+.09,z),(.46,.045,.075),'Enamel',.018)
    tube('VHF whip',[(x+.12,y-.08,z),(x+.12,y+.32,z)],.003,'Dark')

def launch():
    zs=[-2.005,-1.78,-1.2,-.35,.55,1.25,1.75,2.005]
    factors=[.77,.93,1,1,.98,.79,.40,.025]
    hull('Cabin launch',1.64,zs,factors)
    planks(.70,-1.82,-.35)
    cabin('Launch cabin',.46,-.05,1.27,.18,.49,.94,1.01,.17)
    # Forward wheel and navigator seat are visible through the actual glazing.
    box('Helm dashboard',(.18,.45,.92),(.43,.12,.22),'Dark',.025)
    ring('Launch helm wheel',(.18,.56,.78),.065,.008,'Steel',(0,0,1))
    seat('Helmsman seat',(.18,0,.35),.27,.25,.40,'Dark')
    seat('Navigator seat',(-.19,0,.35),.27,.25,.40,'Dark')
    seat('Open stern lounge',(0,0,-1.62),.97,.29,.35,'Enamel')
    box('Stern bench teak plinth',(0,.25,-1.62),(.95,.14,.28),'Teak',.016)
    box('Boarding step',(0,.21,-1.92),(.66,.06,.18),'Teak',.018)
    rail('Launch port',-.70,[-1.35,-.72,-.05,.62],top=.55)
    rail('Launch starboard',.70,[-1.35,-.72,-.05,.62],top=.55)
    tube('Swept bow pulpit',[(-.64,.55,.90),(-.39,.58,1.56),(0,.62,1.93),(.39,.58,1.56),(.64,.55,.90)],.01,'Steel')
    for x in (-.52,.52):cleat(x,-1.68)
    cleat(0,1.72,.29)
    for side in (-1,1):
        for z in (-1.00,-.15):fender(side*.811,z,.038)
        label('Launch hull name','SEABREEZE 01',(side*.801,.065,-.53),.074,side)
    life_ring((-.52,.63,.35),.10,(-1,0,0))
    rope_coil((.35,.185,-1.10),.07)
    radar((0,1.15,.40))
    tube('Launch grabrail',[(-.35,1.04,-.1),(-.35,1.075,.55)],.008,'Steel')
    tube('Launch grabrail',[(.35,1.04,-.1),(.35,1.075,.55)],.008,'Steel')
    box('Launch aft ventilation louvre',(0,.085,-2.007),(.46,.08,.008),'Dark',.003)
    for y in (.06,.08,.10):tube('Ventilation louvre blade',[(-.22,y,-2.014),(.22,y,-2.014)],.003,'Steel')
    marker('DeckPortStart',(-.50,.18,-1.10));marker('DeckPortEnd',(-.50,.18,-.20))
    marker('DeckStarboardStart',(.50,.18,-1.10));marker('DeckStarboardEnd',(.50,.18,-.20))
    marker('WorkPort',(-.50,.18,-.65));marker('WorkStarboard',(.50,.18,-.65))
    marker('Work',(0,.18,-.72));marker('Work_Helm',(.18,.18,.35))

def workboat():
    zs=[-.945,-.79,-.38,.12,.60,.92,1.135]
    factors=[.71,.94,1,1,.89,.51,.025]
    hull('Open console fishing workboat',.86,zs,factors,'HullTeal')
    planks(.29,-.70,.64,spacing=.06)
    # Player platform top is exactly .28 at z=-.24; center origin stays .18.
    box('Player operator platform',(0,.23,-.24),(.43,.10,.32),'Teak',.018)
    for i in range(5):tube('Operator platform antislip', [(-.18,.282,-.39+i*.075),(.18,.282,-.39+i*.075)],.002,'Dark',resolution=1)
    # Starboard offset console leaves the NPC and first-person forward sightline clear.
    box('Offset helm console base',(.245,.35,.265),(.17,.34,.24),'Enamel',.028)
    box('Offset helm instrument panel',(.245,.535,.25),(.185,.06,.26),'Dark',.015)
    box('Helm chartplotter screen',(.245,.571,.30),(.105,.006,.068),'Glass',.005)
    ring('Fishing helm wheel',(.245,.55,.105),.057,.007,'Steel',(0,0,1))
    for angle in (0,math.tau/3,math.tau*2/3):
        tube('Helm wheel spoke',[(.245,.55,.105),(.245+.05*math.cos(angle),.55+.05*math.sin(angle),.105)],.004,'Steel')
    cyl('Helm wheel hub',(.245,.55,.105),.015,.035,'Dark',(0,0,1))
    window('Offset console windshield',[(.125,.57,.405),(.365,.57,.405),(.365,.77,.46),(.125,.77,.46)])
    # Roof is above the .68 first person eye; all supports are at its edges.
    for x in (-.33,.33):
        for z in (-.28,.51):tube('T-top edge strut',[(x,.20,z),(x,.975,z)],.009,'Steel')
    box('Open T-top sun canopy',(0,.98,.115),(.76,.04,.91),'Enamel',.035)
    for x in (-.29,.29):tube('T-top welded longitudinal frame',[(x,.953,-.29),(x,.953,.52)],.009,'Steel')
    box('Navigation electronics housing',(.20,1.025,.15),(.12,.05,.11),'Enamel',.018)
    tube('Fishing VHF aerial',[(.20,1.05,.15),(.20,1.18,.15)],.0025,'Dark')
    # Low foredeck retains a completely open view from the operator platform.
    box('Bow dry locker',(0,.22,.79),(.28,.08,.30),'Enamel',.016)
    box('Bow locker hatch',(0,.265,.79),(.245,.015,.25),'Teak',.007)
    box('Bow hatch latch',(0,.278,.73),(.045,.012,.018),'Steel',.004)
    box('Port fish tub',(-.245,.245,-.66),(.19,.13,.24),'Enamel',.014)
    box('Fish tub inset opening',(-.245,.313,-.66),(.15,.008,.20),'Dark',.005)
    for j in range(3):
        cyl('Visible catch silver fish',(-.29+j*.045,.324,-.66),.012,.12,'Steel',(0,0,1),12)
    # Engine sits within zmin=-.96, not beyond the checked navigation envelope.
    engine(.0,-.82)
    for side in (-1,1):
        for z in (-.38,.31):fender(side*.438,z,.026,.065)
        tube('Workboat stern quarter rail',[(side*.33,.44,-.67),(side*.38,.44,-.45)],.007,'Steel')
        for z in (-.67,-.45):tube('Workboat stern rail post',[(side*.33,.25,z),(side*.33,.44,z)],.006,'Steel')
        tube('Workboat forward rail',[(side*.35,.42,.45),(side*.23,.43,.86),(side*.07,.45,1.05)],.007,'Steel')
        cleat(side*.27,-.66)
        label('Workboat registration','VT 02',(side*.413,.075,.02),.047,side)
    life_ring((-.365,.49,-.57),.073,(-1,0,0))
    rope_coil((-.18,.185,.46),.045)
    # Rod holders are empty ship equipment, not animated/authored fishing props.
    for z in (-.45,-.62):
        cyl('Stern rod holder',(.315,.37,z),.018,.16,'Steel',(0,.95,-.25),16)
        cyl('Rod holder dark mouth',(.315,.45,z-.021),.013,.003,'Dark',(0,.95,-.25),16)
    marker('DeckPortStart',(-.18,.18,.06));marker('DeckPortEnd',(-.18,.18,.35))
    marker('DeckStarboardStart',(.16,.28,-.24));marker('DeckStarboardEnd',(.045,.18,.59))
    marker('Work',(0,.18,0));marker('Work_Helm',(0,.28,-.24))
    marker('WorkPort',(-.18,.18,.06));marker('WorkStarboard',(.045,.18,.59))
    marker('PlayerOperatorPlatform',(0,.28,-.24));marker('NPCFishingStand',(0,.18,0))

def cargo_box(center,size=(.34,.30,.38),name='Freight crate'):
    x,y,z=center
    box(name+' timber case',center,size,'Teak',.012)
    for side in (-1,1):
        box(name+' corner steel binding',(x+side*size[0]*.43,y,z),(.022,size[1]+.007,size[2]+.007),'Steel',.003)
    for offset in (-.08,.08):tube(name+' lid slat seam',[(x-size[0]*.48,y+size[1]*.5+.001,z+offset),(x+size[0]*.48,y+size[1]*.5+.001,z+offset)],.0015,'Dark',resolution=1)

def ferry():
    zs=[-2.48,-2.20,-1.50,-.65,.25,1.10,1.80,2.22,2.48]
    factors=[.78,.94,1,1,1,.94,.72,.37,.025]
    hull('Coastal ferry',2.02,zs,factors,'HullNavy')
    planks(.83,-2.15,.10,spacing=.09)
    cabin('Passenger saloon',.57,.28,1.89,.18,.50,.94,1.015,.19)
    box('Main deck forward helm console',(0,.44,1.74),(.27,.18,.15),'Dark',.018)
    ring('Main deck captain wheel',(0,.54,1.645),.055,.007,'Steel',(0,0,1))
    # Cabin seats and central passage remain visible through glazing/open doorway.
    for z in (.58,1.00,1.42):
        for x in (-.34,.34):seat('Passenger seat',(x,0,z),.31,.22,.35,'HullNavy')
    cabin('Upper navigation bridge',.39,.97,1.72,1.015,1.18,1.44,1.50,.12)
    box('Bridge dashboard',(0,1.17,1.54),(.55,.08,.13),'Dark',.015)
    radar((0,1.61,1.08))
    # Twin funnels sit inboard and avoid both side walking aisles.
    for x in (-.46,.46):
        cyl('Ferry exhaust funnel',(x,1.13,.43),.045,.38,'Enamel')
        cyl('Funnel soot cap',(x,1.32,.43),.048,.055,'Dark')
    for side in (-1,1):
        rail('Ferry side aisle',side*.86,[-1.85,-1.42,-.97,-.51,-.04,.42,.88],top=.57)
        tube('Ferry bow handrail',[(side*.83,.57,1.12),(side*.65,.59,1.75),(side*.32,.61,2.25),(0,.63,2.43)],.009,'Steel')
        for z in (-1.33,-.32,.54):fender(side*1.0,z,.052,.055)
        cleat(side*.71,-2.05)
        label('Ferry side registration','ISLAND COASTAL 03',(side*.995,.065,-.51),.083,side)
        life_ring((side*.605,.69,.53),.106,(side,0,0))
    # Stern rail leaves a central boarding gate and visible recessed cargo deck.
    for side in (-1,1):
        tube('Ferry stern quarter rail',[(side*.75,.57,-2.24),(side*.24,.57,-2.24)],.009,'Steel')
        for x in (side*.75,side*.24):tube('Ferry stern gate post',[(x,.20,-2.24),(x,.57,-2.24)],.008,'Steel')
    box('Stern boarding platform',(0,.21,-2.39),(.43,.06,.18),'Steel',.015)
    box('Stern boarding platform non slip',(0,.244,-2.39),(.38,.008,.14),'Dark',.005)
    # Cargo remains inboard; no equipment is placed on the marked side aisles.
    for z in (-1.55,-1.05):
        box('Cargo pallet runners',(-.33,.205,z),(.48,.05,.44),'Teak',.006)
        cargo_box((-.33,.38,z),(.35,.30,.37))
    cargo_box((-.33,.655,-1.55),(.31,.25,.34),'Upper light freight')
    for j in range(2):
        cyl('Secured supply drum',(.35,.365,-1.72+j*.43),.12,.36,'HullTeal')
        for yy in (.23,.50):ring('Supply drum rolling hoop',(.35,yy,-1.72+j*.43),.121,.007,'Steel',(0,1,0))
        cyl('Supply drum cap',(.35,.551,-1.72+j*.43),.105,.012,'Steel')
    # Compact articulated cargo davit pivots over the hold rather than side aisle.
    cyl('Cargo davit pedestal',(.43,.35,-.38),.065,.34,'Steel')
    tube('Cargo davit boom',[(.43,.49,-.38),(.43,.88,-.38),(.05,.95,-.81)],.028,'SafetyOrange')
    tube('Cargo lifting cable',[(.05,.95,-.81),(.05,.65,-.81)],.003,'Dark')
    ring('Cargo lifting hook',(.05,.62,-.81),.027,.005,'Steel',(0,0,1),24)
    rope_coil((.50,.185,-2.02),.085)
    box('Cargo bay hatch coaming',(0,.195,-.19),(.90,.03,.09),'Steel',.008)
    # Handhold and ladder to bridge roof remain on the rear saloon bulkhead.
    for x in (-.40,-.20):tube('Bridge access ladder side',[(x,.18,.23),(x,1.03,.23)],.009,'Steel')
    for i in range(6):tube('Bridge access ladder rung',[(-.40,.25+i*.14,.23),(-.20,.25+i*.14,.23)],.006,'Steel')
    marker('DeckPortStart',(-.70,.18,-1.60));marker('DeckPortEnd',(-.70,.18,-.20))
    marker('DeckStarboardStart',(.70,.18,-1.60));marker('DeckStarboardEnd',(.70,.18,-.20))
    marker('WorkPort',(-.70,.18,-.70));marker('WorkStarboard',(.70,.18,-.70))
    marker('Work',(0,.18,-1.12));marker('Work_Cargo',(.13,.18,-.91))
    marker('Work_PassengerDoor',(0,.18,.16));marker('Work_Helm',(0,1.015,1.14))
    marker('HelmCaptain',(0,.18,1.52))

def clear_scene():
    bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
    for datablocks in (bpy.data.meshes,bpy.data.curves,bpy.data.materials,bpy.data.cameras):
        for item in list(datablocks):
            if item.users==0:datablocks.remove(item)

def freeze_geometry():
    # Export only evaluated geometry: FBX does not need live bevel/curve modifiers.
    for obj in list(ROOT.children):
        if obj.type in {'CURVE','FONT'}:
            bpy.ops.object.select_all(action='DESELECT');obj.select_set(True);bpy.context.view_layer.objects.active=obj
            bpy.ops.object.convert(target='MESH')
        if obj.type=='MESH':
            bpy.context.view_layer.objects.active=obj
            for mod in list(obj.modifiers):
                bpy.ops.object.modifier_apply(modifier=mod.name)
            for poly in obj.data.polygons:poly.use_smooth=False
            # Deterministic generated UVs on every exported mesh. Materials are
            # semantic color/physical slots; no external texture is required.
            if not obj.data.uv_layers: obj.data.uv_layers.new(name='UVMap')
            layer=obj.data.uv_layers.active.data
            for poly in obj.data.polygons:
                n=poly.normal;axis=max(range(3),key=lambda k:abs(n[k]))
                axes=[k for k in range(3) if k!=axis]
                for loop_index in poly.loop_indices:
                    co=obj.data.vertices[obj.data.loops[loop_index].vertex_index].co
                    layer[loop_index].uv=(co[axes[0]],co[axes[1]])
    bpy.context.view_layer.update()

def consolidate_materials():
    # Ships have no articulated authored parts. Joining semantic material groups
    # keeps runtime boat clones to at most nine mesh renderers rather than 100+.
    groups={}
    for obj in ROOT.children_recursive:
        if obj.type=='MESH':groups.setdefault(obj.data.materials[0].name,[]).append(obj)
    for name,objects in groups.items():
        bpy.ops.object.select_all(action='DESELECT')
        for obj in objects:obj.select_set(True)
        bpy.context.view_layer.objects.active=objects[0]
        bpy.ops.object.join()
        joined=bpy.context.object;joined.name=ROOT.name+'_'+name
    bpy.context.view_layer.update()

def bounds():
    points=[]
    for obj in ROOT.children_recursive:
        if obj.type=='MESH':
            points.extend([uv(obj.matrix_world@v.co) for v in obj.data.vertices])
    return {'min':[min(p[k] for p in points) for k in range(3)],'max':[max(p[k] for p in points) for k in range(3)]}

def preview(stem,beam,length):
    # Workbench studio lighting exists only in the render settings; no light object.
    scene=bpy.context.scene;scene.render.engine='BLENDER_WORKBENCH'
    scene.render.resolution_x=1500;scene.render.resolution_y=1080;scene.render.resolution_percentage=100
    scene.render.image_settings.file_format='PNG';scene.render.film_transparent=True
    shading=scene.display.shading;shading.light='STUDIO';shading.studiolight_rotate_z=.40
    shading.color_type='MATERIAL';shading.show_shadows=True;shading.show_cavity=True
    shading.cavity_type='BOTH';shading.curvature_ridge_factor=1.2;shading.curvature_valley_factor=1.1
    shading.show_specular_highlight=True;shading.show_object_outline=False
    scene.view_settings.view_transform='Standard'
    bpy.ops.object.camera_add(location=cv((length*.83,length*.65,-length*.92)))
    camera=bpy.context.object;camera.name='Preview camera • not exported'
    target=cv((0,.40,0));camera.rotation_euler=(target-camera.location).to_track_quat('-Z','Y').to_euler()
    camera.data.type='ORTHO';camera.data.ortho_scale=length*1.20
    scene.camera=camera;scene.render.filepath=str(REPORT/(stem+'-preview.png'))
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(camera,do_unlink=True)

def build(stem,author,limit):
    global ROOT,ANCHORS
    clear_scene();materials();ANCHORS={}
    ROOT=bpy.data.objects.new(stem,None);bpy.context.collection.objects.link(ROOT)
    ROOT.empty_display_type='PLAIN_AXES';ROOT['source']='Original procedural authored geometry'
    ROOT['logical_coordinates']='Unity X right, Y up, Z bow; Blender X right, -Y bow, Z up'
    ROOT['deck_height_unity']=.18
    marker('U_Origin',(0,0,0));marker('U_Bow',(0,0,1));marker('U_Up',(0,1,0))
    author();freeze_geometry();consolidate_materials()
    b=bounds();size=[b['max'][k]-b['min'][k] for k in range(3)]
    if size[0]>limit[0]+.002 or size[2]>limit[1]+.002:
        raise RuntimeError(f'{stem} exceeds footprint {size} > {limit}')
    if stem=='ModernWorkboat' and (b['min'][2]<-.961 or b['max'][2]>1.151):
        raise RuntimeError(f'Fishing workboat exceeds navigation Z bounds: {b}')
    counts={'meshes':len([o for o in ROOT.children_recursive if o.type=='MESH']),
            'vertices':sum(len(o.data.vertices) for o in ROOT.children_recursive if o.type=='MESH'),
            'triangles':sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in ROOT.children_recursive if o.type=='MESH')}
    ROOT['unity_bounds_json']=json.dumps(b);ROOT['anchors_json']=json.dumps(ANCHORS)
    blend=SOURCES/(stem+'.blend');fbx=MODELS/(stem+'.fbx')
    bpy.ops.wm.save_as_mainfile(filepath=str(blend))
    bpy.ops.object.select_all(action='DESELECT');ROOT.select_set(True)
    for obj in ROOT.children_recursive:obj.select_set(True)
    bpy.context.view_layer.objects.active=ROOT
    bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={'MESH','EMPTY'},
        apply_unit_scale=True,global_scale=1.0,apply_scale_options='FBX_SCALE_NONE',
        axis_forward='-Z',axis_up='Y',use_space_transform=True,bake_space_transform=False,
        use_mesh_modifiers=True,mesh_smooth_type='FACE',add_leaf_bones=False,bake_anim=False,
        path_mode='AUTO',use_custom_props=True,use_triangles=True)
    info={'name':stem,'fbx':str(fbx.relative_to(PROJECT)),'source':str(blend.relative_to(PROJECT)),
          'boundsUnity':b,'sizeUnity':size,'anchorsUnity':dict(ANCHORS),'geometry':counts,
          'materials':list(PALETTE),'crewAuthored':False,'lights':0,'colliders':0,
          'basis':{'UnityOrigin':[0,0,0],'UnityBow':[0,0,1],'UnityUp':[0,1,0],
                   'BlenderOrigin':[0,0,0],'BlenderBow':[0,-1,0],'BlenderUp':[0,0,1]}}
    MANIFEST.append(info)
    (REPORT/'fleet-manifest.json').write_text(json.dumps(MANIFEST,indent=2),encoding='utf-8')
    print('MODEL_VALIDATED '+json.dumps(info),flush=True)
    preview(stem,limit[0],limit[1])

build('ModernLaunch',launch,(1.72,4.05))
build('ModernWorkboat',workboat,(.94,2.30))
build('ModernFerry',ferry,(2.12,5.00))
print('MODERN_HARBOR_EXPORT_COMPLETE',flush=True)
