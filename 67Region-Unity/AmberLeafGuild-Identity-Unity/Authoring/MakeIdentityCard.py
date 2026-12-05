"""Run with Blender in background, passing the Unity project directory after --."""
from pathlib import Path
import sys
import bpy
from mathutils import Vector

project = Path(sys.argv[sys.argv.index("--") + 1])
bpy.ops.wm.read_factory_settings(use_empty=True)

def material(name, color, metal):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*color, 1)
    mat.use_nodes = True
    node = mat.node_tree.nodes["Principled BSDF"]
    node.inputs["Base Color"].default_value = mat.diffuse_color
    node.inputs["Metallic"].default_value = metal
    node.inputs["Roughness"].default_value = .42
    return mat

brass = material("Burnished brass", (.53,.32,.115), .62)
board = material("Pressed oxblood leather", (.26,.094,.062), 0)
paper = material("Paper edges", (.78,.59,.38), 0)

def layer(name, w, h, depth, cut, bevel, y, mat):
    side = [(-w/2+cut,-h/2),(w/2-cut,-h/2),(w/2,-h/2+cut),(w/2,h/2-cut),
            (w/2-cut,h/2),(-w/2+cut,h/2),(-w/2,h/2-cut),(-w/2,-h/2+cut)]
    verts = [(x,y+offset,z) for offset in (-depth/2,depth/2) for x,z in side]
    faces = [tuple(range(8)),tuple(reversed(range(8,16)))] + [(i,8+i,8+(i+1)%8,(i+1)%8) for i in range(8)]
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts,[],faces)
    obj = bpy.data.objects.new(name,mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    edge = obj.modifiers.new("Soft worn corners","BEVEL")
    edge.width=bevel
    edge.segments=3
    edge = obj.modifiers.new("Face normals","WEIGHTED_NORMAL")
    return obj

layer("Layered pasteboard",1.008,.623,.018,.022,.003,0,paper)
for side in (-1,1):
    layer("Leather facing",1.012,.627,.005,.023,.0018,side*.0095,board)
    layer("Fine brass edge",1.005,.620,.002,.021,.00065,side*.0122,brass)
bpy.ops.wm.save_as_mainfile(filepath=str(project/"Authoring/IdentityCard.blend"))
bpy.ops.export_scene.fbx(filepath=str(project/"Assets/Guild/Resources/Guild/Cards/IdentityBody.fbx"),
    object_types={"MESH"},axis_forward="-Z",axis_up="Y",apply_unit_scale=True,
    bake_space_transform=True,use_mesh_modifiers=True,add_leaf_bones=False)

