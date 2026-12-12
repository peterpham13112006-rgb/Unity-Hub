import bpy,math,os
from mathutils import Vector
BASE='D:/SQL/DUANLON/IslandSurvival3D';OUT=BASE+'/Assets/IslandLifeFinal/NPCOccupations/Models';os.makedirs(OUT,exist_ok=True)
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
wood=bpy.data.materials.new('WorkWood');wood.diffuse_color=(.31,.18,.075,1)
iron=bpy.data.materials.new('WorkIron');iron.diffuse_color=(.22,.25,.25,1)
def cube(n,p,s,m):
 bpy.ops.mesh.primitive_cube_add(size=1,location=p);o=bpy.context.object;o.name=n;o.scale=s;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);o.data.materials.append(m);b=o.modifiers.new('Worn edges','BEVEL');b.width=.015;b.segments=2;bpy.ops.object.modifier_apply(modifier=b.name);return o
def shaft(n):
 bpy.ops.mesh.primitive_cylinder_add(vertices=12,radius=.021,depth=.95,location=(0,0,.475));o=bpy.context.object;o.name=n;o.data.materials.append(wood);return o
def export(parts,n):
 bpy.ops.object.select_all(action='DESELECT')
 for o in parts:o.select_set(True)
 bpy.context.view_layer.objects.active=parts[0];bpy.ops.object.join();o=parts[0];bpy.context.scene.cursor.location=(0,0,0);bpy.ops.object.origin_set(type='ORIGIN_CURSOR');bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project();bpy.ops.object.mode_set(mode='OBJECT');bpy.ops.export_scene.fbx(filepath=OUT+'/'+n+'.fbx',use_selection=True,axis_forward='-Z',axis_up='Y',bake_anim=False)
export([shaft('Hoe handle'),cube('Hoe blade',(0,.08,.94),(.27,.18,.045),iron)],'FarmHoe')
export([shaft('Paddle shaft'),cube('Paddle blade',(0,0,.86),(.22,.055,.32),wood)],'WoodPaddle')
bpy.ops.wm.save_as_mainfile(filepath=BASE+'/SketchfabReports/NPCOccupations/IslandWorkTools.blend')
