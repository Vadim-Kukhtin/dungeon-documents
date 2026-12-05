"""Run in Blender with the Unity project path following --."""
import math
import sys
from pathlib import Path
import bpy

project = Path(sys.argv[sys.argv.index("--") + 1])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
mats = {}
for name, color in {"Brass":(.60,.31,.09), "Walnut":(.15,.055,.036), "Slate":(.05,.10,.12),
                    "Jade":(.11,.41,.40), "Crystal":(.34,.60,.62), "Pin":(.24,.22,.14)}.items():
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*color,1)
    mats[name] = m
def finish(name, mat, smooth=False):
    obj = bpy.context.object
    obj.name = name
    obj.data.materials.append(mats[mat])
    for p in obj.data.polygons: p.use_smooth = smooth
    return obj
def disc(name,r,h,z,mat,sides=64,xy=(0,0)):
    bpy.ops.mesh.primitive_cylinder_add(vertices=sides,radius=r,depth=h,location=(*xy,z))
    obj=finish(name,mat)
    bevel=obj.modifiers.new("Rounded rim","BEVEL"); bevel.width=min(h*.20,.003); bevel.segments=3
    obj.modifiers.new("Weighted normals","WEIGHTED_NORMAL")
    return obj
def ring(name,r,t,z,mat,rotation=(0,0,0)):
    bpy.ops.mesh.primitive_torus_add(major_radius=r,minor_radius=t,location=(0,0,z),rotation=rotation,major_segments=64,minor_segments=8)
    return finish(name,mat,True)
def ball(name,size,xyz,mat):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=48,ring_count=28,radius=size,location=xyz)
    return finish(name,mat,True)
def export(name,objs):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objs: obj.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(project/"Assets/Guild/Resources/Guild"/(name+".fbx")),use_selection=True,object_types={"MESH"},axis_forward="-Z",axis_up="Y",apply_unit_scale=True,bake_space_transform=True,use_mesh_modifiers=True,add_leaf_bones=False)
disc("Walnut_Foot",.125,.028,.014,"Walnut")
disc("Brass_Foot",.117,.009,.031,"Brass")
disc("Walnut_Collar",.095,.032,.050,"Walnut")
ring("Brass_Cradle",.091,.009,.070,"Brass")
ball("Crystal_Core",.102,(0,0,.147),"Crystal")
ring("Brass_Meridian",.110,.003,.147,"Brass",(math.radians(66),math.radians(-16),0))
for j in range(4):
    a=j*math.pi/2
    ball("Jade_Stud",.008,(.107*math.cos(a),.107*math.sin(a),.041),"Jade")
orb=list(bpy.context.scene.objects)
export("AffinitySphere",orb)
disc("Walnut_HexBase",.198,.026,.013,"Walnut",6)
disc("Brass_HexRim",.194,.011,.032,"Brass",6)
disc("Slate_HexFace",.183,.008,.041,"Slate",6)
def inlay_hex(radius, width):
    verts=[]
    for rr in (radius-width/2,radius+width/2):
        for n in range(6):
            a=n*math.pi/3
            verts.append((rr*math.sin(a),rr*math.cos(a),.0454))
    mesh=bpy.data.meshes.new("Etched divisions")
    mesh.from_pydata(verts,[],[(i,(i+1)%6,6+(i+1)%6,6+i) for i in range(6)])
    mesh.update()
    o=bpy.data.objects.new("Etching_Hex",mesh);bpy.context.collection.objects.link(o);mesh.materials.append(mats["Brass"])
for tick in (2,4,6,8,10): inlay_hex(.020+tick*.013,.0008)
for n in range(6):
    a=n*math.pi/3
    for level in range(1,11):
        r=.020+level*.013
        disc("Pin_%d_%02d"%(n,level),.0049,.002,.047,"Pin",12,(r*math.sin(a),r*math.cos(a)))
    disc("Jade_Index%d"%n,.008,.004,.047,"Jade",6,(.165*math.sin(a),.165*math.cos(a)))
disc("Brass_Centre",.014,.005,.047,"Brass",6)
gauge=[o for o in bpy.context.scene.objects if o not in orb]
export("SurveyHex",gauge)
for x,y,count in ((0,0,4),(.027,-.011,3),(-.022,-.017,1)):
    for j in range(count):
        disc("Brass_Coin",.0155,.0027,.0015+.0027*j,"Brass",32,(x,y))
    circ=ring("Brass_Mint",.011,.0006,.0027*count+.0004,"Brass")
    circ.location.x=x; circ.location.y=y
    gem=ball("Mint_Leaf",.004,(x,y,.0027*count+.0004),"Brass")
    gem.scale=(.8,1.5,.19); gem.rotation_euler.z=-.45
coins=[o for o in bpy.context.scene.objects if o not in orb and o not in gauge]
export("IntakeFee",coins)
for obj in coins: obj.location.y-=.25
for obj in orb: obj.location.x-=.24
for obj in gauge: obj.location.x+=.20
bpy.ops.object.select_all(action='DESELECT')
bpy.ops.wm.save_as_mainfile(filepath=str(project/"Authoring/IntakeInstruments.blend"))
