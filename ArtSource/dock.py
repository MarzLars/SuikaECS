"""Run from project root with uv run --python 3.13 --with bpy==5.3.1 --with pillow ArtSource/dock.py"""
import bpy, struct, math
from math import cos,sin,tau
from pathlib import Path
from PIL import Image,ImageFilter
from mathutils import Vector

bpy.ops.wm.read_factory_settings(use_empty=True)
root=Path.cwd()
res=root/'Assets/Resources'
atlas=Image.open(res/'VaultTokens.png').convert('L').filter(ImageFilter.GaussianBlur(7))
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

def coin(tier,lod=False):
    n=12 if lod else [24,32,48,56,64,72][tier]
    rows=1 if lod else n//4
    v=[(0,0,.08)]
    f=[]
    rings=[(.435*i/rows,.075) for i in range(1,rows+1)]
    rings+=([(.5,.04),(.5,-.05)] if lod else
            [(.445,.085),(.458,.11),(.485,.11),(.5,.083),(.5,-.065),(.48,-.09)])
    for j,(r,z) in enumerate(rings):
        for i in range(n):
            a=tau*i/n
            x,y=r*cos(a),r*sin(a)
            h=z
            if j<rows and not lod:
                lum=atlas.getpixel((int(512*(tier%3+.5+x)),int(512*(tier//3+.5-y))))/255
                h+=.058*(lum-.35)+.018*(1-r/.44)
            elif j>=rows and i%2 and not lod: h-=.006
            k=1+j*n+i
            b=1+j*n+(i+1)%n
            v.append((x,y,h))
            f.append((0,k,b) if not j else (k-n,k,b,b-n))
    f.append(tuple(reversed(range(len(v)-n,len(v)))))
    uv=[((tier%3+.5+x*.982)/3,(1-tier//3+.5+y*.982)/2) for x,y,z in v]
    name=('Chip' if lod else 'Coin')+str(tier)
    obj=mesh(name,v,f,uv,'VaultTokens.png')
    for poly in obj.data.polygons[:n*rows]: poly.use_smooth=True
    return obj

for t in range(6): coin(t)
for t in [2,5]: coin(t,True)
# Scene coordinates are portrait design units, Y upward, positive Z toward viewer.
mesh('Mural',[(-300,-510,-380),(300,-510,-380),(300,510,-380),(-300,510,-380)],
     [(0,1,2,3)],[(.08,0),(.92,0),(.92,1),(.08,1)],'PirateCove.png')
steel='495669'; black='182032'; brass='ffac18'; cyan='00edec'; pink='ff116d'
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

for s in (-1,1):
    x=245*s
    tube('Pipes',x,-65,-210,12,690,steel)
    tube('Pipes',x-14*s,-65,-202,3,688,cyan if s<0 else pink)
    for y in range(-360,300,130):
        tube('Pipes',x,y,-210,16,14,black)
        tube('Pipes',x,y+6,-210,16,3,brass)
    for i in range(17):
        a=i*.17
        bpy.ops.mesh.primitive_torus_add(major_segments=12,minor_segments=5,
            major_radius=10,minor_radius=2.8,location=(s*(207+14*sin(a)),485-i*16,-125))
        o=bpy.context.object
        o.scale=(.45 if i%2 else .86,1.24,1)
        add('Chains',o,brass if i%5==0 else steel)
    # Steel frame is stationary exactly at the collision boundaries.
    x=183*s
    box('Frame',x,-107,-54,14,594,22,steel,bevel=3)
    box('Frame',x,-107,-42,3,584,2,cyan)
    for i in range(4):
        y=175-i*189
        box('Frame',x,y,-40,20,17,10,brass,bevel=2)
        tube('Frame',x,y,-33,4,6,black,True)
    for j in range(2):
        x=s*(235+j*36)
        y=-405+j*20
        tube('Cans',x,y,100,17,76,black)
        tube('Cans',x,y,100,17.5,52,pink if j else cyan)
        tube('Cans',x,y+39,100,15,6,steel)
        tube('Cans',x,y+45,100,6,7,brass)
        for k in range(3): box('Cans',x,y+k*8-8,118,20,4,1,black,.35)
box('Frame',0,-398,-54,376,16,22,steel,bevel=3)
for i in range(-11,12): box('Frame',i*15,-398,-42,7,12,2,brass,-.42)

# Bake Blender's evaluated triangles and split normals into a single Unity vertex stream.
with (res/'Dock.bytes').open('wb') as out:
    out.write(struct.pack('<I',len(layers)))
    for name,objects in layers.items():
        vertices={}
        indices=[]
        for o in objects:
            bpy.context.view_layer.update()
            data=o.data
            data.calc_loop_triangles()
            mat=data.materials[0]
            color=bytes.fromhex(mat.name) if not mat.name.endswith('.png') else bytes([255]*3)
            matrix=o.matrix_world
            normal=matrix.to_3x3().inverted().transposed()
            for tri in data.loop_triangles:
                for idx in tri.loops:
                    p=matrix@data.vertices[data.loops[idx].vertex_index].co
                    n=(normal@data.corner_normals[idx].vector).normalized()
                    uv=data.uv_layers.active.data[idx].uv
                    key=struct.pack('<6f',*p,*n)+color+bytes([255])+struct.pack('<2f',*uv)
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
