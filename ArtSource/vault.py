"""Low-poly bank vault in portrait stage coordinates. Geometry is batched by motion."""
from math import sin, cos, tau, atan2, hypot

def build(box,tube,mesh):
    ink='090e1c'; iron='25344c'; steel='455e77'; brass='c08237'; gold='ffce6c'
    teal='40edeb'; pink='ff3779'; indigo='151d34'
    def disc(layer,x,y,z,r,h,c):
        tube(layer,x,y,z,r,h,c,True)
    def ring(layer,x,y,z,r,width,c,n=48):
        # Continuous annulus, with an inset wall so the rim has real depth.
        pts=[]; faces=[]
        for j in range(n):
            a=tau*j/n
            pts.extend((x+rad*cos(a),y+rad*sin(a),z+dz) for rad,dz in [(r,-4),(r-3,0),(r-width,0),(r-width-3,-5)])
            for k in range(3):
                u=j*4+k; v=((j+1)%n)*4+k
                faces.append((u,v,v+1,u+1))
        mesh(layer,pts,faces,[(0,0)]*len(pts),c)
    box('Wall',0,0,-392,650,1080,12,ink)
    for i in range(-3,4):
        box('Wall',88*i,0,-375,86,1040,16,indigo,bevel=5)
    # Mechanical lock. Wheel is centred on its own origin for runtime rotation.
    cy=-108
    for r,w,z,c in [(208,24,-344,'253451'),(178,5,-332,'46617a'),(163,14,-324,'233249'),(108,4,-310,'293752')]:
        ring('Safe',0,cy,z,r,w,c)
    for j in range(24):
        a=tau*j/24
        box('Safe',137*cos(a),cy+137*sin(a),-300,19 if j%3==0 else 9,4,3,'455471',a)
        if j%2==0: disc('Safe',195*cos(a),cy+195*sin(a),-325,6,6,ink)
    for j in range(6):
        a=tau*j/6
        box('Wheel',54*cos(a),54*sin(a),-262,90,13,12,'405573',a,3)
    ring('Wheel',0,0,-249,95,13,'566881')
    for r,z,c in [(43,-244,ink),(34,-236,'52607a'),(26,-228,'1b2841'),(13,-220,'675341')]:
        disc('Wheel',0,0,z,r,9,c)
    for s in [-1,1]:
        # Two sliding security shutters with interlocking ribs.
        layer='Left' if s<0 else 'Right'
        box(layer,90*s,cy,-192,180,598,18,iron,bevel=5)
        for j in range(10):
            y=cy-265+59*j
            box(layer,91*s,y,-177,164,54,10,steel,bevel=4)
            box(layer,91*s,y,-170,134,4,2,iron)
        box(layer,s*9,cy,-161,16,594,10,brass,bevel=3)
        for j in range(12):
            y=470-85*j; x=s*249
            box('Boxes',x,y,-144,107,82,21,iron,bevel=6)
            box('Boxes',x,y,-129,92,66,10,'364661',bevel=4)
            box('Boxes',x,y+15,-121,49,12,8,ink,bevel=2)
            box('Boxes',x,y+15,-115,39,4,4,brass)
            disc('Boxes',x,y-11,-117,11,8,brass)
            disc('Boxes',x,y-11,-111,7,5,ink)
            box('Boxes',x,y-11,-106,2,10,2,steel,.42)
        # Rails and light strips sit outside the playable interior.
        x=186*s
        box('Frame',x,-103,-64,20,606,26,steel,bevel=4)
        box('Frame',x,-103,-46,10,596,11,ink,bevel=3)
        box('Frame',x,-103,-39,3,590,2,teal)
        for y in [181,-52,-215,-386]:
            box('Frame',x,y,-31,23,27,13,brass,bevel=4)
            disc('Frame',x,y,-22,6,6,ink)
            box('Frame',x,y,-17,8,2,2,gold,.7)
        # Emitters use local y=0 and follow the HUD loss threshold.
        box('Emitters',x,0,-28,26,36,16,iron,bevel=4)
        box('Emitters',179*s,0,-16,10,22,10,'ff1743',bevel=3)
        box('Emitters',175*s,0,-9,4,13,5,'ffe5db')
        for y in [363,-333]:
            box('Bolts',s*265,y,-59,104,30,25,ink,bevel=6)
            for j,c in enumerate([steel,brass,steel]):
                box('Bolts',s*(224+22*j),y,-36,20,24,24,c,bevel=4)
        # Painted strokes, drops and offset outline on the outer safe panels.
        def tag(cx,cy,paths,color):
            for dz,dx,w,c in [(-85,2,10,ink),(-77,0,5,color)]:
                for path in paths:
                    for (a,b),(u,v) in zip(path,path[1:]):
                        box('Tags',cx+dx+(a+u)/2,cy+(b+v)/2,-0.01*cx+dz,hypot(u-a,v-b)+3,w,1,c,atan2(v-b,u-a))
            for j in range(3):
                box('Tags',cx-16+14*j,cy-28-j*4,-72,2,14+j*9,1,color)
        crown=[[(-19,-20),(-31,15),(-10,2),(1,34),(9,5),(30,24),(19,-14),(-19,-20)],[(-21,-29),(25,-21)]]
        dollar=[[(24,23),(8,29),(-15,18),(-21,5),(16,-3),(20,-15),(-4,-28),(-24,-24)],[(8,43),(-7,-40)]]
        tag(234*s,235,crown if s<0 else dollar,pink if s<0 else teal)
        tag(236*s,-154,dollar if s<0 else crown,teal if s<0 else pink)
    box('Frame',0,-400,-55,390,20,22,steel,bevel=4)
    box('Frame',0,-400,-39,355,12,6,ink)
    for i in range(-9,10): box('Frame',i*18,-400,-34,9,11,2,brass,-.42)
    # Armoured score fascia
    box('Header',0,414,-100,386,174,24,iron,bevel=12)
    box('Header',0,414,-80,360,156,22,ink,bevel=10)
    for s in [-1,1]:
        box('Header',s*170,414,-66,4,103,3,brass)
        for y in [353,462]: disc('Header',s*180,y,-64,5,5,steel)
