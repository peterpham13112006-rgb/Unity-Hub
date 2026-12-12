import bpy,math,json,re
from pathlib import Path
from mathutils import Vector
BASE=Path(r'D:/SQL/DUANLON/IslandSurvival3D');OUT=BASE/'Assets/IslandLifeFinal/SMGSlum';REPORT=BASE/'SketchfabReports/SMGSlum'
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(BASE/'Assets/3d/slum-area-village-lowpoly/source/__Geometry (1).fbx'))
meshes=[o for o in bpy.data.objects if o.type=='MESH'];manifest={'materials':[],'objects':[],'scale':.23,'center':[111,-10],'source':'User supplied slum-area-village-lowpoly/source/__Geometry (1).fbx. Original layout/UV and packed textures retained.'}
for o in list(meshes):
 if o.data.materials and all(m and m.name in ['CHS_water','CHS_water_shadow'] for m in o.data.materials):meshes.remove(o);bpy.data.objects.remove(o,do_unlink=True)
for m in set(m for o in meshes for m in o.data.materials if m):
 old=m.name;node=next((n for n in m.node_tree.nodes if n.type=='TEX_IMAGE' and n.image),None) if m.use_nodes else None;tex=''
 if node:
  im=node.image;fname=im.filepath.replace('\\','/').split('/')[-1];p=BASE/'Assets/3d/slum-area-village-lowpoly/textures'/fname
  if p.exists():im=bpy.data.images.load(str(p),check_existing=False);node.image=im
  if len(im.pixels)==0:raise Exception('Missing Slum texture '+old)
  tex='Slum_'+old+'.png';im.filepath_raw=str(OUT/'Textures'/tex);im.file_format='PNG';im.save()
 m.name='Slum_'+old;manifest['materials'].append({'name':m.name,'texture':tex,'cutout':'strapce' in old or 'plachta' in old})
for o in meshes:
 w=o.matrix_world.copy();o.parent=None;o.matrix_world=w;o.data=o.data.copy()
bpy.ops.object.select_all(action='DESELECT')
for o in meshes:o.select_set(True)
bpy.context.view_layer.objects.active=meshes[0];bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
center=Vector((11.5699577,-41.8957024,0))
for o in meshes:
 for v in o.data.vertices:v.co=(v.co-center)*.23
 o.data.update();manifest['objects'].append({'name':o.name,'floor':'floor' in o.name.lower(),'verts':len(o.data.vertices)})
bpy.ops.export_scene.fbx(filepath=str(OUT/'Models/SlumVillage.fbx'),use_selection=True,object_types={'MESH'},bake_anim=False,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_ALL')
(REPORT/'SlumManifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf8')
bpy.ops.wm.save_as_mainfile(filepath=str(REPORT/'SlumProduction.blend'))
print('SLUM_READY',len(meshes),len(manifest['materials']),flush=True)
