import bpy,sys,pathlib,mathutils
src,dst=sys.argv[sys.argv.index('--')+1:]
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.gltf(filepath=src)
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
for o in meshes:
 if 'wheel' in o.name.lower(): print('Wheel',o.name,tuple(o.matrix_world.translation))
bounds=[o.matrix_world@mathutils.Vector(c) for o in meshes for c in o.bound_box]
mn=mathutils.Vector(tuple(min(v[i] for v in bounds) for i in range(3)));mx=mathutils.Vector(tuple(max(v[i] for v in bounds) for i in range(3)))
print('MIN MAX',tuple(mn),tuple(mx),'DIM',tuple(mx-mn))
# original model coordinate and ground placement; scale to actual 4.9m SUV
is_y_long=(mx.y-mn.y)>(mx.x-mn.x)
length=max(mx.x-mn.x,mx.y-mn.y); scale=4.9/length
center=mathutils.Vector(((mx.x+mn.x)/2,(mx.y+mn.y)/2,mn.z))
rotation=mathutils.Matrix.Identity(4) if is_y_long else mathutils.Matrix.Rotation(1.57079632679,4,'Z')
transform=rotation@mathutils.Matrix.Scale(scale,4)@mathutils.Matrix.Translation(-center)
for o in meshes:
 mw=o.matrix_world.copy();o.parent=None;o.matrix_world=transform@mw
# Preserve separate wheel nodes / actual textures
bpy.ops.object.select_all(action='DESELECT')
for o in meshes:o.select_set(True)
bpy.context.view_layer.objects.active=meshes[0]
pathlib.Path(dst).parent.mkdir(parents=True,exist_ok=True)
bpy.ops.export_scene.fbx(filepath=dst,use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,global_scale=1.0,path_mode='COPY',embed_textures=True,add_leaf_bones=False,bake_anim=False)
print('EXPORTED',dst)
