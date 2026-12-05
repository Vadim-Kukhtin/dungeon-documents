"""Build the mission board, disposal basket and parchment in Blender."""
from math import cos, pi, sin
from pathlib import Path
import sys

import bmesh
import bpy


project = Path(sys.argv[sys.argv.index("--") + 1])
output = project / "Assets/Guild/Resources/Guild"
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0

palette = {
    "Walnut": (.25, .105, .047), "Oak": (.44, .218, .099),
    "Cork": (.49, .302, .155), "Brass": (.67, .461, .218),
    "Iron": (.18, .136, .102), "Lining": (.112, .063, .042),
    "Vellum": (.92, .79, .55),
}
materials = {}
for name, color in palette.items():
    material = bpy.data.materials.new(name)
    material.diffuse_color = (*color, 1)
    material.use_nodes = True
    shader = next(n for n in material.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    shader.inputs["Base Color"].default_value = (*color, 1)
    shader.inputs["Roughness"].default_value = .46 if name == "Brass" else .78
    materials[name] = material


def finish(obj, name, surface, bevel):
    obj.name = name
    obj.data.materials.append(materials[surface])
    if bevel:
        edge = obj.modifiers.new("Rounded edges", "BEVEL")
        edge.width = bevel
        edge.segments = 3
        obj.modifiers.new("Weighted normals", "WEIGHTED_NORMAL")
    return obj


def block(name, pos, size, surface, bevel=.009):
    x, h, z = pos
    w, height, depth = size
    bpy.ops.mesh.primitive_cube_add(size=1, location=(x, -z, h))
    obj = bpy.context.object
    obj.dimensions = w, depth, height
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(obj, name, surface, bevel)


def mesh(name, verts, faces, surface, bevel=0):
    data = bpy.data.meshes.new(name)
    data.from_pydata([(x, -z, y) for x, y, z in verts], [], faces)
    data.update()
    edges = bmesh.new()
    edges.from_mesh(data)
    bmesh.ops.recalc_face_normals(edges, faces=list(edges.faces))
    edges.to_mesh(data)
    edges.free()
    obj = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(obj)
    return finish(obj, name, surface, bevel)


def band(name, height, outer, inside, surface, steps=32):
    bottom, top = height
    rings = [(bottom, outer[0]), (top, outer[1]), (top, inside[1]), (bottom, inside[0])]
    verts = [(r*cos(2*pi*i/steps), y, r*sin(2*pi*i/steps))
             for y, r in rings for i in range(steps)]
    faces = [(j*steps+i, j*steps+(i+1)%steps, ((j+1)%4)*steps+(i+1)%steps, ((j+1)%4)*steps+i)
             for j in range(4) for i in range(steps)]
    return mesh(name, verts, [tuple(reversed(f)) for f in faces], surface, .002)


def board():
    for x in (-1.08, 1.08):
        block("Walnut upright", (x, 1.11, .025), (.126, 2.22, .16), "Walnut", .019)
        block("Shaped foot", (x, .068, .025), (.233, .136, .36), "Oak", .024)
        block("Foot cap", (x, .121, -.129), (.141, .028, .074), "Brass", .003)
    block("Rear braces", (0, .74, .053), (2.22, .12, .127), "Oak", .016)
    block("Recessed back", (0, 1.64, -.031), (2.41, 1.38, .155), "Walnut", .031)
    block("Pinning field", (0, 1.66, -.121), (2.21, 1.18, .050), "Cork", .012)
    for x in (-1.17, 1.17):
        block("Frame stile", (x, 1.65, -.130), (.119, 1.37, .102), "Oak", .016)
    for y in (1.00, 2.30):
        block("Frame rail", (0, y, -.136), (2.52, .122, .149), "Oak", .018)
        block("Brass inlay", (0, y, -.213), (2.26, .014, .007), "Brass", .002)
        for x in (-1.15, 1.15):
            block("Corner rivet", (x, y, -.215), (.029, .029, .011), "Brass", .006)
    block("Crown rail", (0, 2.387, -.071), (2.60, .090, .21), "Walnut", .019)


def basket():
    steps = 18
    for i in range(steps):
        a = 2*pi*(i+.048)/steps
        b = 2*pi*(i+.952)/steps
        verts = [(r*cos(angle), y, r*sin(angle)) for y, r in ((.033,.154),(.385,.223),(.385,.197),(.033,.132))
                 for angle in (a,b)]
        faces = [(0,2,3,1),(2,4,5,3),(4,6,7,5),(6,0,1,7),(0,6,4,2),(1,3,5,7)]
        mesh("Split oak stave", verts, faces, "Oak" if i%3 else "Walnut", .003)
    block("Dark recessed base", (0,.052,0), (.213,.033,.213), "Lining", .012)
    band("Rolled lip", (.37,.413), (.226,.226), (.193,.193), "Oak")
    band("Upper wrought hoop", (.307,.332), (.217,.222), (.196,.2), "Iron")
    band("Lower wrought hoop", (.079,.102), (.166,.172), (.149,.153), "Iron")
    band("Recessed bottom edge", (.024,.064), (.157,.163), (.101,.101), "Walnut")


def parchment():
    outline = [(-.211,-.271),(.206,-.267),(.213,-.212),(.210,.025),(.215,.264),(.179,.275),
               (-.171,.272),(-.214,.264),(-.209,.052),(-.215,-.214)]
    verts = [(x, y, z) for y in (-.001,.002) for x, z in outline]
    n = len(outline)
    faces = [tuple(reversed(range(n))), tuple(range(n,2*n))]
    faces.extend((i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n))
    obj = mesh("Cut vellum leaf", verts, faces, "Vellum", .001)
    # Planar UVs keep the parchment grain legible both flat and held up to the camera.
    uv = obj.data.uv_layers.new()
    for polygon in obj.data.polygons:
        for loop in polygon.loop_indices:
            x, depth, _ = obj.data.vertices[obj.data.loops[loop].vertex_index].co
            uv.data[loop].uv = ((x+.215)/.43,(-depth+.275)/.55)


for name, build in (("MissionBoard",board),("MissionBasket",basket),("MissionLeaf",parchment)):
    before = set(bpy.data.objects)
    build()
    objects = [o for o in bpy.data.objects if o not in before]
    collection = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(collection)
    for obj in objects:
        for existing in list(obj.users_collection):
            existing.objects.unlink(obj)
        collection.objects.link(obj)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(output / (name+".fbx")), use_selection=True,
                            axis_forward="-Z", axis_up="Y", apply_unit_scale=True)
    # Space the parts out in the editable source, with each FBX exported at its own origin.
    offset = {"MissionBoard":0, "MissionBasket":1.66, "MissionLeaf":2.45}[name]
    for obj in objects:
        obj.location.x += offset

bpy.ops.wm.save_as_mainfile(filepath=str(project / "Authoring/MissionOffice.blend"))
