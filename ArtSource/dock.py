"""Run from project root with uv run --python 3.13 --with bpy==5.3.1 ArtSource/dock.py"""
import bpy, struct, math
from math import cos,sin,tau
from pathlib import Path
import sys
from mathutils import Vector

bpy.ops.wm.read_factory_settings(use_empty=True)
root=Path.cwd()
res=root/'Assets/Resources'
sys.path.insert(0,str(root/'ArtSource'))
import treasures
materials={}
layers={}
def material(key):
    if key in materials: return materials[key]
    m=bpy.data.materials.new(key)
    if key.endswith('.png'):
        m.use_nodes=True
        nodes=m.node_tree.nodes
        tex=nodes.new('ShaderNodeTexImage')
        tex.image=bpy.data.images.load(str(res/key),check_existing=True)
        m.node_tree.links.new(tex.outputs['Color'],nodes.get('Principled BSDF').inputs['Base Color'])
    else: m.diffuse_color=tuple((x/255)**2.2 for x in bytes.fromhex(key))+(1,)
    materials[key]=m
    return m

def add(layer,obj,color):
    obj.data.materials.append(material(color))
    layers.setdefault(layer,[]).append(obj)
    return obj

def mesh(layer,points,faces,uv,color):
    data=bpy.data.meshes.new(layer)
    data.from_pydata(points,[],faces)
    data.update()
    u=data.uv_layers.new()
    for loop in data.loops: u.data[loop.index].uv=uv[loop.vertex_index]
    obj=bpy.data.objects.new(layer,data)
    bpy.context.collection.objects.link(obj)
    return add(layer,obj,color)

treasures.build(layers)
# Scene coordinates are portrait design units, Y upward, positive Z toward viewer.
def box(layer,x,y,z,w,h,d,c,angle=0,bevel=0):
    bpy.ops.mesh.primitive_cube_add(size=1,location=(x,y,z))
    o=bpy.context.object
    o.dimensions=(w,h,d)
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    o.rotation_euler.z=angle
    if bevel:
        mod=o.modifiers.new('Chamfer','BEVEL')
        mod.width=bevel
        mod.segments=1
        bpy.ops.object.modifier_apply(modifier=mod.name)
    add(layer,o,c)

def tube(layer,x,y,z,r,h,c,front=False):
    bpy.ops.mesh.primitive_cylinder_add(vertices=12,radius=r,depth=h,location=(x,y,z),
        rotation=(0 if front else math.pi/2,0,0))
    add(layer,bpy.context.object,c)

import vault
vault.build(box,tube,mesh)

# Bake Blender's evaluated triangles and split normals into a single Unity vertex stream.
with (res/'Dock.bytes').open('wb') as out:
    out.write(struct.pack('<I',len(layers)))
    for name,objects in layers.items():
        vertices={}
        indices=[]
        bpy.context.view_layer.update()
        for o in objects:
            data=o.data
            data.calc_loop_triangles()
            matrix=o.matrix_world
            normal=matrix.to_3x3().inverted().transposed()
            for tri in data.loop_triangles:
                mat=data.materials[tri.material_index]
                color=bytes.fromhex(mat.get('rgb',mat.name)) if not mat.name.endswith('.png') else bytes([255]*3)
                color+=bytes([mat.get('kind',255)])
                for idx in tri.loops:
                    p=matrix@data.vertices[data.loops[idx].vertex_index].co
                    n=(normal@data.corner_normals[idx].vector).normalized()
                    uv=data.uv_layers.active.data[idx].uv if data.uv_layers.active else (0,0)
                    key=struct.pack('<6f',*p,*n)+color+struct.pack('<2f',*uv)
                    indices.append(vertices.setdefault(key,len(vertices)))
        print(name,len(vertices),len(indices)//3)
        out.write(bytes([len(name)])+name.encode()+struct.pack('<II',len(vertices),len(indices)))
        out.write(b''.join(vertices))
        out.write(struct.pack('<%dH'%len(indices),*indices))
        if name.startswith(('Coin','Chip')):
            t=int(name[-1])
            o=objects[0]
            o.location=((t%3-1)*100,80-(t//3)*130 if name.startswith('Coin') else -165,0)
            o.scale=(90,)*3 if name.startswith('Coin') else (25,)*3
layers['Cash'][0].location=(0,-248,0)
layers['Cash'][0].scale=(210,)*3
# Show the open safe in Blender. Runtime animates these layers independently.
for key,dx,dy in [('Wheel',0,-108),('Left',-190,0),('Right',190,0),('Emitters',0,109.2)]:
    for o in layers[key]: o.location += Vector((dx,dy,0))
for layer,objects in layers.items():
    collection=bpy.data.collections.new(layer)
    bpy.context.scene.collection.children.link(collection)
    for o in objects:
        bpy.context.scene.collection.objects.unlink(o)
        collection.objects.link(o)
for area in bpy.context.screen.areas:
    if area.type=='VIEW_3D':
        area.spaces.active.region_3d.view_distance=1230
        area.spaces.active.shading.color_type='TEXTURE'
bpy.context.preferences.filepaths.save_version=0
for image in bpy.data.images:
    if image.source=='FILE': image.filepath='//../Assets/Resources/'+Path(image.filepath).name
bpy.ops.wm.save_as_mainfile(filepath=str(root/'ArtSource/Dock.blend'),relative_remap=False)
