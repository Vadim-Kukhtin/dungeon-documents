"""Build the open cabinet under the reception counter. Pass the Unity project after --."""
from math import radians
from pathlib import Path
import sys
import bpy

project = Path(sys.argv[sys.argv.index("--") + 1])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0

materials = {}
for name, color in {"Oak": (.39,.19,.085), "Walnut": (.19,.077,.035), "Brass": (.68,.42,.16),
                    "Stock": (.91,.80,.60), "SheetEdge": (.64,.44,.25), "Linen": (.28,.093,.095)}.items():
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*color, 1)
    materials[name] = mat

def piece(name, location, size, surface, bevel=.009, angle=0):
    # Work in counter coordinates, with positive depth toward the administrator.
    x, height, depth = location
    w, h, d = size
    bpy.ops.mesh.primitive_cube_add(size=1, location=(x, -depth, height))
    obj = bpy.context.object
    obj.name = name
    obj.dimensions = (w, d, h)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.rotation_euler.z = radians(angle)
    obj.data.materials.append(materials[surface])
    edge = obj.modifiers.new("Softened joinery", "BEVEL")
    edge.width = min(bevel, min(size)*.38)
    edge.segments = 3
    obj.modifiers.new("Face normals", "WEIGHTED_NORMAL")
    return obj

for x in (-1.62,-.54,.65,1.62):
    piece("CabinetUpright",(x,.54,.025),(.074,1.06,.68),"Walnut")
    piece("Stile",(x,.55,.37),(.09,1.03,.032),"Oak")
for y in (.18,.62):
    piece("Shelf",(0,y,.035),(3.30,.052,.70),"Oak")
    piece("Bullnose",(0,y-.004,.393),(3.34,.066,.049),"Walnut")
    piece("Bead",(0,y+.008,.419),(3.27,.008,.005),"Brass",.002)
    for x in (-1.58,-.53,.65,1.59):
        piece("ShelfPeg",(x,y-.046,.367),(.043,.054,.075),"Brass")

def paper_stack(name, x, y, depth, count, angle):
    piece("FolioBoard",(x,y+.012,depth),(.654,.024,.42),"Linen",angle=angle)
    for i in range(count):
        top = i == count-1
        piece(name if top else "Gathering",
              (x+((i%3)-1)*.005,y+.027+i*.007,depth+(i%2)*.004),
              (.58,.0055,.37),"Stock" if i%4!=1 or top else "SheetEdge",.002,angle+((i%3)-1)*.65)

paper_stack("UpperTop",.09,.646,.17,9,-3)
paper_stack("LowerTop",.09,.206,.19,13,3)
for x in (-1.09,1.12):
    for j in range(3):
        piece("BoundFolio",(x,.662+j*.047,.078),(.61,.041,.36),"Linen" if j==1 else "SheetEdge",angle=j*2)
        piece("LinenTie",(x+.085,.684+j*.047,.074),(.028,.005,.356),"Stock",angle=j*2)

font = bpy.data.fonts.load(str(project/"Assets/Guild/Art/Cormorant-Bold.ttf"))
for y, title in ((.62,"БЛАНКИ"),(.18,"ЗАПАС")):
    piece("IndexFrame",(.09,y,.428),(.32,.063,.017),"Brass",.005)
    piece("IndexFace",(.09,y,.439),(.298,.047,.006),"Linen",.002)
    bpy.ops.object.text_add(location=(.09,-.444,y),rotation=(radians(90),0,0))
    text = bpy.context.object
    text.name = "IndexLetters"
    text.data.body = title
    text.data.font = font
    text.data.align_x = 'CENTER'
    text.data.align_y = 'CENTER'
    text.data.size = .046
    text.data.materials.append(materials["Stock"])
    bpy.ops.object.convert(target='MESH')

bpy.ops.wm.save_as_mainfile(filepath=str(project/"Authoring/CounterShelves.blend"))
bpy.ops.export_scene.fbx(filepath=str(project/"Assets/Guild/Models/CounterShelves.fbx"),
    object_types={"MESH"},axis_forward="-Z",axis_up="Y",apply_unit_scale=True,
    bake_space_transform=True,use_mesh_modifiers=True,add_leaf_bones=False)
