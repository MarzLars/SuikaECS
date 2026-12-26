"""Faceted street loot. One Blender mesh per item, in a unit-diameter envelope."""
import bpy
import bmesh
from math import sin, cos, pi, tau, sqrt
from mathutils import Vector, Matrix

# The exporter stores the surface class in vertex alpha, for one draw per object.
METAL, JEWEL, DARK = 64, 128, 192
GOLD = ('Polished gold', 'FFBC19', METAL)
PALE = ('Champagne gold', 'FFE488', METAL)
BRASS = ('Antique gold', 'B46106', METAL)
COPPER = ('Copper', 'FF681D', METAL)
SILVER = ('Sterling silver', 'CBEBFF', METAL)
STEEL = ('Gunmetal', '425477', METAL)
INK = ('Obsidian', '120D24', DARK)
RUBY = ('Ruby', 'FF085D', JEWEL)
JADE = ('Emerald', '00EF7D', JEWEL)
ICE = ('Diamond', '45DFFF', JEWEL)

def surface(spec):
    name, rgb, kind = spec
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    mat = bpy.data.materials.new(name)
    mat['rgb'], mat['kind'] = rgb, kind
    mat.diffuse_color = tuple((v / 255)**2.2 for v in bytes.fromhex(rgb)) + (1,)
    mat.metallic = 1 if kind == METAL else 0
    mat.roughness = .24 if kind == METAL else .08
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get('Principled BSDF')
    bsdf.inputs['Base Color'].default_value = mat.diffuse_color
    bsdf.inputs['Metallic'].default_value = mat.metallic
    bsdf.inputs['Roughness'].default_value = mat.roughness
    if kind == JEWEL:
        bsdf.inputs['IOR'].default_value = 2.42 if spec == ICE else 1.6
        bsdf.inputs['Transmission Weight'].default_value = .42
    return mat

class Treasure:
    def __init__(self):
        self.points, self.faces, self.styles = [], [], []

    def part(self, points, faces, style):
        offset = len(self.points)
        self.points.extend(Vector(v) for v in points)
        self.faces.extend(tuple(i+offset for i in face) for face in faces)
        self.styles.extend(style if isinstance(style,list) else [style]*len(faces))

    def loft(self, rings, bands, caps, split=False):
        n = len(rings[0])
        faces, styles = [], []
        for row in range(len(rings)-1):
            for j in range(n):
                a,b = row*n+j,row*n+(j+1)%n
                if split:
                    faces.extend([(a,b,a+n),(b,b+n,a+n)])
                    styles.extend([bands[row]]*2)
                else:
                    faces.append((a,b,b+n,a+n))
                    styles.append(bands[row])
        k = (len(rings)-1)*n
        self.part(sum(rings,[]),faces+[tuple(reversed(range(n))),tuple(range(k,k+n))],styles+list(caps))

    def plate(self, outline, z, depth, style, bevel=.04, center=(0,0)):
        # Successive, inset front and rear rings leave the sides visibly solid.
        x0,y0 = center
        rings = [[(x0+x*s,y0+y*s,z+h) for x,y in outline] for h,s in
                 [(-depth,1-bevel),(-depth*.65,1),(depth*.58,1),(depth,1-bevel)]]
        self.loft(rings,[style]*3,[style]*2)

    def stud(self,x,y,z,w,h,d,style,n=8):
        rings = [[(x+w*r*cos(j*tau/n),y+h*r*sin(j*tau/n),z+d*a) for j in range(n)]
                 for a,r in [(-1,.6),(0,1),(.78,.72),(1,.37)]]
        self.loft(rings,[style]*3,[style]*2,style[2]==JEWEL)

    def finish(self, name, layer, layers, tilt=0):
        data = bpy.data.meshes.new(name)
        data.from_pydata(self.points,[],self.faces)
        slots = list(dict.fromkeys(self.styles))
        for spec in slots: data.materials.append(surface(spec))
        for face,spec in zip(data.polygons,self.styles): face.material_index = slots.index(spec)
        bm = bmesh.new()
        bm.from_mesh(data)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.to_mesh(data)
        bm.free()
        # Every vertex stays inside the collider for ANY rotation, including held sway.
        factor = .491 / max(v.co.length for v in data.vertices)
        data.transform(Matrix.Rotation(tilt,4,'X') @ Matrix.Scale(factor,4))
        data.update()
        obj = bpy.data.objects.new(name,data)
        bpy.context.collection.objects.link(obj)
        layers[layer] = [obj]

def octagon(x,y,cut):
    return [(x,y-cut),(x-cut,y),(-x+cut,y),(-x,y-cut),(-x,-y+cut),(-x+cut,-y),(x-cut,-y),(x,-y+cut)]

def star():
    t=Treasure()
    for scale,z,metal in [(1,0,COPPER),(.78,.092,BRASS),(.65,.128,PALE)]:
        outline=[]
        for i in range(10):
            a=pi/2+i*pi/5
            r=scale*(.5 if i%2==0 else 1)
            outline.append((r*cos(a),r*sin(a)))
        t.plate(outline,z,.09 if scale==1 else .026,metal,.12)
    t.stud(0,0,.17,.26,.26,.13,COPPER,5)
    return t

def padlock():
    t=Treasure()
    # Curved silver shackle with an open gap between its legs.
    rings=[]
    for a in [0]+[i*pi/14 for i in range(15)]+[pi]:
        y = -.12 if len(rings) in (0,16) else .26+.44*sin(a)
        rings.append([((.44+.125*cos(b))*cos(a), y+.125*cos(b)*sin(a),.125*sin(b))
                      for b in (tau*i/10 for i in range(10))])
    t.loft(rings,[SILVER]*16,[STEEL]*2)
    t.plate(octagon(.75,.49,.14),-.03,.25,STEEL,.09,(0,-.27))
    t.plate(octagon(.71,.445,.12),.20,.11,SILVER,.09,(0,-.27))
    t.plate(octagon(.61,.345,.09),.31,.018,STEEL,.05,(0,-.27))
    t.plate(octagon(.57,.31,.08),.333,.018,SILVER,.04,(0,-.27))
    t.stud(0,-.18,.357,.176,.176,.02,INK,12)
    t.plate([(-.075,.14),(.075,.14),(.136,-.14),(-.136,-.14)],.363,.012,INK,0,(0,-.38))
    for s in [-1,1]: t.stud(.44*s,-.27,.36,.077,.077,.037,GOLD)
    return t

def skull():
    t=Treasure()
    # Broad temporal arch, domed cranium, tapering cheekbones and recessed jaw.
    sections=[(-.73,.37,.26),(-.55,.50,.36),(-.36,.55,.42),(-.30,.76,.41),
              (-.08,.81,.46),(.24,.88,.55),(.49,.81,.53),(.72,.63,.41),(.88,.33,.25),(.93,.11,.10)]
    rings=[]
    for y,w,d in sections:
        rings.append([(w*cos(a),y,d*sin(a)-.08) for a in (tau*i/20 for i in range(20))])
    t.loft(rings,[GOLD]*(len(rings)-1),[BRASS,GOLD])
    for side in [-1,1]:
        def socket(scale,z):
            return [(side*(.36+scale*x),.04+scale*(y+x*.24),z-.37*x)
                    for x,y in [(-.26,.12),(-.17,.19),(.14,.23),(.26,.16),(.27,-.04),
                                (.16,-.22),(-.05,-.24),(-.22,-.16),(-.26,-.04)]]
        t.loft([socket(1.32,.38),socket(1.12,.54),socket(1,.57),socket(.87,.455)],
               [GOLD,PALE,BRASS],[BRASS,INK])
        t.stud(.36*side,-.005,.48,.145,.118,.025,INK)
        t.stud(.617*side,-.245,.255,.171,.125,.118,GOLD)
        # Bold, angled brow hovering over the dark socket.
        t.plate([(side*x,y) for x,y in [(.02,.26),(.64,.48),(.67,.37),(.14,.16)]],
                .50,.075,GOLD,.025)
    t.plate([(-.04,.135),(.04,.135),(.14,-.105),(.055,-.12),(0,-.06),(-.055,-.12),(-.14,-.105)],
            .462,.037,INK,.06,(0,-.237))
    t.plate(octagon(.494,.18,.08),.312,.092,BRASS,.05,(0,-.565))
    for i in range(-2,3):
        t.plate(octagon(.086,.16-.015*abs(i),.026),.41-.02*abs(i),.088,GOLD,.16,(i*.183,-.59+.021*abs(i)))
    return t

def emerald():
    t=Treasure()
    outline=octagon(.745,.88,.31)
    for scale,z,depth,metal in [(1,-.105,.176,GOLD),(.93,.068,.06,INK)]:
        t.plate([(scale*x,scale*y) for x,y in outline],z,depth,metal,.06)
    rings=[[(x*s,y*s,z) for x,y in outline] for s,z in [(.82,-.1),(.89,.136),(.79,.263),(.61,.36),(.48,.403)]]
    t.loft(rings,[JADE]*4,[JADE,JADE],True)
    for x,y in outline:
        if abs(y)>.7: t.stud(.92*x,.93*y,.167,.076,.09,.102,PALE)
    return t

def crown():
    t=Treasure()
    # Open gold circlet, five higher points across the face, shorter points behind.
    rings=[]
    for row in range(4):
        ring=[]
        for i in range(32):
            a=tau*i/32
            front=max(0,cos(a))
            peak=(i%4==0)
            y=[-.54,-.24,.06,(.38+.47*front if peak else .05+.09*front)][row]
            r=[.65,.69,.75,.9 if peak else .78][row]
            ring.append((r*sin(a),y,r*cos(a)*.72))
        rings.append(ring)
    inner=[[(x*.89,y-.035,z*.89) for x,y,z in ring] for ring in reversed(rings)]
    # Join the inner and outer walls at the lower lip without filling the opening.
    allrings=rings+inner
    faces=[]; colors=[]
    for k in range(8):
        for j in range(32):
            a=k*32+j; b=k*32+(j+1)%32
            faces.append((a,b,(b+32)%256,(a+32)%256))
            colors.append([BRASS,GOLD,GOLD,PALE,BRASS,BRASS,BRASS,GOLD][k])
    t.part(sum(allrings,[]),faces,colors)
    for i in range(0,32,4):
        x,y,z=rings[-1][i]
        t.stud(x,y,z,.086,.086,.086,PALE)
    for y in (-.54,-.225):
        lip=[[(r*sin(a),y+h,.72*r*cos(a)) for a in (j*tau/32 for j in range(32))]
             for r,h in [(.67,-.055),(.735,-.02),(.735,.036),(.67,.068)]]
        t.loft(lip,[GOLD,PALE,GOLD],[BRASS,BRASS])
    for i in range(-3,4):
        a=i*.438
        t.stud(.706*sin(a),-.38,.514*cos(a),.071,.071,.055,RUBY)
    for s in [-1,1]:
        t.stud(s*.535,.123,.41,.114,.161,.083,PALE)
        t.stud(s*.535,.123,.474,.077,.121,.073,RUBY)
    t.stud(0,.16,.58,.274,.345,.082,BRASS,4)
    t.stud(0,.16,.65,.245,.318,.081,PALE,4)
    t.stud(0,.16,.72,.193,.266,.132,RUBY,4)
    return t

def diamond(small=False):
    t=Treasure()
    # Brilliant cut: culet, pavilion, girdle, upper facets and flat table.
    n=8 if small else 16
    profile=[(.014,-.998,0),(1,.143,0),(.56,.55,0)] if small else [
        (.012,-.999,0),(.59,-.345,.38),(1,.154,0),(1,.198,0),(.798,.408,.48),(.566,.58,0)]
    rings=[[(r*sin(a),y,r*cos(a)) for a in (tau*(j+turn)/n for j in range(n))]
           for r,y,turn in profile]
    t.loft(rings,[ICE]*(len(rings)-1),[ICE,ICE],True)
    return t

def cash():
    """A strapped bundle, including the exposed edges of the paper and a raised seal."""
    t=Treasure()
    forest=('Banknote shadow','064331',255)
    mint=('Mint rag paper','BDFFB0',255)
    green=('Dollar green','1CDB71',255)
    teal=('Banknote ink','008254',255)
    cream=('Linen strap','FFF0B0',255)
    def slab(w,h,z,d,mat,x=0,y=0,cut=.034):
        t.plate(octagon(w,h,cut),z,d,mat,.018,(x,y))
    # Slightly staggered edges catch the light when the bundle banks.
    slab(1,.457,0,.128,forest)
    for k in range(5):
        slab(1+.007*sin(3*k),.465,.048*k-.095,.021,mint if k%2==0 else green,.008*cos(4*k))
    slab(1,.47,.128,.014,green)
    slab(.97,.438,.145,.006,mint)
    slab(.925,.398,.154,.005,forest,cut=.083)
    slab(.897,.369,.161,.004,teal,cut=.085)
    slab(.849,.322,.168,.005,green,cut=.13)
    for side in (-1,1):
        x=side*.567
        slab(.102,.482,.022,.162,GOLD,x,cut=.012)
        slab(.069,.488,.022,.17,cream,x,cut=.01)
        for y in (-.24,.24):
            t.plate([(0,.087),(.067,0),(0,-.087),(-.067,0)],.176,.006,mint,.04,(side*.791,y))
    for radius,z,mat in [(.383,.18,forest),(.352,.194,PALE),(.313,.207,teal)]:
        t.plate([(radius*cos(j*tau/20),radius*sin(j*tau/20)) for j in range(20)],z,.009,mat)
    # Chunky dollar emblem on the face of the seal.
    slab(.027,.277,.224,.007,PALE,cut=.008)
    glyph=[(.19,.15),(.125,.218),(-.117,.218),(-.19,.15),(-.19,.048),(-.126,-.021),
           (.079,-.063),(.079,-.126),(-.075,-.126),(-.105,-.089),(-.207,-.123),
           (-.13,-.22),(.117,-.22),(.19,-.15),(.19,-.026),(.13,.03),(-.077,.07),
           (-.077,.126),(.078,.126),(.108,.09)]
    t.plate(glyph,.247,.023,GOLD,.09)
    return t

def build(layers):
    cash().finish('Vault cash bundle','Cash',layers)
    for i,(name,fn,tilt) in enumerate([
        ('Copper star',star,.09),('Silver lock',padlock,.03),('Golden skull',skull,.04),
        ('Emerald',emerald,.10),('Ruby crown',crown,.20),('Blue diamond',diamond,.32)]):
        fn().finish(name,'Coin'+str(i),layers,tilt)
    bar=Treasure()
    bar.plate(octagon(.84,.46,.115),0,.28,GOLD,.21)
    bar.finish('Mini bullion','Chip2',layers,.32)
    diamond(True).finish('Mini diamond','Chip5',layers,.32)
