"""Renders the transition art. Run from project root with
uv run --python 3.13 --with bpy==5.3.1 ArtSource/transitions.py [Name ...]"""
import bpy, bmesh, math, sys
from math import cos, sin, pi, tau
from pathlib import Path
from mathutils import Vector

root = Path.cwd()
out = root / 'Assets/Resources/Transition'
out.mkdir(parents=True, exist_ok=True)

# VaultTheme colors.
BROWN, STEEL, BRASS, TEAL, BERRY, OCEAN, NIGHT = '0c0b14', '26354c', 'd68c30', '0adfe7', 'ac0a53', '142c3c', '03040a'
materials = {}


def shade(color, amount):
    target = 0 if amount < 0 else 255
    return ''.join('%02x' % round(v + (target - v) * abs(amount)) for v in bytes.fromhex(color))


def linear(v):
    return v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4


def material(color, metal=.25, rough=.45):
    key = (color, metal, rough)
    if key not in materials:
        m = bpy.data.materials.new(color)
        m.use_nodes = True
        shader = m.node_tree.nodes.get('Principled BSDF')
        shader.inputs['Base Color'].default_value = (*(linear(v / 255) for v in bytes.fromhex(color)), 1)
        shader.inputs['Metallic'].default_value = metal
        shader.inputs['Roughness'].default_value = rough
        materials[key] = m
    return materials[key]


def brass(amount=0):
    return material(shade(BRASS, amount), .55, .32)


def link(name, data, mat, bevel=0):
    data.materials.append(mat)
    obj = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(obj)
    if bevel:
        mod = obj.modifiers.new('Chamfer', 'BEVEL')
        mod.width = bevel
        mod.segments = 3
        mod.limit_method = 'ANGLE'
    return obj


def prism(points, z, depth, mat, bevel=0):
    """A flat outline raised from z to z + depth."""
    bm = bmesh.new()
    face = bm.faces.new([bm.verts.new((x, y, z)) for x, y in points])
    top = bmesh.ops.extrude_face_region(bm, geom=[face])
    bmesh.ops.translate(bm, vec=(0, 0, depth), verts=[v for v in top['geom'] if isinstance(v, bmesh.types.BMVert)])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    data = bpy.data.meshes.new('prism')
    bm.to_mesh(data)
    bm.free()
    return link('prism', data, mat, bevel)


def box(x, y, z, w, h, d, mat, bevel=0, angle=0):
    c, s = cos(angle), sin(angle)
    corners = ((-w, -h), (w, -h), (w, h), (-w, h))
    return prism([(x + (a * c - b * s) / 2, y + (a * s + b * c) / 2) for a, b in corners], z, d, mat, bevel)


def circle(x, y, r, start=0, sweep=tau, steps=96):
    count = steps if sweep == tau else steps + 1
    return [(x + r * cos(start + sweep * i / steps), y + r * sin(start + sweep * i / steps)) for i in range(count)]


def dome(x, y, z, r, height, mat):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=32, v_segments=16, radius=r)
    for f in bm.faces:
        f.smooth = True
    data = bpy.data.meshes.new('dome')
    bm.to_mesh(data)
    bm.free()
    obj = link('dome', data, mat)
    obj.location = (x, y, z)
    obj.scale.z = height / r
    return obj


def screw(x, y, z, r, seed):
    prism(circle(x, y - r * .22, r * 1.28, steps=32), z, r * .25, material(BROWN))
    dome(x, y, z + r * .2, r, r * .55, brass(.12))
    box(x, y, z + r * .55, r * 1.5, r * .3, r * .3, material(BROWN), angle=seed * 2.4)


def door(side):
    """One half of the round vault door. side is the direction away from the seam."""
    half = 860

    def span(x0, x1, y, h, z, d, mat, bevel=0):
        box(side * (x0 + x1) / 2, y, z, x1 - x0, h, d, mat, bevel)

    span(0, half, 0, 960, -20, 20, material(shade(STEEL, -.72)))
    for i in range(12):
        span(1, half - 1, -440 + i * 80, 75, 0, 10, material(shade(STEEL, -.5), .4, .38), 4)

    def disc(r, z, d, mat, bevel=4):
        prism(circle(0, 0, r, -pi / 2, side * pi), z, d, mat, bevel)

    disc(452, 10, 10, material(BROWN))
    disc(440, 14, 16, material(shade(STEEL, .2), .45, .35), 7)
    disc(430, 24, 14, material(STEEL, .45, .38), 5)
    disc(364, 36, 6, material(BROWN), 2)
    disc(356, 36, 14, brass(), 6)
    disc(348, 46, 6, material(BROWN), 2)
    disc(340, 46, 10, material(shade(STEEL, -.25), .45, .35), 5)
    disc(236, 54, 6, material(shade(STEEL, -.6)), 2)
    disc(228, 54, 14, material(shade(STEEL, -.42), .5, .3), 9)
    for i in range(12):
        a = (i + .5) * pi / 12
        direction = Vector((side * sin(a), cos(a)))
        screw(*(direction * 397), 38, 12, i + (0 if side < 0 else 12))
        major = i % 3 == 1
        inner = 262 if major else 288
        at = direction * (inner + 324) / 2
        box(*at, 56, 324 - inner, 9 if major else 5, 5, material(shade(STEEL, .5 if major else .22)), 1.5,
            math.atan2(direction.y, direction.x) - pi / 2)
    # Black and amber warning stripes down the seam, proud of the rings.
    span(0, 24, 0, 960, 68, 6, material(BROWN))
    for i in range(-1, 21):
        y = -480 + i * 48
        prism([(0, y), (side * 24, y + 24), (side * 24, y + 48), (0, y + 24)], 74, 1.5, brass())
    span(24, 29, 0, 960, 68, 12, material(BROWN), 2)
    span(0, 3, 0, 960, 74, 6, material(TEAL, 0, .3))


def wheel():
    r = 150

    def spokes(width, z, mat):
        for i in range(6):
            a = -i * pi / 3
            box(cos(a) * r * .4, sin(a) * r * .4, z, r * .8, r * width, r * .09, mat, r * width * .3, a)

    def ring(radius, tube, z, mat):
        bpy.ops.mesh.primitive_torus_add(major_radius=r * radius, minor_radius=r * tube, major_segments=128,
                                         minor_segments=24, location=(0, 0, z))
        obj = bpy.context.object
        obj.data.materials.append(mat)
        for p in obj.data.polygons:
            p.use_smooth = True

    spokes(.19, 0, material(BROWN))
    spokes(.11, r * .07, brass())
    ring(.84, .125, 0, material(BROWN))
    ring(.84, .09, r * .09, brass())
    ring(.88, .018, r * .18, brass(-.45))
    for i in range(6):
        a = -i * pi / 3
        dome(cos(a) * r * .84, sin(a) * r * .84, r * .17, r * .06, r * .05, brass(.25))
    prism(circle(0, 0, r * .29), 0, r * .17, material(BROWN), 3)
    dome(0, 0, r * .17, r * .23, r * .11, brass(-.25))
    dome(0, 0, r * .25, r * .13, r * .09, brass(.25))


def slat():
    """One shutter slat. Uniform across its width, so it can stretch to any screen."""
    box(0, 0, -10, 640, 120, 10, material(BROWN))
    for y in (38, 2, -34):
        data = bpy.data.meshes.new('rib')
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=48, radius1=17, radius2=17, depth=640)
        bm.to_mesh(data)
        bm.free()
        rib = link('rib', data, material('1b2440', .5, .35))
        rib.location = (0, y, -6)
        rib.rotation_euler.y = pi / 2
        rib.scale.x = .7
    box(0, -55.5, 0, 640, 9, 18, brass(), 3)


def plate(color):
    def cut(w, h, c):
        x, y = w / 2, h / 2
        return [(-x + c, y), (x - c, y), (x, y - c), (x, -y + c), (x - c, -y), (-x + c, -y), (-x, -y + c), (-x, y - c)]

    prism(cut(388, 158, 16), 0, 8, material(BROWN), 3)
    prism(cut(378, 148, 14), 4, 10, brass(), 4)
    prism(cut(364, 134, 11), 8, 10, material(color, .2, .38), 3)
    for i, (x, y) in enumerate(((-167, 52), (167, 52), (-167, -52), (167, -52))):
        screw(x, y, 19, 7, i + 3)


def slot():
    box(0, 0, 0, 296, 46, 10, material(BROWN), 4)
    box(0, 0, 6, 288, 38, 10, brass(), 5)
    box(0, 0, 14, 244, 14, 4, material(NIGHT, 0, .9), 2)
    for y in (9.5, -9.5):
        box(0, y, 14, 252, 5, 8, brass(-.3), 2)
    for i, x in enumerate((-133, 133)):
        screw(x, 0, 16, 6, i + 5)


def bill():
    """A banknote caught mid-flutter."""
    w, h, nx, ny = 144, 72, 32, 8
    points, uvs = [], []
    for j in range(ny + 1):
        for i in range(nx + 1):
            u, v = i / nx, j / ny
            points.append((w * (u - .5), h * (v - .5) + 4 * sin(u * pi), 11 * sin(u * tau * 1.1 + v)))
            uvs.append((u, v))
    faces = [(a, a + 1, a + nx + 2, a + nx + 1) for j in range(ny) for a in range(j * (nx + 1), j * (nx + 1) + nx)]
    data = bpy.data.meshes.new('bill')
    data.from_pydata(points, [], faces)
    layer = data.uv_layers.new()
    for loop in data.loops:
        layer.data[loop.index].uv = uvs[loop.vertex_index]
    for p in data.polygons:
        p.use_smooth = True
    m = bpy.data.materials.new('bill')
    m.use_nodes = True
    nodes, links = m.node_tree.nodes, m.node_tree.links
    tex = nodes.new('ShaderNodeTexImage')
    tex.image = bpy.data.images.load(str(root / 'Assets/Resources/CashBill.png'))
    shader = nodes.get('Principled BSDF')
    shader.inputs['Roughness'].default_value = .7
    links.new(tex.outputs['Color'], shader.inputs['Base Color'])
    links.new(tex.outputs['Alpha'], shader.inputs['Alpha'])
    link('bill', data, m)


def render(name, build, width, height, scale, centre=(0, 0)):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    materials.clear()
    build()
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 48
    scene.cycles.use_denoising = True
    scene.render.resolution_x, scene.render.resolution_y = round(width * scale), round(height * scale)
    scene.render.film_transparent = True
    scene.render.image_settings.color_mode = 'RGBA'
    scene.view_settings.view_transform = 'Standard'
    camera = bpy.data.cameras.new('camera')
    camera.type = 'ORTHO'
    camera.ortho_scale = max(width, height)
    camera.clip_end = 6000
    scene.camera = bpy.data.objects.new('camera', camera)
    scene.camera.location = (*centre, 2000)
    scene.collection.objects.link(scene.camera)
    # Light falls from the top left, as on the rest of the vault.
    sun = bpy.data.lights.new('sun', 'SUN')
    sun.energy = 2.8
    sun.angle = .3
    lamp = bpy.data.objects.new('sun', sun)
    lamp.rotation_euler = (math.radians(-38), math.radians(-28), 0)
    scene.collection.objects.link(lamp)
    world = scene.world = bpy.data.worlds.new('world')
    world.use_nodes = True
    background = world.node_tree.nodes.get('Background')
    background.inputs['Color'].default_value = (.55, .6, .75, 1)
    background.inputs['Strength'].default_value = .65
    scene.render.filepath = str(out / (name + '.png'))
    bpy.ops.render.render(write_still=True)


ART = {
    'DoorLeft': (lambda: door(-1), 860, 960, 1.5, (-430, 0)),
    'DoorRight': (lambda: door(1), 860, 960, 1.5, (430, 0)),
    'Wheel': (wheel, 300, 300, 2),
    'Slat': (slat, 540, 120, 2),
    'CardBerry': (lambda: plate(BERRY), 390, 160, 2),
    'CardOcean': (lambda: plate(OCEAN), 390, 160, 2),
    'Slot': (slot, 300, 50, 2),
    'Bill': (bill, 150, 90, 2),
}
for name in sys.argv[1:] or ART:
    render(name, *ART[name])
