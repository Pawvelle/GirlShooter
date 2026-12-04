"""Build the original Pier 04 environment meshes with Blender's background Python."""
import math
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

OUT = Path(__file__).resolve().parents[1] / "Assets/Env/Harbor/Pier04"
OUT.mkdir(parents=True, exist_ok=True)
TAU = 2 * math.pi

# Names are the surface slots bound by HarborPier04.cs.
SWATCHES = {
    "Chalk": "DCD2B5", "Ceramic": "E7DDCC", "Brick": "AC7865",
    "Blue": "35728A", "Jade": "368075", "Gold": "D9A33B", "Red": "B95136",
    "Deep": "253D4B", "Zinc": "929F9F", "Glass": "567786", "Rubber": "34383C",
    "Cast": "AEA696", "Amber": "E38335", "Lamp": "E8E3D0", "Room": "576D74", "Lunch": "F3D9AA",
    "Sign": "F1E2BC", "Poster": "E2DABD", "Fleet": "F1E2BC",
    "Freight": "F1E2BC", "Shop": "F1E2BC", "Caution": "E2C367", "Soda": "E4E5CA", "Intake": "DDD0A7", "VehicleGlass": "567786", "Market": "F1E2BC", "North": "F1E2BC",
}


def color(hexcode):
    s = [int(hexcode[i:i+2], 16) / 255 for i in (0, 2, 4)]
    return tuple((c / 12.92 if c < .04045 else ((c + .055) / 1.055) ** 2.4) for c in s) + (1,)


def material(name):
    existing = bpy.data.materials.get(name)
    if existing:
        return existing
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = color(SWATCHES[name])
    return mat


def mesh(name, points, faces, slots, bevel=0, smooth=False, uv=None, closed=False):
    data = bpy.data.meshes.new(name)
    data.from_pydata(points, [], faces)
    for slot in dict.fromkeys(slots):
        data.materials.append(material(slot))
    indices = {m.name: i for i, m in enumerate(data.materials)}
    for polygon, slot in zip(data.polygons, slots):
        polygon.material_index = indices[slot]
        polygon.use_smooth = smooth
    if closed:
        bm = bmesh.new()
        bm.from_mesh(data)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(data)
        bm.free()
    data.update()

    layer = data.uv_layers.new(name="Surface")
    for polygon in data.polygons:
        normal = polygon.normal
        axis = max(range(3), key=lambda i: abs(normal[i]))
        axes = [(1, 2), (0, 2), (0, 1)][axis]
        for loop in polygon.loop_indices:
            index = data.loops[loop].vertex_index
            point = data.vertices[index].co
            layer.data[loop].uv = uv[index] if uv else tuple(point[i] * .53 for i in axes)

    obj = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(obj)
    if bevel:
        modifier = obj.modifiers.new("Manufactured edge radius", "BEVEL")
        modifier.width = bevel
        modifier.segments = 1 if bevel < .012 else 2
        modifier.limit_method = "ANGLE"
        modifier.harden_normals = True
        normal = obj.modifiers.new("Area weighted panel normals", "WEIGHTED_NORMAL")
        normal.keep_sharp = True
    return obj


def section(name, rings, slot, bevel=.017, caps=True, smooth=False):
    count = len(rings[0])
    faces = []
    slots = []
    for j in range(len(rings)-1):
        for i in range(count):
            k = (i+1) % count
            faces.append((j*count+i, j*count+k, (j+1)*count+k, (j+1)*count+i))
            slots.append(slot(i, j) if callable(slot) else slot)
    if caps:
        faces.extend((tuple(reversed(range(count))), tuple(range((len(rings)-1)*count, len(rings)*count))))
        slots.extend((slot(0, 0) if callable(slot) else slot,) * 2)
    return mesh(name, [p for ring in rings for p in ring], faces, slots, bevel, smooth, closed=caps)


def polygon(name, outline, start, end, slot, axis=1, bevel=.016):
    points = []
    for d in (start, end):
        ring = []
        for p in outline:
            value = list(p)
            value.insert(axis, d)
            ring.append(tuple(value))
        points.append(ring)
    return section(name, points, slot, bevel)


def chamfered(w, h, c, x=0, z=0):
    return [(x+a, z+b) for a, b in [
        (-w/2+c,-h/2),(w/2-c,-h/2),(w/2,-h/2+c),(w/2,h/2-c),
        (w/2-c,h/2),(-w/2+c,h/2),(-w/2,h/2-c),(-w/2,-h/2+c)]]


def panel(name, x, z, y, w, h, depth, slot, c=.035, bevel=.012):
    return polygon(name, chamfered(w,h,min(c,w*.25,h*.25),x,z),y,y+depth,slot,bevel=bevel)


def graphic(name, points, slot):
    # Vertices run from bottom left to bottom right, top right, top left when read from outside.
    return mesh(name, points, [(0,1,2,3)], [slot], uv=[(0,0),(1,0),(1,1),(0,1)])


def tube(name, path, radius, slot, sides=3):
    data = bpy.data.curves.new(name,"CURVE")
    data.dimensions = "3D"
    data.bevel_depth = radius
    data.bevel_resolution = sides
    data.use_fill_caps = True
    spline = data.splines.new("POLY")
    spline.points.add(len(path)-1)
    for item, point in zip(spline.points,path):
        item.co = (*point, 1)
    data.materials.append(material(slot))
    obj = bpy.data.objects.new(name,data)
    bpy.context.collection.objects.link(obj)
    return obj


def radial(name, center, axis, rings, slot, segments=24, hollow=False):
    points=[(center[0]+(a if axis==0 else r*math.cos(t*TAU/segments)),
             center[1]+(a if axis==1 else r*math.cos(t*TAU/segments) if axis==0 else r*math.sin(t*TAU/segments)),
             center[2]+(a if axis==2 else r*math.sin(t*TAU/segments)))
            for a,r in rings for t in range(segments)]
    if not hollow:
        return section(name,[points[i:i+segments] for i in range(0,len(points),segments)],slot,0,smooth=True)
    faces=[]
    for row in range(len(rings)):
        current=row*segments
        following=(row+1)%len(rings)*segments
        for i in range(segments):
            j=(i+1)%segments
            faces.append((current+i,current+j,following+j,following+i))
    return mesh(name,points,faces,[slot]*len(faces),smooth=True,closed=True)


def wheel(center, side):
    radial("Molded shoulder and tread",center,0,[(-.17,.265),(-.169,.34),(-.139,.388),(-.092,.404),
             (.092,.404),(.139,.388),(.169,.34),(.17,.252),(.105,.235),(-.105,.235)],"Rubber",48,hollow=True)
    x,y,z = center
    for i in range(26):
        t = i*TAU/26
        path = [(x+a,y+(r*math.cos(t+q)),z+(r*math.sin(t+q)))
                for a,r,q in [(-.119,.395,-.034),(-.035,.404,.017),(.034,.404,-.017),(.119,.395,.034)]]
        tube("Chevron tread seam",path,.0048,"Deep",1)
    face = (x+side*.173,y,z)
    radial("Formed outer rim",face,0,[(-side*.085,.267),(side*.014,.259),(side*.029,.241),
            (side*.019,.221),(-side*.058,.220)],"Zinc",40,hollow=True)
    radial("Recessed wheel dish",(x+side*.100,y,z),0,[(0,.226),(side*.011,.217)],"Deep",36)
    for spoke in range(6):
        angle = spoke*TAU/6
        profile = [(y+r*math.cos(angle+t),z+r*math.sin(angle+t))
                   for r,t in [(.067,-.29),(.237,-.135),(.240,.09),(.088,.31)]]
        polygon("Six-spoke cast wheel",profile,face[0],face[0]+side*.024,"Zinc",axis=0,bevel=.008)
    radial("Hub and dust cap",face,0,[(side*.016,.082),(side*.048,.077),(side*.058,.052)],"Blue",24)
    # Recessed perforated brake rotor & crimson performance caliper visible behind spokes
    radial("Ventilated brake rotor",(x+side*.078,y,z),0,[(0,.185),(side*.014,.185)],"Zinc",28)
    panel("PubSec red brake caliper",x+side*.085,z+.09,y-.06,.038,.11,.085,"Red",.016,.005)
    for i in range(5):
        angle = i*TAU/5
        radial("Wheel lug",(face[0]+side*.041,y+.055*math.cos(angle),z+.055*math.sin(angle)),
               0,[(0,.012),(side*.013,.012)],"Zinc",6)


def van():
    hubs = (-1.29, 1.21)
    for side in (-1,1):
        for y in hubs:
            wheel((side*.805,y,.41),side)

    stations = [(-2.208,.784,.947),(-2.11,.876,.966),(-1.87,.926,1.009),(-1.45,.950,1.040),
                (-.86,.956,1.128),(.84,.956,1.148),(1.72,.945,1.147),(2.03,.907,1.113),(2.15,.792,1.048)]
    def envelope(y):
        for (a,wa,ha),(b,wb,hb) in zip(stations,stations[1:]):
            if y <= b:
                t=(y-a)/(b-a)
                return wa+(wb-wa)*t,ha+(hb-ha)*t
        return stations[-1][1:]
    shoulder=[]
    for y,w,h in stations:
        shoulder.append([(-w*.93,y,.863),(-w,y,.902),(-w*.99,y,h-.032),(-w*.92,y,h),
                         (-w*.40,y,h+.028),(w*.40,y,h+.028),(w*.92,y,h),(w*.99,y,h-.032),
                         (w,y,.902),(w*.93,y,.863)])
    section("Continuous pressed bonnet and sill shoulder",shoulder,"Chalk",.027)
    for side in (-1,1):
        samples=sorted(set([y for y,_,_ in stations]+
                      [round(h+dx,5) for h in hubs for dx in
                        (-.47,-.452,-.422,-.37,-.30,-.20,-.10,0,.10,.20,.30,.37,.422,.452,.47)]))
        panel_points=[]
        arch_curves=[[] for _ in hubs]
        for y in samples:
            w,_=envelope(y)
            arch_height=.333 if abs(y)<1.91 else .398
            for idx,h in enumerate(hubs):
                dx=abs(y-h)
                if dx<=.4701:
                    arch_height=.324+.521*math.sqrt(max(0,1-(dx/.474)**2))
                    arch_curves[idx].append((side*(w-.014),y,arch_height+.014))
            panel_points.extend([(side*(w-.044),y,arch_height),(side*(w*.995),y,.900),
                                 (side*(w-.107),y,arch_height-.009)])
        faces=[]; slots=[]
        for i in range(len(samples)-1):
            a=i*3
            faces.extend([(a,a+3,a+4,a+1),(a+2,a+5,a+3,a)])
            slots.extend(("Jade","Deep"))
        if side<0:
            faces=[f[::-1] for f in faces]
        mesh("Folded wheel-cut quarter and inner sill",panel_points,faces,slots,.008)
        for path in arch_curves:
            tube("Molded wheel arch lip",path,.025,"Deep")
        tube("Coachwork belt seal",[(side*.918,y,.916) for y in (-1.86,-.86,.86,1.82)],
             .013,"Deep",2)

        for yy in (-.91,.48,1.56):
            tube("Door panel split", [(side*.938,yy,z) for z in (.60,.79,.935,1.105)], .006,"Deep",1)
        for yy in (-.11,1.10):
            polygon("Recessed flush handle",chamfered(.19,.058,.019,yy,1.056),side*.875,side*.914,"Deep",0,.008)
        graphic("Painted fleet identification",
                [(side*.961,side*a+b,.635+c) for a,b,c in [(-.43,.03,0),(.43,.03,0),(.43,.03,.229),(-.43,.03,.229)]],
                "Fleet")
        tube("Mirror mount",[(side*.82,-.67,1.28),(side*.96,-.72,1.31),(side*1.006,-.73,1.41)],
             .034,"Deep")
        polygon("Folding mirror shell",chamfered(.22,.13,.036,-.71,1.46),side*.93,side*1.094,
                "Jade",0,.022)

    panel("Front lower apron between pressed wings",0,.625,-2.179,1.542,.447,.127,"Jade",.081)
    panel("Rear lower apron between pressed wings",0,.627,2.023,1.558,.445,.126,"Jade",.071)
    section("Pressed roof and passenger cell",
            [[(-wb,y,1.09),(-wt,y,top-.08),(-wt+.065,y,top),(wt-.065,y,top),(wt,y,top-.08),(wb,y,1.09)]
             for y,wb,wt,top in [(-1.33,.84,.81,1.13),(-.73,.87,.75,1.91),
                                 (-.58,.87,.76,2.013),(.94,.868,.757,2.026),
                                 (1.65,.85,.75,1.99),(1.99,.794,.68,1.72),(2.09,.77,.70,1.16)]],
            "Chalk",.030)
    # Loft glazing across a bowed central span. The UV v axis follows the swept glass,
    # and the long moulded edges follow the same surface as the glazing.
    def windscreen(x,z,offset=0):
        bow=.054*(1-(x/.78)**2)
        return (x,-1.33+(z-1.09)*.755-.036-bow+offset,z)

    for shrink,offset,slot in [(0,0,"Deep"),(.044,-.008,"VehicleGlass")]:
        rim=chamfered(1.507-shrink*2,.669-shrink*2,.10,0,1.48)
        # The long edges have intermediate vertices to preserve the windshield curvature.
        perimeter=[]
        for i,(x,z) in enumerate(rim):
            nx,nz=rim[(i+1)%len(rim)]
            edge_steps=5 if i in (0,4) else 1
            perimeter.extend(windscreen(x+(nx-x)*j/edge_steps,z+(nz-z)*j/edge_steps,offset)
                             for j in range(edge_steps))
        points=[windscreen(0,1.48,offset)]+perimeter
        faces=[(0,i+1,1+(i+1)%len(perimeter)) for i in range(len(perimeter))]
        mesh("Bowed safety glass "+slot,points,faces,[slot]*len(faces),smooth=True,
             uv=[((x+.77)/1.54,(z-1.12)/.72) for x,y,z in points])
    for ax in (-.58,.17):
        tube("Parked wiper arm",[windscreen(x,z,-.022) for x,z in
                               [(ax,1.170),(ax+.105,1.237),(ax+.355,1.248)]],.009,"Deep",2)
        tube("Parked wiper blade",[windscreen(x,1.244+(x-ax)*.020,-.028)
                                  for x in (ax+.102,ax+.282,ax+.454)],.010,"Deep",2)
    for side in (-1,1):
        for center,width in ((-.27,.86),(.63,.78),(1.40,.54)):
            for shrink, slot in ((0,"Deep"),(.037,"VehicleGlass")):
                shape=chamfered(width-shrink*2,.50-shrink*2,.08,center,1.544)
                verts=[(side*(.882-.151*(z-1.09)+shrink*.2 - max(y-1.49,0)*.16),y,z) for y,z in shape]
                mesh("Pressed-in quarter glazing "+slot,verts,[tuple(range(8) if side>0 else reversed(range(8)))],
                     [slot],uv=[((y-center)/width+.5,(z-1.30)/.49) for x,y,z in verts])
        tube("Roof freight track",[(side*.59,-.30,2.017),(side*.61,-.20,2.094),
              (side*.61,1.36,2.094),(side*.59,1.48,2.018)],.022,"Deep")
        panel("Lamp pocket",side*.631,.793,-2.186,.474,.25,.112,"Deep",.065)
        panel("Prismatic headlamp optic",side*.656,.806,-2.208,.365,.141,.031,"Lamp",.052)
        panel("Amber clearance lens",side*.813,.787,-2.184,.079,.164,.034,"Amber")
        panel("Recessed taillamp",side*.658,.804,2.102,.322,.22,.057,"Red",.061)
    panel("Recessed intake surround",0,.680,-2.204,1.12,.39,.18,"Deep",.09)
    for i in range(4):
        panel("Drawn radiator fin",0,.55+i*.084,-2.214,1.00-i*.023,.024,.025,"Zinc",.012,.004)
    section("Wrapped lower bumper and front valance",[
        [(-.89,-2.02,.413),(-.71,-2.24,.385),(.71,-2.24,.385),(.89,-2.02,.413)],
        [(-.923,-2.035,.486),(-.72,-2.255,.480),(.72,-2.255,.480),(.923,-2.035,.486)],
        [(-.855,-1.98,.585),(-.70,-2.185,.586),(.70,-2.185,.586),(.855,-1.98,.585)]],
        "Deep",.023)
    for slot,width,height,offset in (("Deep",1.293,.451,0),("VehicleGlass",1.198,.367,.011)):
        rim=chamfered(width,height,.076,0,1.487)
        screen=[(x,2.094-(z-1.16)*.182+.016*(1-(x/.72)**2)+offset,z) for x,z in rim]
        mesh("Recessed rear tailgate glass "+slot,screen,[tuple(reversed(range(8)))],[slot],
             uv=[((x+.65)/1.3,(z-1.24)/.49) for x,y,z in screen])
    panel("Inset tailgate latch",0,1.031,2.145,.327,.062,.031,"Deep",.025)
    panel("Rear registration bed",0,.739,2.162,.545,.123,.03,"Chalk",.027)
    graphic("Rear registry",[(.255,2.198,.686),(-.255,2.198,.686),(-.255,2.198,.792),(.255,2.198,.792)],"Fleet")
    panel("Ribbed rear step",0,.45,2.02,1.67,.18,.18,"Deep",.065)
    panel("Patrol identification mount",0,.44,-2.279,.48,.104,.034,"Chalk",.014)
    graphic("Nose registry", [(-.23,-2.283,.393),(.23,-2.283,.393),(.23,-2.283,.49),(-.23,-2.283,.49)],"Fleet")
    # ZZZ PubSec tactical van details: front skid plate, red tow hooks, DRL brow, rooftop rack + armored lightbar + gear case + rear ladder
    panel("Aluminum front skid guard",0,.375,-2.22,1.18,.08,.24,"Zinc",.03,.01)
    for side in (-1,1):
        tube("Front steel tow shackle",[(side*.49,-2.24,.40),(side*.49,-2.31,.40),(side*.49,-2.31,.44),(side*.49,-2.24,.44)],.016,"Red",2)
        panel("Dual projector headlamp ring",side*.656,.806,-2.216,.11,.10,.02,"Zinc",.02,.004)
        panel("Amber DRL light brow",side*.656,.865,-2.208,.34,.025,.025,"Amber",.008,.003)
        panel("Stepped rocker running board",side*.945,.345,-0.04,.13,.048,1.42,"Deep",.018,.005)
        for ay, az in ((-1.29, .86), (1.21, .86)):
            panel("Matte wheel flare trim",side*.955,az,ay,.045,.055,.44,"Deep",.02,.006)
        panel("Mirror indicator strip",side*1.03,1.46,-.79,.16,.024,.03,"Amber",.006,.002)
    # Full tubular tactical roof rack + armored lightbar + rooftop Pelican storage case + rear ladder
    for ry in (-.42, .45, 1.32):
        tube("Roof rack crossbar", [(-.59,ry,2.085),(.59,ry,2.085)], .018, "Deep", 2)
    panel("Armored tactical lightbar housing",0,2.105,-.24,1.06,.085,.24,"Deep",.035,.012)
    for lx in (-.36, .36):
        panel("Lightbar amber flasher",lx,2.108,-.35,.26,.065,.03,"Amber",.012,.004)
    panel("Lightbar center takedown lamp",0,2.108,-.35,.32,.065,.03,"Lamp",.012,.004)
    panel("Rooftop equipment case",.24,2.145,.86,.56,.14,.92,"Jade",.045,.015)
    for rz in (.86, 1.34):
        panel("Equipment case latch",-.05,2.145,rz,.03,.07,.05,"Gold",.01,.003)
    for lx in (-.52, -.18):
        tube("Rear access ladder rail",[(lx,2.14,.62),(lx,2.18,1.98)],.016,"Zinc",2)
    for rung in range(5):
        rz = .76 + rung * .27
        ry = 2.15 + (rz - .62) * .03
        tube("Rear access ladder rung",[(-.52,ry,rz),(-.18,ry,rz)],.012,"Zinc",2)


def corrugation(length, count):
    bottom = -length/2
    for i in range(count):
        for t,d in [(0,0),(.16,0),(.31,1),(.71,1),(.86,0)]:
            yield bottom + (i+t) * length/count, d
    yield length/2, 0


def container():
    for side in (-1,1):
        shape=[(z,side*(1.176-.093*d)) for z,d in corrugation(5.08,16)]
        vertices=[(x,y,z) for y,x in shape for z in (.245,2.313)]
        faces=[(i*2,i*2+1,i*2+3,i*2+2) for i in range(len(shape)-1)]
        if side > 0:
            faces=[f[::-1] for f in faces]
        mesh("Continuous pressed side ribs",vertices,faces,["Blue"]*len(faces),.01)
        for z in (.158,2.353):
            outline=[(side*1.068,z-.080),(side*1.215,z-.079),(side*1.216,z+.077),
                     (side*1.165,z+.119),(side*1.067,z+.082)]
            polygon("Roll formed longitudinal rail",outline,-2.604,2.604,"Jade",bevel=.014)
        for y in (-2.56,2.56):
            panel("Flanged corner upright",side*1.128,1.26,y-.082,.157,2.39,.176,"Jade",.046)
            for z in (.15,2.386):
                panel("ISO cast corner block",side*1.126,z,y-.106,.209,.254,.208,"Zinc",.038)
                panel("Corner twist-lock pocket",side*1.125,z,y-.112,.109,.117,.009,"Deep",.034,.004)
        center_y,z = (-1.36,1.74) if side < 0 else (1.2,1.74)
        polygon("Riveted enamel registry backing",chamfered(1.78,.59,.045,center_y,z),
                side*1.175,side*1.206,"Deep",0,.013)
        graphic("Side freight registry",[(side*1.211,center_y+side*a,z+b)
                for a,b in [(-.86,-.27),(.86,-.27),(.86,.27),(-.86,.27)]],"Freight")

    panel("Inset container back",0,1.28,2.488,2.23,2.22,.055,"Blue",.055)
    roof=[(x,.025*d+2.416) for x,d in corrugation(2.30,10)]
    top=[(x,y,z) for x,z in roof for y in (-2.57,2.57)]
    faces=[(i*2,i*2+2,i*2+3,i*2+1) for i in range(len(roof)-1)]
    mesh("Draining corrugated roof skin",top,faces,["Jade"]*len(faces),.006)
    for side in (-1,1):
        panel("Door grommet",side*.564,1.255,-2.568,1.123,2.22,.067,"Deep",.055)
        for idx in range(3):
            panel("Pressed end-door leaf",side*.564,.495+.758*idx,-2.60,1.069,.716,.053,"Blue",.058)
        for r in (.36,.755):
            x=side*r
            radial("Lock bolt shaft",(x,-2.643,0),2,[(.197,.016),(.26,.028),(2.21,.028),(2.335,.016)],
                   "Zinc",16)
            for z in (.287,1.24,2.247):
                panel("Cast lock keeper",x,z,-2.665,.124,.102,.063,"Jade",.021)
            tube("Folded cam handle",[(x,-2.665,.933),(x,-2.699,.935),(x+side*.208,-2.698,.916)],
                 .019,"Zinc",2)
        for z in (.5,1.38,2.00):
            panel("Pinned service hinge",side*1.007,z,-2.647,.205,.119,.082,"Zinc",.024)
        # Side upper ventilation louver box & lower forklift pocket sills
        panel("Container side breather grille",side*1.19,2.04,1.92,.04,.16,.28,"Zinc",.015,.004)
        for fp in (-.95, .95):
            panel("Container forklift pocket trim",side*1.16,.13,fp,.06,.11,.34,"Deep",.02,.004)
    graphic("Door inspection registry",[(.13,-2.66,1.45),(.96,-2.66,1.45),(.96,-2.66,1.78),(.13,-2.66,1.78)],"Freight")


def barrier():
    profile=[(-.31,0),(.31,0),(.31,.19),(.232,.359),(.134,.765),(.122,.97),
             (-.122,.97),(-.134,.765),(-.232,.359),(-.31,.19)]
    section("Precast anti-ram shell with eased corners",
            [[(x,y*s,z) for y,z in profile] for x,s in [(-.997,.90),(-.94,1),(.94,1),(.997,.9)]],
            "Cast",.031)
    # Demountable crash rail follows the sloped shell, with a returned lip and recessed reflectors.
    rail=[(-.283,.37),(-.326,.41),(-.314,.59),(-.252,.67),(-.203,.66),(-.238,.41)]
    section("Pressed crash rail", [[(x,y,z) for y,z in rail] for x in (-.95,-.88,.88,.95)],"Jade",.022)
    for x in (-.74,.74):
        panel("Buffer strike shoe",x,.48,-.341,.26,.30,.083,"Deep",.075)
        panel("Flush amber reflector",x,.51,-.348,.179,.061,.032,"Amber",.018)
    graphic("Fleet safety stripe",[(a,-.157+(b-.76)*.085,b) for a,b in
            [(-.84,.76),(.84,.76),(.84,.92),(-.84,.92)]],"Caution")
    for x in (-.54,.54):
        tube("Inset hoist loop",[(x-.112,0,.955),(x-.103,0,1.011),(x-.055,0,1.047),
             (x+.054,0,1.047),(x+.103,0,1.011),(x+.111,0,.956)],.015,"Deep",2)


def timber_awning():
    profile=[(-.07,2.92),(-.15,2.93),(-.38,2.86),(-.75,2.73),(-1.04,2.64),(-1.12,2.65),
             (-1.14,2.73),(-1.09,2.77),(-.76,2.85),(-.33,2.99),(-.06,3.06)]
    section("Swept standing seam market canopy",
            [[(x,y,z) for y,z in profile] for x in (-5.07,-5,4.99,5.08)],"Jade",.022)
    for x in (-4.89,-3.78,-2.66,-1.56,-.45,.68,1.79,2.91,4.02,4.90):
        tube("Canopy seam",[(x,y,z+.009) for y,z in profile[7:]],.014,"Zinc",1)
    for x in (-4.5,-1.62,1.62,4.47):
        tube("Curved cantilever bracket",[(x,-.095,3.14),(x,-.18,3.07),(x,-.34,2.93),
             (x,-.55,2.855),(x,-1.02,2.73)],.031,"Deep",2)


def wall(name, xs, zs, windows, map_pos, slot, facing=1, counter_bays=()):
    verts=[]; faces=[]; slots=[]
    def quad(coords, surface):
        n=len(verts)
        verts.extend(map_pos(*p) for p in coords)
        faces.append((n,n+1,n+2,n+3) if facing==1 else (n+3,n+2,n+1,n))
        slots.append(surface)

    for a,b in zip(xs,xs[1:]):
        for low,high in zip(zs,zs[1:]):
            if (a,b,low,high) not in windows:
                quad([(a,low,0),(b,low,0),(b,high,0),(a,high,0)],slot(low))
                continue
            quad([(a,low,0),(a,low,.19),(a,high,.19),(a,high,0)],"Chalk")
            quad([(b,low,.19),(b,low,0),(b,high,0),(b,high,.19)],"Chalk")
            quad([(a,low,0),(b,low,0),(b,low,.19),(a,low,.19)],"Chalk")
            quad([(a,high,.19),(b,high,.19),(b,high,0),(a,high,0)],"Chalk")
            if (a,b,low,high) in counter_bays:
                for coords in ([(a,low,.19),(a,low,1.13),(a,high,1.13),(a,high,.19)],
                               [(b,low,1.13),(b,low,.19),(b,high,.19),(b,high,1.13)],
                               [(a,high,.19),(a,high,1.13),(b,high,1.13),(b,high,.19)]):
                    quad(coords,"Deep")
                quad([(a,low,1.13),(b,low,1.13),(b,high,1.13),(a,high,1.13)],"Jade")
                continue
            quad([(a,low,.2),(b,low,.2),(b,high,.2),(a,high,.2)],"Deep")
            margin=.094
            quad([(a+margin,low+margin,.186),(b-margin,low+margin,.186),
                  (b-margin,high-margin,.186),(a+margin,high-margin,.186)],"Room")
            mid=(a+b)/2
            quad([(mid-.026,low,.171),(mid+.026,low,.171),(mid+.026,high,.171),(mid-.026,high,.171)],"Zinc")
            rail=low+(high-low)*.72
            quad([(a,rail-.027,.17),(b,rail-.027,.17),(b,rail+.027,.17),(a,rail+.027,.17)],"Zinc")
    obj = mesh(name,verts,faces,slots)
    # A window spans exactly one interior, independent of the masonry's tiling scale.
    corners = ((0,0),(1,0),(1,1),(0,1))
    uvs = obj.data.uv_layers.active.data
    for face, surface in zip(obj.data.polygons, slots):
        if surface == "Room":
            for loop in face.loop_indices:
                uvs[loop].uv = corners[obj.data.loops[loop].vertex_index % 4]
    return obj


def office():
    xs=(-5.25,-4.77,-3.92,-3.07,-2.84,-1.04,-.78,.79,1.04,3.13,3.45,4.69,5.25)
    zs=(0,.32,2.56,3.17,3.69,4.15,5.43,5.73,6.96,7.30)
    bays=[(-4.77,-3.92),(-3.92,-3.07),(-2.84,-1.04),(-.78,.79),(1.04,3.13),(3.45,4.69)]
    open_intervals={(a,b,c,d) for a,b in bays for c,d in [(4.15,5.43),(5.73,6.96)]}
    open_intervals|={(a,b,.32,2.56) for a,b in bays if a != 3.45}
    wall("Continuous street frontage with deep reveals",xs,zs,open_intervals,
         lambda x,z,d:(x,d-.12,z),lambda z:"Brick" if z < 3.17 else "Ceramic",
         counter_bays={(a,b,.32,2.56) for a,b in bays if -3 < a < 2})
    # Open lunch counter with a rolled sill, tiled back wall and recessed pass shelves.
    for a,b in ((-2.84,-1.04),(-.78,.79),(1.04,3.13)):
        cx=(a+b)*.5
        panel("Tiled counter plinth",cx,.68,.005,b-a, .75,.94,"Ceramic",.018)
        section("Formed stainless counter lip",[[(x,y,z) for y,z in
                ((-.26,.98),(-.30,1.03),(-.27,1.09),(.89,1.09),(.89,.98))]
                for x in (a,b)],"Zinc",.013)
        panel("Pass shelf",cx,1.80,.33,b-a-.06,.075,.63,"Gold",.012)
        for offset in (-.26,.24):
            for stack in range(3 if offset<0 else 2):
                radial("Stacked glazed service bowl",(cx+offset,.24,1.09+stack*.052),2,
                       [(0,.101),(.027,.118),(.067,.152),(.078,.153),(.082,.142),(.049,.115)],"Chalk",24)
        for z in (1.41,1.93):
            panel("Warm tile joint",cx,z,1.001,b-a,.014,.013,"Zinc",.002,.002)
    zx=4.81
    for z in (3.81,4.91):
        tube("Sign projecting bracket",[(zx,.09,z),(zx,-.85,z)],.048,"Deep",2)
    polygon("Double-sided porcelain blade",chamfered(1.04,1.51,.12,-.95,4.31),zx-.09,zx+.09,
            "Jade",axis=0,bevel=.025)
    for sign in (-1,1):
        x=zx+sign*.094
        left,right=(-1.43,-.47) if sign>0 else (-.47,-1.43)
        graphic("Lunch bell emblem",[(x,left,3.62),(x,right,3.62),(x,right,5.0),(x,left,5.0)],"Lunch")
    for side in (-1,1):
        depths=(-.12,1.06,2.55,2.88,4.41,5.32,6.96,8.18,9.38)
        side_open={(a,b,c,d) for a,b in [(1.06,2.55),(2.88,4.41),(5.32,6.96)]
                   for c,d in [(4.15,5.43),(5.73,6.96)]}
        wall("Lightwell side elevation",depths,zs,side_open,
             lambda y,z,d:(side*(5.25-d),y,z),lambda z:"Brick" if z<3.17 else "Ceramic",side)
        tube("Rainwater leader with swan neck", [(side*4.94,-.203,z) for z in (.25,6.69)]
             +[(side*4.94,-.23,6.90),(side*4.94,-.30,7.10),(side*4.94,-.21,7.22)],
             .054,"Blue")
    panel("Canvas and enamel shop fascia",0,3.28,-.21,10.43,.45,.123,"Deep",.047)
    graphic("Lantern House sign enamel",
            [(-4.12,-.255,3.07),(4.12,-.255,3.07),(4.12,-.255,3.495),(-4.12,-.255,3.495)],"Shop")
    panel("Fluted service door",4.06,1.33,-.184,1.30,2.34,.123,"Blue",.09)
    for i in range(9):
        panel("Stamped horizontal door seam",4.06,.54+i*.192,-.199,1.17,.019,.025,"Deep",.005,.002)
    for x in (-3.78, .32, 4.11):
        for i in range(5):
            panel("Recessed office venetian shade",x,5.256-i*.091,.068,.705,.046,.032,"Chalk",.012,.004)
    timber_awning()
    panel("Public ferry timetable cabinet",3.23,1.47,-.265,.65,1.04,.18,"Jade",.04)
    graphic("Printed ferry timetable",[(2.93,-.279,.993),(3.53,-.279,.993),(3.53,-.279,1.94),
                                       (2.93,-.279,1.94)],"Poster")
    panel("Ferry exhibition poster board",0,1.71,9.39,2.33,1.60,.11,"Blue",.065)
    graphic("Laminated ferry print",[(1.11,9.512,.954),(-1.11,9.512,.954),(-1.11,9.512,2.46),
                                    (1.11,9.512,2.46)],"Poster")
    panel("Rear service wall",0,3.67,9.34,10.48,7.32,.045,"Ceramic",.05)
    # A compact 1930s industrial roof with a stepped clerestory and a folded coping.
    section("Four corner coping and building roof",[
        [(-5.24,-.12,7.067),(5.24,-.12,7.067),(5.24,9.38,7.067),(-5.24,9.38,7.067)],
        [(-5.39,-.28,7.233),(5.39,-.28,7.233),(5.39,9.48,7.233),(-5.39,9.48,7.233)],
        [(-5.39,-.28,7.334),(5.39,-.28,7.334),(5.39,9.48,7.334),(-5.39,9.48,7.334)],
        [(-5.20,-.06,7.415),(5.20,-.06,7.415),(5.20,9.30,7.415),(-5.20,9.30,7.415)]],"Chalk",.022)
    # North-facing rooflights and a projecting, curved dispatch bay break the flat street wall.
    for y in (1.38, 4.10):
        roof = [(y,7.34),(y+.13,8.94),(y+.32,9.06),(y+2.65,7.64),(y+2.68,7.36)]
        section("Folded northlight roof", [[(x,d,z) for d,z in roof] for x in (-4.77,3.13)],
                lambda i,j: "Blue" if i != 0 else "Deep", .026)
        for x in (-3.78,-1.86,.06,1.98):
            panel("Northlight wired glass",x,8.15,y+.025,1.76,1.07,.085,"Glass",.042)
    angles = [math.pi * k/24 for k in range(25)]
    def bow(z, radius):
        return [(1.80+3.05*math.cos(a),-.11-radius*math.sin(a),z) for a in angles]
    section("Rolled underside of dispatch bay",[bow(3.62,.77),bow(3.76,1.08),bow(3.89,1.03)],"Jade",.019)
    section("Bow window strip",[bow(3.89,.99),bow(5.34,.99)],"Glass",.012)
    section("Cream ceramic coping",[bow(5.34,1.07),bow(5.48,1.12),bow(5.57,1.01)],"Chalk",.022)
    for a in angles[1::3]:
        x=1.80+3.05*math.cos(a)
        y=-.11-1.01*math.sin(a)
        tube("Curved bay glazing bar",[(x,y,3.89),(x,y,5.37)],.031,"Zinc",2)
    tube("Continuous glazing transom",bow(4.96,1.01),.027,"Deep",2)
    # Passenger clock sits proud of the facade and can be read from the pavement.
    x,y,z=-3.63,-.48,5.72
    radial("Clock bezel",(x,y,z),1,[(.30,.72),(.16,.87),(-.10,.85),(-.14,.77)],"Jade",48)
    radial("Porcelain dial",(x,y,z),1,[(-.14,.745),(-.155,.742)],"Chalk",48)
    for k in range(12):
        a=TAU*k/12
        tube("Inlaid hour index",[(x+math.sin(a)*r,y-.172,z+math.cos(a)*r) for r in (.58,.68)],.018,"Deep",2)
    for label,a in (("12",0),("3",math.pi/2),("6",math.pi),("9",math.pi*1.5)):
        face=bpy.data.curves.new("Clock enamel numeral","FONT")
        face.body=label
        face.align_x=face.align_y="CENTER"
        face.size=.19
        face.extrude=.003
        face.materials.append(material("Deep"))
        numeral=bpy.data.objects.new("Porcelain dial numeral",face)
        bpy.context.collection.objects.link(numeral)
        numeral.location=(x+math.sin(a)*.49,y-.175,z+math.cos(a)*.49)
        numeral.rotation_euler.x=math.pi/2
    for a,length,width in ((.84,.54,.029),(-1.00,.37,.042)):
        tube("Enamel dial hand",[(x,y-.205,z),(x+math.sin(a)*length,y-.205,z+math.cos(a)*length)],width,"Deep",2)
    for x in (3.33,4.05):
        radial("Rolled zinc service exhaust",(x,4.28,0),2,
               [(7.414,.18),(7.54,.18),(7.59,.116),(8.03,.116),(8.055,.187),(8.15,.187)],
               "Zinc",24)
    # ZZZ Sixth Street rooftop safety railings, dual-fan HVAC chillers, header water tank & wall AC condensers
    for edge_z in (-.16, 9.25):
        tube("Roof perimeter guard rail",[(-5.25,edge_z,8.02),(5.25,edge_z,8.02)],.024,"Zinc",2)
        tube("Roof mid rail",[(-5.25,edge_z,7.68),(5.25,edge_z,7.68)],.018,"Zinc",2)
    for rx in (-5.1, -2.5, 0.0, 2.5, 5.1):
        tube("Roof guard post",[(rx,-.16,7.32),(rx,-.16,8.06)],.024,"Zinc",2)
        tube("Roof guard post rear",[(rx,9.25,7.32),(rx,9.25,8.06)],.024,"Zinc",2)
    panel("Rooftop HVAC chiller cabinet",2.2,7.85,6.8,1.95,.92,1.15,"Zinc",.05,.012)
    for fx in (1.72, 2.68):
        radial("HVAC condenser fan shroud",(fx,6.8,0),2,[(8.31,.29),(8.42,.29)],"Deep",18)
    radial("Elevated steel water tank",(-3.8,7.4,0),2,[(7.85,.62),(9.15,.62),(9.35,.48)],"Zinc",20)
    for lx in (-4.25, -3.35):
        tube("Water tank leg",[(lx,7.0,7.30),(lx,7.0,7.90)],.045,"Deep",2)
    # Second-floor exterior AC condenser units on facade between windows
    for ax in (-1.92, 3.30):
        panel("Wall AC condenser unit",ax,4.42,-.34,.74,.50,.32,"Chalk",.032,.008)
        panel("Wall AC fan recess",ax-.08,4.42,-.505,.38,.36,.02,"Deep",.16,.004)
        tube("AC refrigerant pipe",[(ax+.26,-.24,4.42),(ax+.26,-.16,3.60)],.020,"Zinc",2)


def steel_beam(name, start, end, width, depth, slot):
    axis=Vector(end)-Vector(start)
    along=axis.normalized()
    f=Vector((0,1,0))
    side=along.cross(f).normalized()
    w=width*.5; t=width*.19; d=depth*.5
    contour=[(-w,-d),(w,-d),(w,-d+t),(t,-d+t),(t,d-t),(w,d-t),(w,d),(-w,d),
             (-w,d-t),(-t,d-t),(-t,-d+t),(-w,-d+t)]
    return section(name,[[tuple(Vector(p)+side*x+f*y) for x,y in contour]
                         for p in (start,end)],slot,.013)


def portal():
    for side in (-1,1):
        x=side*5.85
        section("Cast chamfered impact plinth",
                [[(x+a,y+b,z) for a,b in chamfered(w,d,.09)] for w,d,z,y in
                 [(.94,1.04,0,0),(.94,1.04,.51,0),(.77,.92,.73,0)]],"Cast",.027)
        steel_beam("Welded H-section pier",(x,0,.64),(x,0,5.76),.638,.703,"Blue")
        steel_beam("Flanged diagonal knee",(x,.02,4.02),(x-side*1.53,.02,5.625),.282,.408,"Blue")
        panel("Pressed cap header connection",x,5.48,-.394,.78,.64,.103,"Zinc",.089)
        panel("Enamel equipment carrier",x,2.4,-.399,.55,1.09,.11,"Gold",.064)
        for xoff in (-.23,.23):
            for h in (5.27,5.69):
                radial("Gusset bolt",(x+xoff,-.408,h),1,[(0,.042),(-.039,.038)],"Deep",8)
        path=[(x+side*.272,-.14,z) for z in (.75,1.94,3.21,4.43,5.41)]
        tube("Inspection wiring conduit",path,.023,"Zinc",2)
        # Heavy bolted triangular steel gusset splice plate at beam-column knee
        polygon("Bolted knee gusset plate",[(x-side*.28,5.10),(x-side*.28,5.68),(x-side*.98,5.68)],-.26,.26,"Zinc",bevel=.012)
        graphic("Column safety stripe",[(x+a,-.412,1.68+b) for a,b in
                [(-.235,-.11),(.235,-.11),(.235,.11),(-.235,.11)]],"Caution")
    # Two variable-depth chords carry the inspection trolley across the road.
    stations=(-6.26,-4.65,-3.10,-1.55,0,1.55,3.10,4.65,6.26)
    def crown(x): return 5.97 + .93*(1-(x/6.26)**2)
    for y in (-.30,.36):
        steel_beam("Trolley runway",(-6.26,y,5.53),(6.26,y,5.53),.20,.29,"Blue")
        for i,(x,nx) in enumerate(zip(stations,stations[1:])):
            steel_beam("Curved top chord",(x,y,crown(x)),(nx,y,crown(nx)),.20,.20,"Jade")
            za,zb=(5.55,crown(nx)) if i%2==0 else (crown(x),5.55)
            steel_beam("Laced inspection truss",(x,y,za),(nx,y,zb),.115,.14,"Blue")
    for x in stations[1::2]:
        steel_beam("Top cross tie",(x,-.36,crown(x)),(x,.42,crown(x)),.14,.14,"Zinc")
    for x in (2.68,3.37):
        radial("Bridge trolley sheave",(x,-.39,5.57),1,[(0,.18),(-.12,.18),(-.14,.14)],"Deep",20)
    panel("Service hoist casing",3.02,5.21,-.48,1.06,.55,.69,"Gold",.105)
    tube("Stowed loop of hoist cable",[(2.95,-.08,4.98),(2.95,-.08,4.64),
         (3.01,-.08,4.58),(3.08,-.08,4.65),(3.08,-.08,4.98)],.035,"Deep",2)
    panel("Fitted wayfinding plate",-.75,4.88,-.51,5.78,.98,.19,"Deep",.10)
    graphic("Pier 04 directory enamel",[(-3.548,-.523,4.421),(2.05,-.523,4.421),
                                       (2.05,-.523,5.34),(-3.548,-.523,5.34)],"Sign")


def shed_bent(include_identity=True):
    for side in (-1,1):
        x=side*5.46
        section("Splayed impact pad and anchor plate",[
            [(x+a,b,z) for a,b in chamfered(w,d,.092)]
            for w,d,z in [(.85,.82,0),(.85,.82,.23),(.68,.70,.68)]],"Cast",.023)
        steel_beam("Orange H-section roof column",(x,0,.665),(x,0,6.22),.325,.47,"Red")
        steel_beam("Deep tapered knee and truss heel",(x,0,4.68),(x-side*1.28,0,6.08),.235,.36,"Red")
        for y in (-.242,.192):
            polygon("Tapered bolted web stiffener",
                    [(x-side*.10,4.97),(x+side*.226,5.02),(x+side*.210,6.16),(x-side*.94,6.11)],
                    y,y+.038,"Red",bevel=.026)
        for z in (5.01,5.61,5.99):
            radial("Recessed cleat fastener",(x,-.251,z),1,[(0,.036),(-.027,.028)],"Zinc",8)
        script_side=side*4.25
        tube("Overhead service conduit",[(x,.307,1.05),(x,.307,5.84),(x*.96,.30,6.09),
             (script_side,.30,6.09)],.029,"Gold",2)
    steel_beam("Receiver channel under open bay",(-5.76,0,5.99),(5.76,0,5.99),.22,.34,"Blue")
    upper=[(-5.55,0,6.25),(-3.70,0,6.50),(-1.87,0,6.68),(0,0,6.77),
           (1.87,0,6.68),(3.70,0,6.50),(5.55,0,6.25)]
    for a,b in zip(upper,upper[1:]):
        steel_beam("Segmented rolled truss web",a,b,.19,.29,"Blue")
    for i,p in enumerate(upper[1:-1]):
        x=p[0]
        steel_beam("Sway brace", (x+(-.84 if i%2==0 else .84),0,6.03),p,.091,.18,"Zinc")
    if include_identity:
        panel("Offset intake lane blade",-2.43,5.50,-.28,2.38,.64,.135,"Blue",.057)
        graphic("Shed intake lane enamel",[(-3.568,-.294,5.216),(-1.296,-.294,5.216),
                                          (-1.296,-.294,5.782),(-3.568,-.294,5.782)],"Intake")


def kiosk():
    outer=chamfered(1.075,1.98,.107,0,1.01)
    inner=chamfered(.890,1.70,.096,0,1.07)
    section("Formed continuous cabinet shell",
            [[(x,y,z) for x,z in ring] for y,ring in
             [(.35,chamfered(1.04,1.94,.09,0,1.01)),(-.257,outer),(-.354,outer),
              (-.369,inner),(-.286,inner),(.285,inner)]],
            lambda i,j:"Jade" if j<3 else "Deep",.022,caps=False)
    panel("Display rear and rack retainer",0,1.06,.204,.93,1.79,.136,"Deep",.08)
    panel("Molded display bulkhead",0,.42,-.314,.912,.64,.05,"Chalk",.071)
    panel("Dispense slot",-.10,.39,-.327,.55,.21,.021,"Deep",.061)
    panel("Hinged delivery flap",-.10,.368,-.341,.47,.11,.033,"Zinc",.035)
    panel("Card scanner mount",.342,.48,-.346,.135,.207,.032,"Blue",.032)
    panel("Amber purchase indicator",.342,.498,-.379,.077,.043,.011,"Gold",.012,.006)
    panel("Store glass perimeter",0,1.85,-.331,.923,.26,.052,"Blue",.07)
    graphic("Day Shift Soda marquee",[(-.402,-.336,1.748),(.402,-.336,1.748),(.402,-.336,1.953),
                                       (-.402,-.336,1.953)],"Soda")
    for j,z in enumerate((.79,1.10,1.40)):
        panel("Folded product shelf",0,z,-.292,.884,.060,.49,"Zinc",.018)
        for i in range(5):
            x=-.320+i*.155
            section("Faceted beverage label",[
                [(x+a,y+b,z+h) for a,b in chamfered(.101,.119,.022,0,.018)]
                for y,h in [(0,.03),(0,.055),(0,.205),(0,.232)]],
                ("Gold","Jade","Red","Blue","Chalk")[(i+j*2)%5],.006)
            tube("Printed shelf-edge index",[(x-.04,-.330,z-.009),(x+.04,-.330,z-.009)],.007,"Deep",1)


def drain():
    # Slots are actual open gaps between a pressed perimeter and the grating.
    for x in (-.175,.175):
        panel("Cast drain perimeter",x,0,-.285,.045,.024,.57,"Deep",.012,.004)
    for y in (-.271,.251):
        panel("Cast drain end",0,0,y,.346,.024,.026,"Deep",.008,.004)
    for y in (-.226,-.152,-.078,0,.078,.152,.226):
        panel("Pressed slotted grating crossbar",0,.004,y,.344,.018,.026,"Zinc",.008,.004)


def bake_ambient(mesh):
    """Pack short-range self-occlusion into COLOR_0 for the shared Unity surface."""
    vertices=[vertex.co.copy() for vertex in mesh.vertices]
    bvh=BVHTree.FromPolygons(vertices,[p.vertices[:] for p in mesh.polygons],all_triangles=True)
    extent=max(max(p[i] for p in vertices)-min(p[i] for p in vertices) for i in range(3))
    reach=min(.43,max(.07,extent*.092))
    layer=mesh.color_attributes.new(name="Baked Ambient",type="FLOAT_COLOR",domain="POINT")
    mesh.color_attributes.active_color=layer
    for vertex,item in zip(mesh.vertices,layer.data):
        n=vertex.normal.normalized()
        if n.length_squared == 0:
            item.color=(1,1,1,1)
            continue
        t=n.cross(Vector((0,0,1) if abs(n.z)<.94 else (0,1,0))).normalized()
        b=n.cross(t)
        occlusion=0.0
        for sample in range(12):
            r=math.sqrt((sample+.5)/12)
            a=sample*2.3999632297
            ray=t*(r*math.cos(a))+b*(r*math.sin(a))+n*math.sqrt(1-r*r)
            _,_,_,distance=bvh.ray_cast(vertex.co+n*.005,ray,reach)
            if distance is not None and distance>.001:
                occlusion+=1.0-distance/reach
        intensity=1.0-.54*min(1.0,occlusion/8.0)
        item.color=(intensity,intensity,intensity,1.0)


def export(name, builder):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    builder()
    # Merge UV-authored pieces after baking modifiers. Each surface slot stays a separate submesh.
    objects = list(bpy.context.scene.objects)
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.convert(target="MESH")
    bpy.ops.object.join()
    obj=bpy.context.object
    obj.name=name
    obj.data.name=name
    tris = obj.modifiers.new("Runtime triangulation", "TRIANGULATE")
    bpy.ops.object.modifier_apply(modifier=tris.name)
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    bake_ambient(obj.data)
    bpy.ops.export_scene.gltf(filepath=str(OUT/f"{name}.glb"),export_format="GLB",
                             export_tangents=True,export_apply=True,export_vertex_color="ACTIVE")
    print(name, len(obj.data.vertices), len(obj.data.polygons))


if __name__=="__main__":
    for name,builder in [("Tern Patrol Van",van),("Pier Freight Container",container),
                         ("Precast Inspection Barrier",barrier),("Lantern House",office),
                         ("Pier Survey Gantry",portal),("Loading Shed Bent",shed_bent),("Day Shift Vending",kiosk),("Foundry Drain",drain)]:
        export(name,builder)
