"""Run with Blender in background, passing the Unity project directory after --."""
from math import sin, cos
from pathlib import Path
import sys
import bpy

project = Path(sys.argv[sys.argv.index("--") + 1])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
width, depth = .58, .37
cols, rows = 52, 36
# Keep one complete ring of flat vertices beyond the writable rectangle.
# Otherwise a triangle joining a flat vertex to a curled one can cross the last letters.
ink_unit = width / 808
flat_x = 700 * ink_unit / 2 + width / cols
flat_y = 415 * ink_unit / 2 + depth / rows

def edge_weight(distance, flat, half_size):
    t = max(0, min(1, (distance - flat) / (half_size - flat)))
    return t * t * (3 - 2 * t)

vertices, faces, coords = [], [], []
for j in range(rows + 1):
    for i in range(cols + 1):
        u, v = i / cols, j / rows
        x, y = (u - .5) * width, (v - .5) * depth
        dx, dy = abs(2*u - 1), abs(2*v - 1)
        x += dx**22 * (.0009*sin(74*v + 1.5) + .0006*cos(183*v + 3*u))
        y += dy**22 * (.0010*sin(92*u + 2*v) + .0006*cos(213*u))
        # The writing area rests flat. Uneven tension lifts the long edges and two corners.
        curl = .0026 * dx**18 * (.6 + .4*sin(12*v+2*u))
        curl += .0018 * dy**18 * (.7 + .3*cos(17*u))
        curl += .014 * (u*v)**10 + .008 * ((1-u)*(1-v))**10
        rim = max(edge_weight(abs(x), flat_x, width / 2),
                  edge_weight(abs(y), flat_y, depth / 2))
        vertices.append((x, y, .00075 + rim * curl))
        coords.append((u, v))
        if i and j:
            n = len(vertices)-1
            faces.append((n-cols-2, n-cols-1, n, n-1))
mesh = bpy.data.meshes.new("Vellum")
mesh.from_pydata(vertices, [], faces)
mesh.update()
uv = mesh.uv_layers.new(name="Paper")
for loop in mesh.loops:
    uv.data[loop.index].uv = coords[loop.vertex_index]
for polygon in mesh.polygons:
    polygon.use_smooth = True
sheet = bpy.data.objects.new("Application parchment", mesh)
bpy.context.collection.objects.link(sheet)
bpy.context.view_layer.objects.active = sheet
sheet.select_set(True)
mat = bpy.data.materials.new("Vellum")
mat.diffuse_color = (.84,.65,.38,1)
sheet.data.materials.append(mat)
edge = sheet.modifiers.new("Cut edge", "SOLIDIFY")
edge.thickness = .0007
bpy.ops.wm.save_as_mainfile(filepath=str(project/"Authoring/ApplicationParchment.blend"))
bpy.ops.export_scene.fbx(filepath=str(project/"Assets/Guild/Resources/Guild/ApplicationParchment.fbx"),
    use_selection=True, object_types={"MESH"},axis_forward="-Z",axis_up="Y",
    apply_unit_scale=True,bake_space_transform=True,use_mesh_modifiers=True,add_leaf_bones=False)
