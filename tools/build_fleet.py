"""Blender 4.3 • build editable, metre-scale originals. +Y nose, Z up."""
import bpy
import bmesh
import math
import os
from math import sin, cos, pi, sqrt
from mathutils import Vector
from pathlib import Path

root = Path(__file__).resolve().parents[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

def material(name, rgb, metallic=0, rough=.3, kind=0, light=0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bs = m.node_tree.nodes['Principled BSDF']
    color = [((rgb >> i & 255)/255)**2.2 for i in (16,8,0)] + [1]
    bs.inputs['Base Color'].default_value = color
    bs.inputs['Metallic'].default_value = metallic
    bs.inputs['Roughness'].default_value = rough
    if kind in (1,2):
        bs.inputs['Coat Weight'].default_value = .55
        bs.inputs['Coat Roughness'].default_value = .13
    bs.inputs['Emission Color'].default_value = color
    bs.inputs['Emission Strength'].default_value = light
    m.diffuse_color = color
    m['surface'] = kind
    return m

glass = material('Solar glass',0x213646,.53,.14,2)
trim = material('Satin graphite',0x24292f,.25,.35)
black = material('Intake',0x101419,0,.5)
rubber = material('Tyre rubber',0x24262a,0,.69)
alloy = material('Machined alloy',0xc3c9cc,.85,.21,3)
steel = material('Gunmetal',0x51585e,.62,.35,3)
red = material('Brake lens',0xe61423,.25,.17,4,.4)
white = material('LED strip',0xe7f6ff,.18,.14,5,2)
plate = material('Porcelain',0xe2e5df)
amber = material('Indicator',0xf18b21,.25,.21)
cars = ['Sedan','Hatch','Crossover','Taxi']

def mesh(name, mat, verts, faces, closed=False, smooth=True, bevel=0):
    data = bpy.data.meshes.new(name)
    data.from_pydata(verts, [], faces)
    data.materials.append(mat)
    if closed:
        bm = bmesh.new()
        bm.from_mesh(data)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.to_mesh(data)
        bm.free()
    for poly in data.polygons:
        poly.use_smooth = smooth
    ob = bpy.data.objects.new(name,data)
    group.objects.link(ob)
    ob.parent = car
    if bevel:
        mod = ob.modifiers.new('Fillet','BEVEL')
        mod.width = bevel
        mod.segments = 2
        mod.harden_normals = True
        ob.modifiers.new('Panel normals','WEIGHTED_NORMAL')
    return ob

def box(name,mat,x,y,z,a,b,c,r=0,angle=0):
    verts = [(i*a/2,j*b/2,k*c/2) for i in (-1,1) for j in (-1,1) for k in (-1,1)]
    ob = mesh(name,mat,verts,[(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)],True,False,r)
    ob.location = (x,y,z)
    ob.rotation_euler.x = angle
    return ob

def loft(name,mat,rows,wrap=False,caps=False):
    n = len(rows[0])
    faces = []
    for j in range(len(rows)-1):
        for i in range(n if wrap else n-1):
            a,b = j*n+i,j*n+(i+1)%n
            faces.append((a,b,b+n,a+n))
    if caps:
        faces.extend([tuple(reversed(range(n))),tuple(range(len(rows)*n-n,len(rows)*n))])
    return mesh(name,mat,sum(rows,[]),faces,caps)

def tube(name,mat,points,r):
    data = bpy.data.curves.new(name,'CURVE')
    data.dimensions = '3D'
    data.bevel_depth = r
    data.bevel_resolution = 0
    data.use_fill_caps = True
    path = data.splines.new('POLY')
    path.points.add(len(points)-1)
    for p,v in zip(path.points,points):
        p.co = (*v,1)
    ob = bpy.data.objects.new(name,data)
    group.objects.link(ob)
    ob.parent = car
    data.materials.append(mat)
    return ob

def wheel(s,y):
    def lathe(name,mat,profile):
        return loft(name,mat,[[(s*(w+x),y+r*cos(i*pi/16),R+r*sin(i*pi/16))
                                for i in range(32)] for x,r in profile],True,True)
    lathe('Tyre',rubber,[(-.207,R*.87),(-.19,R*.98),(-.16,R),(-.025,R),(.004,R*.95),(.012,R*.81),(.003,R*.68)])
    lathe('Rim',alloy,[(0,R*.712),(.014,R*.704),(.014,R*.655),(.003,R*.64)])
    lathe('Barrel',black,[(.002,R*.64),(.006,R*.64)])
    lathe('Rotor',steel,[(.006,R*.49),(.009,R*.49)])
    lathe('Hub',alloy,[(.01,.053),(.029,.049),(.03,.032)])
    lathe('Cap',trim,[(.03,.029),(.032,.027)])
    for i in range(spokes):
        a = i*2*pi/spokes
        for offset in (-1,1):
            verts = [(s*(w+x), y+r*cos(a+t*offset), R+r*sin(a+t*offset))
                     for x in (.011,.023) for r,t in [(.035,0),(.035,.34),(R*.66,.2),(R*.66,.104)]]
            mesh('Split spoke',alloy,verts,[(0,1,2,3),(4,5,6,7)]+[(j,(j+1)%4,4+(j+1)%4,4+j) for j in range(4)],True,False)

def build(index,color,x,y,rotation):
    global car,group,R,w,spokes
    group = bpy.data.collections.new(cars[index])
    scene.collection.children.link(group)
    car = bpy.data.objects.new(cars[index],None)
    group.objects.link(car)
    car.location = (x,y,0)
    car.rotation_euler.z = math.radians(rotation)
    paint = material(cars[index]+' enamel',color,.38,.24,1)
    suv = index==2
    hatch = index==1
    taxi = index==3
    w,l,b,h,R,spokes = [(.89,2.065,.92,1.44,.323,5),(.838,1.835,.936,1.51,.306,6),
                          (.92,2.065,1.055,1.71,.361,7),(.89,2.065,.92,1.44,.323,5)][index]
    axle = l*.636
    radius = R+.047
    floor = .21 if suv else .146
    def width(y):
        return w-.155*max(0,(abs(y)-l+.36)/.36)**2-.027*cos(y*2.3)
    def belt(y):
        return b-.043*y-.098*max(0,(y-l+.75)/.75)**2-.04*max(0,(-y-l+.33)/.33)**2
    def arch(y):
        d = abs(abs(y)-axle)
        return R+sqrt(max(0,radius**2-d**2)) if d<=radius+.0001 else floor
    stations = sorted(set([-l+i*l/15 for i in range(31)] +
        [s*axle+radius*cos(i*pi/16) for s in (-1,1) for i in range(17)] +
        [s*axle+t*(radius+.014) for s in (-1,1) for t in (-1,1)]))
    rows = []
    for u in stations:
        a,z,k = width(u),belt(u),arch(u)
        side = [(a-.036,k),(a-.004,k+(z-k)*.26),(a,k+(z-k)*.7),
                (a+.005,z-.048),(a-.011,z-.01),(a-.055,z+.014),(a-.16,z+.032)]
        def crown(p,t):
            v = u-.079*(p/a)**2*max(0,(u-l+.65)/.65)**2
            return (p,v,t)
        rows.append([crown(p,t) for p,t in side]+[(0,u,z+.052)]+[crown(-p,t) for p,t in reversed(side)])
    loft('Pressed body',paint,rows,True,True)
    box('Undertray',black,0,0,floor+.11,w*1.78,l*1.9,.22,.05)
    for s in (-1,1):
        for t in (-1,1):
            wheel(s,t*axle)
            lip = [(s*(width(u)-.034),u,arch(u)) for u in stations if abs(u-t*axle)<radius+.02]
            tube('Arch moulding',trim if suv else paint,lip,.029 if suv else .014)
        box('Rocker',trim if suv else paint,s*(w-.062),0,floor+.034,.08,2*(axle-radius),.092,.026)
        tube('Sill',alloy if suv else trim,[(s*(w-.024),u,floor+.04) for u in (-axle+radius,axle-radius)],.009)
        for u in (-.16,.86):
            tube('Door shut',trim,[(s*(width(u)-dx),u,z) for z,dx in
                 [(floor+.03,.027),(.42,0),(belt(u)-.052,-.006),(belt(u)+.013,.048)]],.005)
        for u in (-.052,-.79):
            box('Pull',alloy,s*(width(u)+.003),u,belt(u)-.079,.032,.157,.034,.012)
        tube('Mirror stalk',trim,[(s*(w-.116),.74,b+.008),(s*(w+.062),.71,b+.077)],.028)
        box('Mirror',trim,s*(w+.071),.72,b+.086,.19,.135,.098,.044)
        box('Mirror cap',paint,s*(w+.071),.734,b+.11,.188,.118,.067,.03)
        box('Mirror glass',alloy,s*(w+.071),.651,b+.082,.143,.011,.059,.005)
        if taxi:
            for i in range(16):
                u = (i-7.5)*.099
                box('Checker',trim,s*(width(u)-.001),u,.64+.044*(i%2),.012,.097,.045)
    # Cabin rings with progressive rake, cambered glass and roof crown.
    back,front = (-1.67 if suv else -1.51 if hatch else -1.56),1.11 if not hatch else .984
    rear,top = (-1.37 if suv else -1.15 if hatch else -.88),(.39 if suv else .30)
    def pane(t,d):
        a = w-.081-.153*t+.021*sin(pi*t)
        x = a*max(-1,min(1,cos(d)*1.078))
        y = (back+(rear-back)*t if sin(d)<0 else front+(top-front)*t)
        y *= min(1,abs(sin(d))*1.29)
        return x,y,b+.012+(h-b-.076)*t-.043*y*(1-t)+.026*(1-(x/a)**2)
    angles = [i*pi/32 for i in range(64)]
    def ring(t):
        return [pane(t,d) for d in angles]
    loft('Glazing',glass,[ring(t) for t in (0,.16,.5,.84,1)],True)
    for t,mat in ((.057,alloy),(.951,trim)):
        loop = ring(t)
        tube('Window seal',mat,loop+[loop[0]],.013)
    for s in (-1,1):
        for d,thick,mat in [(pi/4,.043,paint),(-.092,.047,trim),(-pi/4,.093,paint)]:
            pts = [pane(t,d if s>0 else pi-d) for t in (0,.16,.5,.84,1)]
            tube('Pillar',mat,pts,thick)
    loft('Roof',trim if hatch else paint,[ring(.94),ring(1)]+
         [[(x*k,y*k-.02,h-z) for x,y,_ in ring(1)] for k,z in [(.95,.019),(.77,0),(.28,-.009)]],True,True)
    if suv or hatch:
        box('Spoiler',trim if hatch else paint,0,rear+.045,h-.033,1.28,.29,.064,.03)
    if suv:
        for s in (-1,1):
            tube('Roof rail',alloy,[(s*.55,u,h+z) for u,z in [(-1.21,-.04),(-1.09,.06),(.12,.06),(.27,-.04)]],.023)
        box('Panorama',glass,0,-.41,h+.006,.93,1.23,.015,.007)
    if not taxi:
        box('Aerial',trim if hatch else paint,0,rear+.27,h+.022,.054,.143,.048,.02)
    if taxi:
        box('Hire sign base',trim,0,-.32,h+.023,.595,.247,.055,.026)
        box('Hire sign',plate,0,-.32,h+.113,.55,.2,.153,.03)
        font = bpy.data.curves.new('Taxi lettering','FONT')
        font.body='TAXI'
        font.align_x='CENTER'
        font.align_y='CENTER'
        font.size=.147
        font.materials.append(black)
        label=bpy.data.objects.new('TAXI',font)
        group.objects.link(label)
        label.parent=car
        label.location=(0,-.214,h+.11)
        label.rotation_euler=(pi/2,0,pi)
    for s in (-1,1):
        z = belt(s*l)
        a = width(s*l)
        box('Valance',trim,0,s*(l-.113),floor+.05,2*a+.05,.219,.113,.046)
        box('Plate frame',black,0,s*(l+.011),z-.26,.485,.021,.135,.009)
        box('Plate',plate,0,s*(l+.023),z-.26,.441,.011,.105,.004)
        if s>0:
            for t in (-1,1):
                box('Bumper insert',paint,t*.637,l-.065,floor+.208,.202,.068,.273,.032)
            box('Lower grille',black,0,l-.009,floor+.189,1.21,.048,.192,.02)
            for i in range(3):
                box('Louvre',steel,0,l+.018,floor+.123+i*.047,1.133,.01,.009)
            box('Upper grille',trim,0,l+.004,z-.091,.735,.024,.15,.012)
            box('Brightwork',alloy,0,l+.017,z-.048,.714,.012,.021)
        else:
            box('Boot reveal',trim,0,-l-.005,z-.077,1.28,.024,.049,.009)
        for t in (-1,1):
            def lamp(u,d,offset):
                xx=.35+u*.456
                sweep=.067*xx**2/a**2 if s>0 else 0
                return (t*xx,s*(l+.016-sweep-.117*max(0,(u-.62)/.38)**1.5+offset),
                        z-.089+.043*u+.026*u*u+d)
            samples = [i/12 for i in range(13)]
            loft('Lamp surround',black if s>0 else red,[[lamp(u,d*(1-.38*u),0) for u in samples] for d in (-.072,.058)])
            for d in (.035,-.036):
                tube('Light ribbon',white if s>0 else red,[lamp(u,d*(1-.38*u),.008) for u in samples],.011)
            for i in range(3):
                u = .18+i*.149
                box('Lens',alloy if s>0 else white,*lamp(u,-.003,.006),.05,.018,.03,.007)
            box('Side marker',amber if s>0 else red,*lamp(.713,0,.005),.036,.034,.047,.007)
            if s>0:
                box('Air curtain',trim,t*.668,l-.025,floor+.203,.088,.029,.172,.014)
                box('Fog lamp',white,t*.668,l-.009,floor+.238,.059,.012,.018,.004)
                hood = [1.09+i*(l-1.14)/10 for i in range(11)]
                tube('Bonnet gap',steel,[(t*(.628-.11*(u-1.09)),u,belt(u)+.039) for u in hood],.004)
                tube('Hood crease',paint,[(t*(.55-.18*(u-1.09)),u,belt(u)+.035) for u in hood],.012)
            if s<0:
                box('Reflector',red,t*.588,-l-.008,floor+.175,.179,.019,.034,.008)

build(0,0xf1f1e9,2.62,3,-52)
build(1,0xd73e25,-2.62,3,-52)
build(2,0x476d86,2.62,-2.14,-52)
build(3,0xffbc0e,-2.62,-2.14,-52)

bpy.ops.mesh.primitive_plane_add(size=180,location=(0,0,-.002))
bpy.context.object.data.materials.append(material('Gallery floor',0xb1bbc2,0,.55))
bpy.ops.object.camera_add(location=(0,18,11))
cam=bpy.context.object
cam.rotation_euler=(Vector((0,0,.73))-cam.location).to_track_quat('-Z','Y').to_euler()
cam.data.type='ORTHO'
cam.data.ortho_scale=10.86
scene.camera=cam
scene.world=bpy.data.worlds.new('Sky')
scene.world.use_nodes=True
sky=scene.world.node_tree.nodes['Background']
sky.inputs['Color'].default_value=(.64,.76,.88,1)
sky.inputs['Strength'].default_value=.36
for pos,power,a,b in [((-7,2,9),1350,6,1.4),((2,-7,8),1350,9,1.6),((7,2,5),550,1,5)]:
    bpy.ops.object.light_add(type='AREA',location=pos)
    lamp=bpy.context.object
    lamp.data.energy=power
    lamp.data.shape='RECTANGLE'
    lamp.data.size=a
    lamp.data.size_y=b
    lamp.rotation_euler=(-Vector(pos)).to_track_quat('-Z','Y').to_euler()
scene.render.engine='CYCLES'
scene.cycles.use_denoising=False
scene.cycles.max_bounces=3
scene.cycles.samples=int(os.getenv('SAMPLES','4'))
scene.render.resolution_x=int(os.getenv('SIZE','960'))
scene.render.resolution_y=int(scene.render.resolution_x*.66)
scene.render.resolution_percentage=100
scene.view_settings.look='AgX - Medium High Contrast'
scene.render.filepath='//Fleet.png'
bpy.ops.object.select_all(action='DESELECT')
for area in bpy.context.screen.areas:
    if area.type=='VIEW_3D':
        area.spaces.active.region_3d.view_perspective='CAMERA'
        area.spaces.active.overlay.show_overlays=False
        area.spaces.active.shading.color_type='MATERIAL'
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(root/'ArtSource/Fleet.blend'),compress=True)
if os.getenv('OUT'):
    scene.render.filepath=os.getenv('OUT')
    if os.getenv('REVERSE'):
        cam.location=(0,-18,8)
        cam.rotation_euler=(Vector((0,0,.73))-cam.location).to_track_quat('-Z','Y').to_euler()
    bpy.ops.render.render(write_still=True)
