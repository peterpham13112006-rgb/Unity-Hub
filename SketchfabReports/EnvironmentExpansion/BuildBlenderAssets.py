import bpy, math, random, json, os
from mathutils import Vector
BASE=r'D:\SQL\DUANLON\IslandSurvival3D'
OUT=os.path.join(BASE,'Assets','IslandLifeFinal','EnvironmentExpansion','Models')
os.makedirs(OUT,exist_ok=True)
col=bpy.data.collections.new('IslandLife Production Assets');bpy.context.scene.collection.children.link(col)
palette={
 'Skin':(.58,.32,.19,1),'Shirt':(.075,.25,.29,1),'Trousers':(.24,.19,.13,1),
 'Leather':(.15,.075,.033,1),'Hair':(.065,.028,.015,1),'Ivory':(.88,.81,.66,1),
 'Eye':(.025,.035,.03,1),'Scarf':(.85,.39,.075,1),'Brass':(.61,.41,.14,1),
 'Leaf':(.17,.40,.10,1),'LeafLight':(.29,.52,.13,1),'Bark':(.29,.16,.065,1),'Fruit':(.90,.55,.065,1)}
mats={}
for name,c in palette.items():
 m=bpy.data.materials.new('IL_'+name);m.use_nodes=True
 node=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
 node.inputs['Base Color'].default_value=c;node.inputs['Roughness'].default_value=.78
 m.diffuse_color=c;mats[name]=m

def relink(o):
 for c in list(o.users_collection):c.objects.unlink(o)
 col.objects.link(o);return o
def mesh(name,vs,fs,mat,groups=None):
 me=bpy.data.meshes.new(name);me.from_pydata(vs,[],fs);me.update()
 o=bpy.data.objects.new(name,me);col.objects.link(o);o.data.materials.append(mats[mat])
 for face in me.polygons:face.use_smooth=True
 if groups:
  names=set(k for g in groups for k in g)
  for n in names:
   vg=o.vertex_groups.new(name=n)
   for i,g in enumerate(groups):
    if g.get(n,0)>0:vg.add([i],g[n],'REPLACE')
 return o
def skinweight(a,b,t):return {a:1-t,b:t} if a!=b else {a:1}
def rings(name,sections,mat,n=16):
 vs=[];fs=[];gs=[]
 for x,y,z,rx,ry,w in sections:
  for j in range(n):
   t=2*math.pi*j/n;vs.append((x+rx*math.cos(t),y+ry*math.sin(t),z));gs.append(w)
 for i in range(len(sections)-1):
  for j in range(n):
   a=i*n+j;b=i*n+(j+1)%n;fs.append((a,b,b+n,a+n))
 fs.extend([tuple(range(n-1,-1,-1)),tuple((len(sections)-1)*n+j for j in range(n))])
 return mesh(name,vs,fs,mat,gs)
def ell(name,at,scale,mat,bone=None,segments=16,rings_count=10):
 bpy.ops.mesh.primitive_uv_sphere_add(segments=segments,ring_count=rings_count,location=at)
 o=relink(bpy.context.object);o.name=name;o.scale=scale
 bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
 o.data.materials.append(mats[mat])
 for p in o.data.polygons:p.use_smooth=True
 if bone:o.vertex_groups.new(name=bone).add(list(range(len(o.data.vertices))),1,'REPLACE')
 return o
def box(name,at,size,mat,bone=None):
 bpy.ops.mesh.primitive_cube_add(size=1,location=at);o=relink(bpy.context.object);o.name=name;o.scale=size
 bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);o.data.materials.append(mats[mat])
 bev=o.modifiers.new('Soft worn edges','BEVEL');bev.width=.018;bev.segments=2
 bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=bev.name)
 if bone:o.vertex_groups.new(name=bone).add(list(range(len(o.data.vertices))),1,'REPLACE')
 return o
def join(objs,name):
 bpy.ops.object.select_all(action='DESELECT')
 for o in objs:o.select_set(True)
 bpy.context.view_layer.objects.active=objs[0];bpy.ops.object.join();o=objs[0];o.name=name
 return o
def export(root,objects,name):
 bpy.ops.object.select_all(action='DESELECT')
 for o in [root]+objects:o.select_set(True)
 bpy.context.view_layer.objects.active=root
 old=root.location.copy();root.location=(0,0,0)
 bpy.ops.export_scene.fbx(filepath=os.path.join(OUT,name+'.fbx'),use_selection=True,add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=True,bake_anim_use_nla_strips=False,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_ALL',path_mode='AUTO')
 root.location=old

def human(name,female=False):
 ar=bpy.data.armatures.new(name+'_Skeleton');root=bpy.data.objects.new(name,ar);col.objects.link(root)
 bpy.context.view_layer.objects.active=root;root.select_set(True);bpy.ops.object.mode_set(mode='EDIT')
 specs=[('Pelvis',None,(0,0,.92),(0,0,1.06)),('Spine','Pelvis',(0,0,1.06),(0,0,1.25)),('Chest','Spine',(0,0,1.25),(0,0,1.48)),('Neck','Chest',(0,0,1.48),(0,0,1.58)),('Head','Neck',(0,0,1.58),(0,0,1.92))]
 for side,sgn in [('L',-1),('R',1)]:
  specs += [(f'UpperArm_{side}','Chest',(sgn*.205,0,1.43),(sgn*.285,0,1.12)),(f'Forearm_{side}',f'UpperArm_{side}',(sgn*.285,0,1.12),(sgn*.31,0,.87)),(f'Hand_{side}',f'Forearm_{side}',(sgn*.31,0,.87),(sgn*.31,-.01,.76)),(f'Thigh_{side}','Pelvis',(sgn*.10,0,.94),(sgn*.11,0,.53)),(f'Shin_{side}',f'Thigh_{side}',(sgn*.11,0,.53),(sgn*.11,0,.15)),(f'Foot_{side}',f'Shin_{side}',(sgn*.11,0,.15),(sgn*.11,-.14,.06))]
 for n,parent,head,tail in specs:
  b=ar.edit_bones.new(n);b.head=head;b.tail=tail
  if parent:b.parent=ar.edit_bones[parent]
 bpy.ops.object.mode_set(mode='OBJECT');root.select_set(False)
 parts=[]
 shoulder=.205 if not female else .184
 parts.append(rings('Tunic',[(0,0,.88,.155,.102,{'Pelvis':1}),(0,0,1.02,.155,.106,skinweight('Pelvis','Spine',.25)),(0,0,1.17,.144,.10,skinweight('Spine','Chest',.35)),(0,0,1.35,shoulder,.111,{'Chest':1}),(0,0,1.43,shoulder*.89,.096,{'Chest':1}),(0,0,1.49,.078,.068,skinweight('Chest','Neck',.6))],'Shirt',20))
 parts.append(rings('Neck',[(0,0,1.44,.07,.065,{'Neck':1}),(0,0,1.61,.073,.067,{'Head':1})],'Skin'))
 parts.append(rings('Face',[(0,-.005,1.56,.063,.062,{'Head':1}),(0,-.01,1.60,.098,.088,{'Head':1}),(0,0,1.69,.139,.114,{'Head':1}),(0,.005,1.80,.143,.12,{'Head':1}),(0,.01,1.89,.113,.102,{'Head':1}),(0,.01,1.93,.04,.045,{'Head':1})],'Skin',24))
 parts.append(rings('HairCap',[(0,.025,1.76,.139,.105,{'Head':1}),(0,.015,1.87,.147,.125,{'Head':1}),(0,.015,1.945,.111,.099,{'Head':1}),(0,.015,1.963,.025,.025,{'Head':1})],'Hair',24))
 for side,sg in [('L',-1),('R',1)]:
  ua,fa,ha=f'UpperArm_{side}',f'Forearm_{side}',f'Hand_{side}'
  th,sh,fo=f'Thigh_{side}',f'Shin_{side}',f'Foot_{side}'
  parts.append(rings('Sleeve_'+side,[(sg*.19,0,1.43,.09,.087,skinweight('Chest',ua,.75)),(sg*.236,0,1.31,.081,.08,{ua:1}),(sg*.26,0,1.24,.072,.074,{ua:1})],'Shirt'))
  parts.append(rings('Arm_'+side,[(sg*.24,0,1.32,.071,.07,{ua:1}),(sg*.28,0,1.16,.065,.063,skinweight(ua,fa,.15)),(sg*.286,0,1.105,.063,.061,skinweight(ua,fa,.6)),(sg*.30,0,.96,.051,.05,{fa:1}),(sg*.31,0,.86,.043,.041,skinweight(fa,ha,.7)),(sg*.31,-.01,.78,.038,.029,{ha:1})],'Skin'))
  parts.append(rings('Trouser_'+side,[(sg*.093,0,.95,.104,.108,{th:1}),(sg*.106,0,.78,.094,.09,{th:1}),(sg*.11,0,.57,.074,.072,skinweight(th,sh,.15)),(sg*.11,0,.51,.073,.07,skinweight(th,sh,.6)),(sg*.11,0,.34,.06,.063,{sh:1}),(sg*.11,0,.22,.055,.06,{sh:1})],'Trousers'))
  parts.append(rings('Boot_'+side,[(sg*.11,-.055,.035,.073,.14,{fo:1}),(sg*.11,-.055,.08,.077,.145,{fo:1}),(sg*.11,-.03,.15,.065,.093,skinweight(fo,sh,.1)),(sg*.11,0,.24,.061,.066,{sh:1}),(sg*.11,0,.29,.064,.069,{sh:1})],'Leather'))
  parts.append(ell('Ear_'+side,(sg*.143,.005,1.73),(.029,.025,.047),'Skin','Head'))
  parts.append(ell('EyeWhite_'+side,(sg*.054,-.108,1.758),(.029,.016,.018),'Ivory','Head'))
  parts.append(ell('Pupil_'+side,(sg*.054,-.122,1.756),(.013,.007,.013),'Eye','Head'))
  parts.append(box('Brow_'+side,(sg*.055,-.115,1.79),(.062,.013,.012),'Hair','Head'))
 parts.append(ell('Nose',(0,-.125,1.714),(.023,.031,.039),'Skin','Head'))
 parts.append(ell('Mouth',(0,-.092,1.645),(.039,.017,.008),'Leather','Head'))
 parts.append(rings('Belt',[(0,0,.925,.162,.113,{'Pelvis':1}),(0,0,.98,.165,.115,{'Pelvis':1})],'Leather',24))
 parts.append(box('Buckle',(0,-.118,.955),(.051,.015,.041),'Brass','Pelvis'))
 parts.append(rings('Scarf',[(0,0,1.47,.105,.09,{'Neck':1}),(0,0,1.52,.093,.081,{'Neck':1})],'Scarf',20))
 if female:
  parts.append(ell('TiedHair',(0,.119,1.69),(.083,.087,.18),'Hair','Head'))
 body=join(parts,name+'_Body')
 hat=rings(name+'_Hat',[(0,0,1.92,.25,.23,{'Head':1}),(0,0,1.945,.25,.23,{'Head':1}),(0,0,1.95,.15,.145,{'Head':1}),(0,0,2.06,.13,.123,{'Head':1}),(0,0,2.08,.10,.10,{'Head':1})],'Ivory',32)
 pack=box(name+'_Pack',(0,.155,1.23),(.25,.15,.31),'Leather','Chest')
 objs=[body,hat,pack]
 for o in objs:
  o.parent=root;mo=o.modifiers.new('Skeleton skin','ARMATURE');mo.object=root
  bpy.context.view_layer.objects.active=o;bpy.ops.object.select_all(action='DESELECT');o.select_set(True)
  bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project();bpy.ops.object.mode_set(mode='OBJECT')
 root.animation_data_create()
 for action_name,length in [('Idle',48),('Walk',32),('Run',22),('Jump',30),('Swim',40)]:
  act=bpy.data.actions.new(name+'_'+action_name);act.use_fake_user=True;root.animation_data.action=act
  for f in range(1,length+1,2):
   phase=(f-1)/(length-1)*math.tau
   for b in root.pose.bones:b.rotation_mode='XYZ';b.rotation_euler=(0,0,0);b.location=(0,0,0)
   if action_name in ('Walk','Run','Swim'):
    amp=.42 if action_name=='Walk' else .70 if action_name=='Run' else .22
    for side,off in [('L',0),('R',math.pi)]:
     a=math.sin(phase+off)
     root.pose.bones['Thigh_'+side].rotation_euler.x=a*amp
     root.pose.bones['Shin_'+side].rotation_euler.x=-max(0,-a)*amp*.95
     root.pose.bones['Foot_'+side].rotation_euler.x=-a*amp*.35
     root.pose.bones['UpperArm_'+side].rotation_euler.x=-a*amp*.8
     root.pose.bones['Forearm_'+side].rotation_euler.x=-.2-max(0,a)*amp*.4
     if action_name=='Swim':root.pose.bones['UpperArm_'+side].rotation_euler.x=-1.3-a*.4
    root.pose.bones['Pelvis'].location.y=abs(math.sin(phase))*(.025 if action_name=='Walk' else .045)
   elif action_name=='Jump':
    t=(f-1)/(length-1);bend=math.sin(math.pi*t)
    for side in ['L','R']:
     root.pose.bones['Thigh_'+side].rotation_euler.x=.4*bend;root.pose.bones['Shin_'+side].rotation_euler.x=-.8*bend;root.pose.bones['UpperArm_'+side].rotation_euler.x=-.6*bend
   else:root.pose.bones['Chest'].rotation_euler.x=math.sin(phase)*.018
   for b in root.pose.bones:
    b.keyframe_insert(data_path='rotation_euler',frame=f,group=b.name)
    if b.name=='Pelvis':b.keyframe_insert(data_path='location',frame=f,group=b.name)
 root.animation_data.action=None
 for b in root.pose.bones:b.rotation_euler=(0,0,0);b.location=(0,0,0)
 root.location=(6 if not female else 10,0,0)
 export(root,objs,name)
 return root

def mango():
 root=bpy.data.objects.new('MangoTree',None);col.objects.link(root);objs=[]
 objs.append(rings('Mango_Trunk',[(0,0,0,.16,.14,{}),(.06,0,.9,.12,.11,{}),(.0,0,1.8,.08,.08,{}),(0,0,2.5,.03,.03,{})],'Bark'))
 random.seed(27011)
 for i in range(8):
  a=i*math.tau/8;at=(math.cos(a)*.7,math.sin(a)*.65,2.35+random.random()*.35)
  objs.append(ell('Mango_Canopy',at,(.85,.73,.65),'Leaf' if i%2 else 'LeafLight',segments=12,rings_count=6))
  for j in range(3):
   fruit=(at[0]+random.uniform(-.45,.45),at[1]+random.uniform(-.4,.4),at[2]-.5-random.random()*.2)
   objs.append(ell('Mango_Fruit',fruit,(.075,.06,.12),'Fruit',segments=8,rings_count=6))
 o=join(objs,'MangoTree_LOD0');o.parent=root
 low=o.copy();low.data=o.data.copy();col.objects.link(low);low.name='MangoTree_LOD1'
 dec=low.modifiers.new('Low detail canopy','DECIMATE');dec.ratio=.34;bpy.context.view_layer.objects.active=low;bpy.ops.object.modifier_apply(modifier=dec.name)
 root.location=(15,0,0);export(root,[o,low],'MangoTree');low.hide_set(True);return root
def banana():
 root=bpy.data.objects.new('BananaPlant',None);col.objects.link(root);objs=[]
 objs.append(rings('Banana_Stem',[(0,0,0,.15,.13,{}),(.04,0,1,.12,.1,{}),(0,0,2.15,.065,.065,{})],'Bark'))
 for i in range(9):
  a=i*math.tau/9;vs=[];faces=[]
  for j in range(9):
   t=j/8;dist=t*1.45;width=math.sin(math.pi*t)*.24
   for side in [-1,0,1]:
    vs.append((math.cos(a)*dist-math.sin(a)*width*side,math.sin(a)*dist+math.cos(a)*width*side,2.0+.65*math.sin(math.pi*t*.85)-.6*t+(.04 if side==0 else 0)))
   if j:
    n=j*3
    for k in [0,1]:faces.extend([(n-3+k,n-2+k,n+1+k,n+k),(n+k,n+1+k,n-2+k,n-3+k)])
  objs.append(mesh('Banana_Leaf',vs,faces,'Leaf' if i%2 else 'LeafLight'))
 for j in range(14):
  a=j*2.4;objs.append(ell('Banana_Fruit',(.22+math.cos(a)*.12,math.sin(a)*.12,1.65-j*.018),(.035,.035,.14),'Fruit',segments=8,rings_count=6))
 o=join(objs,'BananaPlant_LOD0');o.parent=root
 low=o.copy();low.data=o.data.copy();col.objects.link(low);low.name='BananaPlant_LOD1';dec=low.modifiers.new('Low detail leaves','DECIMATE');dec.ratio=.4;bpy.context.view_layer.objects.active=low;bpy.ops.object.modifier_apply(modifier=dec.name)
 root.location=(20,0,0);export(root,[o,low],'BananaPlant');low.hide_set(True);return root

hero=human('ExplorerMale');woman=human('VillagerFemale',True);tree=mango();plant=banana()
source=os.path.join(BASE,'SketchfabReports','EnvironmentExpansion','IslandLifeProductionAssets.blend')
bpy.data.libraries.write(source,{col},fake_user=True)
print(json.dumps({'exported':sorted(os.listdir(OUT)),'source':source,'objects':len(col.objects),'bones':len(hero.data.bones)}))
