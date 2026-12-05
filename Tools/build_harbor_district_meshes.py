"""Original full-district environment meshes built by the same Blender export pipeline."""
from functools import partial
import math
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))

from build_pier04_meshes import (
    chamfered, export, graphic, mesh, panel, polygon, radial, shed_bent,
    section, steel_beam, tube, wall,
)


def slab(name, z, width, near, far, edge, slot, thickness=.18):
    d=far-near
    return polygon(name,chamfered(width,d,edge,0,(far+near)*.5),z,z+thickness,slot,axis=2,bevel=.032)


def borough(kind):
    """14 by 9 m front-origin blocks. True window and shutter reveals continue onto both returns."""
    w,h,depth=14.,11.4,9.
    market=kind=="market"
    signal=kind=="signal"
    skin="Brick" if market else "Ceramic"
    accent="Red" if market else "Jade" if not signal else "Blue"
    roof="Jade" if market else "Blue"
    facade=[-7,-6.67,-4.68,-4.40,-2.31,-2.03,.28,.58,2.52,2.8,4.81,5.09,6.68,7]
    openings=[(facade[i],facade[i+1]) for i in range(1,len(facade)-1,2)]
    levels=[0,.29,2.95,3.42,4.20,6.00,6.54,8.30,8.92,10.70,11.4]
    floors=[(4.2,6),(6.54,8.3),(8.92,10.7)]
    if market:
        openings_ground=openings[:-1]
    elif signal:
        openings_ground=openings[1:4]
    else:
        openings_ground=openings[1:]
    front_open={(a,b,c,d) for a,b in openings for c,d in floors if not signal or a != 5.09}
    front_open|={(a,b,.29,2.95) for a,b in openings_ground}
    wall("Recessed tessellated street wall",facade,levels,front_open,
         lambda x,z,t:(x,.15+t,z),lambda z:accent if z<3.42 and market else skin)
    for side in (-1,1):
        run=(.15,.91,2.39,2.99,4.79,5.38,7.09,7.71,8.51,depth)
        slots={(a,b,c,d) for a,b in ((.91,2.39),(2.99,4.79),(5.38,7.09))
               for c,d in floors if (signal or a != .91 or c != 8.92)}
        wall("Return wall with inset utility panes",run,levels,slots,
             lambda y,z,t:(side*(w*.5-t),y,z),lambda z:"Cast" if z<.29 else skin,side)
        tube("Downpipe and offset water trap",[(side*6.62,.056,.15),(side*6.62,.056,2.77),
            (side*6.62,.013,2.96),(side*6.62,.013,10.92),(side*6.62,.34,11.29)],.057,"Zinc")
        for yy in (2.01,6.78):
            fin_x=side*7.025
            for i in range(4):
                polygon("Utility wall louvre",chamfered(.87,.10,.025,yy,3.46+i*.17),
                        fin_x,fin_x+side*.065,"Zinc",axis=0,bevel=.014)
    panel("Closed rear elevation",0,h*.5,depth-.10,13.99,h,.105,skin,.029)
    slab("Continuous curb and sill course",.108,14.06,-.18,8.98,.19,"Cast",.19)
    slab("Folded head course",3.103,14.16,-.22,depth+.02,.23,accent,.30)
    slab("Cornice and raised roof edge",11.19,14.32,-.10,9.14,.27,"Chalk",.41)

    # Inspection galleries project from one bank of windows. Their decks and
    # folded brackets cast readable shadows over the ground-floor frontage.
    cx = -2.36 if signal else 2.62 if market else -.74
    span = 5.62 if signal else 4.72
    deck = 6.47 if market else 4.09
    section("Galvanized gallery deck", [
        [(cx+x,-1.02,deck-.14),(cx+x,.16,deck-.14),
         (cx+x,.16,deck),(cx+x,-.94,deck),(cx+x,-1.02,deck-.045)]
        for x in (-span*.5,span*.5)],"Zinc",.017)
    for x in (cx-span*.49,cx,cx+span*.49):
        steel_beam("Raked gallery bracket",(x,.10,deck-.86),(x,-.91,deck-.15),.115,.14,accent)
        tube("Gallery stanchion",[(x,-.95,deck),(x,-.95,deck+.88)],.027,"Deep")
    for height in (.34,.86):
        tube("Returned handrail",[(cx-span*.49,.12,deck+height),(cx-span*.49,-.95,deck+height),
             (cx+span*.49,-.95,deck+height),(cx+span*.49,.12,deck+height)],.032,"Gold")
    if market:
        for cx, span in [(-3.52,6.64),(2.72,5.44)]:
            awning=[(.15,3.23),(-.52,3.10),(-1.48,2.63),(-1.63,2.64),(-1.65,2.76),(-.48,3.25),(.15,3.36)]
            section("Folded market cantilever awning",
                    [[(cx+x,y,z) for y,z in awning] for x in (-span*.5,span*.5)],
                    "Jade" if cx<0 else "Gold",.028)
            for x in (cx-span*.43,cx,cx+span*.43):
                tube("Cantilever awning return",[(x,.112,2.60),(x,-.37,2.76),(x,-1.45,2.68)],.037,"Deep")
        slab("Recessed clerestory deck",11.58,10.2,2.1,7.94,.24,"Blue",.95)
        for xx in (-3.3,1.94):
            radial("Roof extraction turret",(xx,5.38,0),2,
                  [(12.49,.41),(12.61,.41),(12.69,.31),(13.49,.31),(13.58,.45),(13.67,.45)],
                   "Zinc",28)
    elif signal:
        section("Setback stepped signal cabin",[
            [(-5.70,2.24,11.47),(1.42,2.24,11.47),(1.42,7.39,11.47),(-5.70,7.39,11.47)],
            [(-5.70,2.24,12.81),(1.42,2.24,12.81),(1.42,7.39,12.81),(-5.70,7.39,12.81)],
            [(-5.87,2.07,13.02),(1.61,2.07,13.02),(1.61,7.58,13.02),(-5.87,7.58,13.02)]],
                lambda i,j:"Blue" if j else "Ceramic",.052)
        for x in (-4.81,-3.48,-2.14,-.80,.53):
            panel("Signal lookout glass",x,12.29,2.18,1.17,.82,.13,"Glass",.055)
        radial("Weather mast",(-3.14,4.38,0),2,[(12.99,.083),(15.18,.041)],"Zinc",12)
        tube("Aerial crossbar",[(-4.63,4.38,14.44),(-1.65,4.38,14.44)],.031,"Deep",2)
        slab("Signal service canopy",3.24,9.75,-1.54,.31,.32,"Blue",.24)
    else:
        slab("Sun visor over inspection route",3.26,13.7,-1.43,.29,.28,"Blue",.24)
        for z in (6.27,8.67):
            slab("Horizontal concrete window shade",z,13.64,-.47,.24,.17,"Chalk",.19)
        for x,y in [(-4.6,3.77),(3.14,5.98)]:
            radial("Mechanical exhaust barrel",(x,y,0),2,
                   [(11.54,.59),(11.67,.60),(11.78,.44),(12.22,.44),(12.33,.58),(12.49,.56)],
                   "Zinc",32)
        slab("Service bulkhead parapet",11.56,5.9,2.7,7.9,.22,"Ceramic",1.52)
    if not market:
        panel("Ground floor shutter recess",5.65,1.54,.076,1.62,2.69,.18,"Deep",.14)
        for row in range(12):
            panel("Swaged rolling shutter",5.65,.38+row*.197,.066,1.47,.18,.043,accent,.027,.007)

    # Sixth Street urban facade & rooftop density: guardrails, HVAC chillers, exterior AC condensers, conduits & blade bracket
    for edge in (-.04, 8.98):
        tube("Block roof parapet guardrail",[(-7.0,edge,12.16),(7.0,edge,12.16)],.026,"Zinc",2)
        tube("Block roof parapet midrail",[(-7.0,edge,11.82),(7.0,edge,11.82)],.019,"Zinc",2)
    for rx in (-6.8, -3.4, 0.0, 3.4, 6.8):
        tube("Block roof rail post",[(rx,-.04,11.40),(rx,-.04,12.20)],.026,"Zinc",2)
        tube("Block roof rail rear",[(rx,8.98,11.40),(rx,8.98,12.20)],.026,"Zinc",2)
    for ax in (-3.3, 1.5, 4.9):
        panel("Facade wall AC condenser",ax,4.85,-.18,.82,.56,.38,"Chalk",.035,.008)
        radial("Facade AC fan grille",(ax,-.38,4.85),1,[(0,.21),(-.02,.21)],"Deep",14)
        tube("AC drain conduit",[(ax+.26,-.12,4.85),(ax+.26,-.06,3.55)],.022,"Zinc",2)
    panel("Rooftop chillers unit",3.8,12.02,4.8,2.4,1.1,1.5,"Zinc",.06,.014)
    for vx in (3.2, 4.4):
        radial("Rooftop chiller fan ring",(vx,4.8,0),2,[(12.56,.35),(12.68,.35)],"Deep",16)
    tube("Vertical facade power conduit",[(-6.78,-.14,.40),(-6.78,-.14,10.95)],.036,"Deep",2)


def ferry_hall():
    width=17.
    outline=[(-8.5,0),(8.5,0),(8.5,5.6),(6.25,5.85),(0,10.58),
             (-6.25,5.85),(-8.5,5.6)]
    polygon("Hipped ferry maintenance hall",outline,.20,9.2,"Ceramic",bevel=.086)
    roof_outline=[(-8.96,5.48),(-6.52,5.88),(0,10.86),(6.52,5.88),(8.96,5.48),
                  (8.96,5.72),(6.58,6.18),(0,11.22),(-6.58,6.18),(-8.96,5.72)]
    polygon("Folded zinc rake and valley",roof_outline,-.35,9.43,"Blue",bevel=.036)
    for x in (-5.52,-2.76,0,2.76,5.52):
        top=7.80-abs(x)*.30
        outline=[(x-1.04,3.18),(x+1.04,3.18),(x+1.04,top-.85)]
        outline += [(x+1.04*math.cos(i*math.pi/14),top-.85+.85*math.sin(i*math.pi/14)) for i in range(1,15)]
        polygon("Arched industrial glazing",outline,.058,.17,"Glass",bevel=.021)
        tube("Arched zinc stone stop",[(a,.037,z) for a,z in outline]+[(outline[0][0],.037,outline[0][1])],.053,"Zinc")
        for dx in (-.52,0,.52):
            tube("Window mullion",[(x+dx,.028,3.21),(x+dx,.028,top-.22-abs(dx)*.17)],.035,"Blue",2)
    for x in (-6.2,0,6.2):
        panel("Freight roller entrance",x,1.31,-.04,3.92,2.56,.32,"Deep",.12)
        for i in range(9):
            panel("Gold galvanized shutter",x,.38+.237*i,-.076,3.63,.224,.077,"Gold",.036,.008)
    slab("Long maintenance apron brow",2.66,width,-1.19,.31,.22,"Blue",.31)
    # Clerestory side windows, steel I-beam pilasters & roof ridge monitor (eliminates blank concrete walls)
    for side in (-1, 1):
        for bz in (1.5, 4.5, 7.5):
            panel("Hall exterior pilaster",side*8.48,2.85,bz,.34,5.5,.38,"Blue",.03,.008)
            if bz < 7.0:
                panel("Hall clerestory side window",side*8.42,4.25,bz+1.5,.22,.92,2.1,"Glass",.02,.005)
                panel("Hall clerestory mullion",side*8.48,4.25,bz+1.5,.16,.96,.08,"Zinc",.01,.003)
    panel("Roof ridge monitor louver",0,11.12,4.55,1.8,.75,7.4,"Blue",.06,.012)
    panel("Roof monitor side shutter",0,11.12,4.55,1.92,.42,7.1,"Zinc",.02,.006)


def skyline(kind):
    # Multi-tier ZZZ New Eridu megastructures with recessed glass curtain ribbons & rooftop spire arrays
    levels=[(0,5.8,4.6,0),(1.8,5.8,4.6,0),(6.4,5.4,4.25,0),
            (6.8,4.7,3.8,-.22),(9.2,4.7,3.8,-.22),(10.2,2.6 if kind else 3.8,3.0,.35 if kind else -.2)]
    section("Stepped port skyline mass",
            [[(x+shift,y,z) for x,y in chamfered(w,d,.32)] for z,w,d,shift in levels],
            lambda i,j:"Ceramic" if kind else "Chalk",.042)
    for level in range(1,7):
        z=1.35+level*1.08
        for side in (-1,1):
            panel("Recessed skyline window ribbon",0,z,side*2.26,4.85,.56,.05,"Glass",.06,.004)
            for fin in (-1.8, -.9, 0.0, .9, 1.8):
                panel("Skyline facade fin",fin,z,side*2.28,.12,.64,.08,"Zinc",.01,.003)
    panel("Skyline mechanical penthouse",0,10.65,0,2.8,1.1,2.2,"Deep",.08,.012)
    if kind:
        radial("Comms port mast",(.43,.9,0),2,[(10.4,.095),(13.2,.025)],"Zinc",12)
        tube("Tower cross relay",[(-.95,.9,12.2),(1.81,.9,12.2)],.028,"Amber",2)


def dock_crane():
    for side in (-1,1):
        for yy in (-.72,.72):
            steel_beam("Splayed dock crane leg",(side*1.84,yy,.25),(side*1.57,yy,9.9),.39,.51,"Red")
        for z in (3.52,6.65):
            steel_beam("Crane knee link",(side*1.57,0,z),(side*.60,0,z+1.1),.22,.34,"Red")
    for z in (9.94,11.24):
        steel_beam("Crane runway chord",(-3.18,0,z),(7.26,0,z),.26,.82,"Red")
    for i in range(8):
        x=-3.12+i*1.30
        steel_beam("Rolled crane lattice diagonal",(x,0,9.94),(x+1.26,0,11.24),.15,.44,"Red")
    panel("Operator cabin",2.63,9.35,-.66,1.54,1.37,.97,"Chalk",.19,.06)
    panel("Hoist cab glazed aperture",2.67,9.59,-.685,1.19,.59,.027,"Glass",.13)
    for x in (5.58,5.93):
        tube("Lift-block cable",[(x,0,10.08),(x,0,7.16)],.022,"Deep",1)
    panel("Sling block",5.75,7.05,-.135,.44,.32,.27,"Zinc",.082)


def hoist_case():
    levels=[(.04,2.13,1.05),(.143,2.17,1.14),(.27,2.05,1.12),(1.19,2.05,1.12),(1.37,2.15,1.16)]
    section("Flared freight chest with eased corners",
            [[(x,y,z) for x,y in chamfered(w,d,.09)] for z,w,d in levels], "Blue",.048)
    for side in (-1,1):
        y=side*.582
        for x in (-.74,.74):
            panel("Chest reinforced end saddle",x,.71,y-.034,.23,1.17,.068,"Jade",.038)
            panel("Captive toggle latch",x,.94,y-.052,.19,.31,.098,"Zinc",.046)
        panel("Recessed port case label",0,.68,y-.019,.54,.27,.040,"Gold",.05)
    slab("Hoist lid cover",1.32,2.18,-.59,.59,.11,"Jade",.08)


def dock_lamp():
    radial("Cast foundation and tubular sleeve",(0,0,0),2,
           [(0,.142),(.10,.142),(.16,.087),(.76,.087),(.95,.065)],"Deep",24)
    path=[(0,0,.80),(0,0,3.79)]
    path+= [(.83-.83*math.cos(i*math.pi/20),0,3.79+.76*math.sin(i*math.pi/20)) for i in range(1,11)]
    tube("Swept tubular street luminaire",path,.062,"Blue",4)
    section("Diecast optic housing",[
        [(x+.87,y,z) for x,y in chamfered(w,d,.07)] for z,w,d in
        [(4.45,.56,.29),(4.57,.68,.34),(4.64,.45,.24)]],"Blue",.025)
    slab("Opal street luminaire lens",4.434,.48,-.117,.117,.057,"Lamp",.029).location.x=.87


def north_span():
    for side in (-1,1):
        x=side*5.10
        section("Sloping gantry foundation",
                [[(x+a,b,z) for a,b in chamfered(w,d,.13)] for z,w,d in
                 [(0,1.07,1.16),(.33,1.07,1.16),(.74,.76,.92)]],"Cast",.035)
        steel_beam("Painted tapered hoist column",(x,0,.68),(x,0,7.69),.52,.65,"Red")
        steel_beam("Flanged hoist knee strut",(x,0,5.75),(side*3.21,0,7.49),.26,.38,"Blue")
        for z in (7.11,7.49,7.77):
            radial("Gantry fasteners",(x,-.37,z),1,[(0,.046),(-.036,.038)],"Zinc",8)
    for z in (7.42,8.28):
        steel_beam("Twin bridge frame rails",(-5.71,0,z),(5.71,0,z),.19,.64,"Red")
    for i in range(7):
        x=-5.63+1.60*i
        a,b=(7.46,8.21) if i%2==0 else (8.21,7.46)
        steel_beam("Bridge frame web diagonal",(x,0,a),(x+1.59,0,b),.13,.40,"Blue")
    panel("Hoist authority enamel board",-2.05,6.82,-.47,2.97,.70,.14,"Blue",.094)
    graphic("Hoist intake enamel",[(-3.459,-.486,6.507),(-.652,-.486,6.507),
                                 (-.652,-.486,7.139),(-3.459,-.486,7.139)],"North")


def platform_roof():
    for side in (-1,1):
        section("Folded roof panel with open clerestory",[
            [(side*x,y,z) for x,z in [(5.8,6.69),(3.3,7.36),(1.27,7.75),
                                      (1.27,7.63),(3.3,7.26),(5.8,6.60)]]
            for y in (.04,6.75)],"Blue",.034)
        tube("Skylight standing edge",[(side*1.27,.04,7.77),(side*1.27,6.75,7.77)],.038,"Zinc",2)
    for x in (-4.98,-4.36,-3.24,-2.58,2.58,3.24,4.36,4.98):
        z=7.77-abs(x)*.182
        tube("Rain lap standing seam",[(x,.048,z),(x,6.73,z)],.021,"Zinc",1)


def quay_deck():
    rings=[(-.68,25.4,17.6),(-.33,26.4,18.5),(.26,27.8,18.95),(.39,28.2,19.3)]
    section("Continuous beveled quay abutment",
            [[(x,y,z) for x,y in chamfered(w,d,1.15)] for z,w,d in rings],"Cast",.063)
    slab("Quay deck cap",.38,28.27,-9.72,9.74,1.22,"Ceramic",.119)
    for side in (-1,1):
        for y in (-7.7,-4.5,-1.2,2.0,5.23,8.25):
            polygon("Moulded dock fender",chamfered(.48,.39,.071,y,.13),side*14,side*14.24,
                    "Deep",axis=0,bevel=.034)
    for y in (-7.8,-3.1,2.44,7.69):
        radial("Harbor deck mooring bollard",(13.31,y,0),2,
            [(.49,.161),(.57,.162),(.59,.093),(.78,.096),(.79,.15),(.87,.15)],
            "Blue",20)


def service_ferry():
    hull=[(-1.78,0),(-1.72,.87),(-1.36,1.10),(-.69,1.15),(.69,1.15),
          (1.36,1.10),(1.72,.87),(1.78,0),(1.23,-.55),(-1.23,-.55)]
    stations=[(-6.88,.03,.46),(-6.22,.46,.34),(-5.48,.76,.15),(-3.90,.92,0),
              (-2.1,1.0,0),(2.67,1.,0),(5.09,.84,.08),(5.83,.75,.14)]
    def finish(i,j):
        return "Chalk" if i in (1,2,3,4,5) else "Jade"
    section("Lofted steel hull and rising forefoot",
            [[(x*s,y,z+h) for x,z in hull] for y,s,h in stations],finish,.059)
    for side in (-1,1):
        tube("Hull red rub rail",[(side*(1.67*s),y,h+.99) for y,s,h in stations[1:]],.051,"Red",2)
        tube("Forward marine handrail",[(side*x,y,z) for x,y,z in
              [(.12,-6.32,1.41),(.69,-5.61,1.68),(1.29,-4.54,1.72),(1.40,-3.76,1.73)]],
            .027,"Zinc",2)
    cabin=[(-1.28,1.12),(-1.30,2.23),(-1.10,2.56),(1.10,2.56),(1.30,2.23),(1.28,1.12)]
    section("Raked passenger deck house",
            [[(x*s,y,z) for x,z in cabin] for y,s in [(-3.51,.55),(-2.76,.98),(2.76,1),(3.32,.87)]],
            "Chalk",.058)
    for side in (-1,1):
        for y in (-2.11,-1.1,-.09,.94,1.97):
            polygon("Recessed observation window",chamfered(.78,.42,.069,y,2.04),
                    side*1.227,side*1.322,"VehicleGlass",axis=0,bevel=.027)
        # Gunwale fenders, safety rails, and emergency equipment.
        for fy in (-2.9, -1.2, 0.5, 2.2):
            radial("Gunwale rubber tire fender",(side*1.76,fy,.72),0,[(-.11,.24),(.11,.24)],"Rubber",16)
        tube("Aft deck safety rail",[(side*1.58,2.75,1.66),(side*1.58,5.35,1.66)],.028,"Zinc",2)
        for py in (2.8, 3.65, 4.5, 5.3):
            tube("Aft deck stanchion",[(side*1.58,py,1.12),(side*1.58,py,1.68)],.026,"Zinc",2)
        tube("Wheelhouse sill stripe", [(side * 1.30, y, 1.72) for y in (-2.69, 2.76)],
             .038, "Jade", 2)
        ring_center = (side * 1.33, 2.5, 1.47)
        radial("Life ring with open center", ring_center, 0,
               [(-.03, .12), (-.04, .166), (-.027, .192), (.027, .192),
                (.04, .166), (.030, .12)], "Red", 32, hollow=True)
        for top in (-1, 1):
            tube("Life ring lashing", [(side * 1.30, 2.5, 1.47 + top * .19),
                 (side * 1.374, 2.5, 1.47 + top * .17),
                 (side * 1.35, 2.5, 1.47 + top * .13)], .009, "Chalk", 2)
        for y in (-4.45, 4.83):
            radial("Cast deck bollard", (side * 1.12, y, 0), 2,
                   [(1.10, .15), (1.16, .15), (1.18, .087), (1.38, .087), (1.41, .139)], "Deep", 16)
        for y in (-3.1, 2.74):
            tube("Coach roof grab rail", [(side * x, y + dy, z)
                 for x, dy, z in [(1.03, -.18, 2.54), (1.03, -.16, 2.67),
                                  (1.03, .16, 2.67), (1.03, .18, 2.54)]], .023, "Zinc", 2)
        panel("Upper deck nav beacon", side * .81, 3.39, -2.1, .20, .16, .18,
              "Red" if side < 0 else "Jade", .024, .009)
    for x in (-.68,0,.68):
        panel("Wheelhouse front window",x,2.864,-1.98,.48,.37,.13,"VehicleGlass",.069,.025)
    slab("Aft access hatch", 1.15, 1.41, 3.28, 4.17, .13, "Zinc", .07)
    panel("Orange rescue locker", -.71, 1.39, 3.95, .54, .45, .76, "Gold", .09, .021)
    # Bow push-fender, aft winch drum & painted stack bands
    panel("Bow rubber push bumper",0,.74,-6.82,.96,.52,.36,"Rubber",.09,.02)
    radial("Aft mooring winch drum",(0,4.35,0),0,[(-.45,.28),(.45,.28)],"Zinc",16)
    panel("Deck cargo locker",0,1.52,3.9,1.35,.78,.95,"Jade",.05,.012)
    panel("Wheelhouse molded bonnet",0,2.89,-1.89,2.25,.83,2.24,"Chalk",.13,.049)
    slab("Wheelhouse overhang",3.28,2.33,-2.04,.49,.24,"Blue",.17)
    radial("Radar mast",(0,-.72,0),2,[(3.38,.094),(4.31,.042)],"Zinc",16)
    panel("Spinning radar scanner bar",0,4.16,-.72,1.15,.09,.11,"Chalk",.02,.005)
    tube("Signal antenna crossbar",[(-.89,-.72,4.16),(.89,-.72,4.16)],.018,"Deep",2)
    panel("Navigation star lamp",.92,4.16,-.72,.08,.09,.08,"Amber",.02,.004)
    radial("Service stack",(.68,1.8,0),2,[(2.53,.23),(3.18,.23),(3.24,.28)],"Red",24)


def harbor_pilot_launch():
    """Shallow-draft pilot launch with a wraparound fender and a separate aft work deck."""
    stations = [(-3.04, .04, .32), (-2.50, .48, .18), (-1.36, .94, .02),
                (.30, 1.0, 0), (2.10, .96, .01), (2.67, .80, .06)]
    profile = [(-1.02, .48), (-.91, -.02), (-.63, -.23), (.63, -.23),
               (.91, -.02), (1.02, .48), (.59, .50), (-.59, .50)]
    section("Painted launch hull", [[(x * s, y, z + h) for x, z in profile] for y, s, h in stations],
            lambda i, j: "Jade" if i < 5 else "Chalk", .039)
    for side in (-1, 1):
        tube("Rubber rub rail", [(side * s * 1.01, y, h + .43) for y, s, h in stations], .052, "Deep", 2)
        rail_points = [(side * s * .86, y, h + .77) for y, s, h in stations[:3]]
        tube("Bow safety rail", rail_points, .024, "Zinc", 2)
        for x, y, z in rail_points[1:]:
            tube("Rail stanchion", [(x, y, z - .23), (x, y, z)], .022, "Zinc", 2)
        panel("Recessed cabin windows", side * .79, 1.18, -.38, .056, 1.22, .35,
              "VehicleGlass", .051, .014)
    profile = [(-.77, .48), (-.80, 1.33), (-.65, 1.53), (.65, 1.53), (.80, 1.33), (.77, .48)]
    section("Aluminum wheelhouse", [[(x * s, y, z) for x, z in profile]
            for y, s in [(-1.48, .74), (-.98, .99), (.41, 1.0), (.75, .89)]], "Chalk", .038)
    for x in (-.25, .25):
        panel("Forward pilot glass", x, 1.23, -1.489, .40, .29, .083,
              "VehicleGlass", .047, .012)
    slab("Weather cap", 1.53, 1.45, -1.62, .77, .17, "Gold", .09)
    radial("Telescoping pilot light mast", (.24, -.14, 0), 2, [(1.61, .053), (2.04, .033), (2.26, .038)],
           "Zinc", 14)
    panel("Pilot marker lamp", .24, 2.23, -.14, .105, .15, .105, "Amber", .023, .012)
    panel("Aft tool locker", -.34, .64, 1.84, .65, .29, .72, "Blue", .063, .024)


def shore_power_pedestal():
    panel("Grouted equipment footing", 0, .065, -.35, .82, .13, .70, "Cast", .081, .028)
    panel("Pressed electrical enclosure", 0, .65, -.225, .61, 1.08, .45, "Blue", .033, .021)
    panel("Gasket and flange", 0, .66, -.26, .54, .96, .045, "Deep", .03, .006)
    panel("Removable access door", 0, .66, -.287, .492, .912, .038, "Gold", .033, .008)
    panel("Padlock recess", -.17, .62, -.302, .103, .17, .041, "Deep", .02, .003)
    tube("Recessed swing handle", [(-.168, -.324, .568), (-.167, -.333, .61),
         (-.145, -.326, .64), (-.137, -.318, .66)], .012, "Zinc", 2)
    for z in (.39, .46, .94, 1.01):
        panel("Rain-shedding ventilation slot", .06, z, -.302, .235, .028, .018, "Deep", .008, .003)
    graphic("Equipment hazard placard", [(-.064, -.292, .743), (.167, -.292, .743),
                                         (.167, -.292, .835), (-.064, -.292, .835)], "Caution")
    for x in (-.119, .119):
        radial("Sealed power outlet", (x, -.209, .27), 1, [(-.135, .056), (-.081, .063), (-.025, .053)],
               "Zinc", 20)
        tube("Cable strain relief", [(x, -.349, .263), (x, -.423, .251),
             (x, -.504, .196), (x, -.573, .087), (x * 1.7, -.65, .032)], .019, "Rubber", 2)


def market_shelter():
    for x in (-3.35,3.35):
        for y in (-1.36,1.36):
            radial("Pressed shelter post and jacket",(x,y,0),2,
                   [(.28,.12),(.58,.12),(.64,.083),(3.48,.083)],"Blue",16)
    profile=[(-1.87,3.37),(-1.41,3.50),(0,3.71),(1.39,3.56),(1.88,3.47),
             (1.88,3.40),(1.39,3.47),(0,3.63),(-1.41,3.42),(-1.87,3.29)]
    section("Curved market transit shelter",
            [[(x,y,z) for y,z in profile] for x in (-3.91,-3.83,3.83,3.91)],"Jade",.027)
    for x in (-3.46,-2.31,-1.16,0,1.16,2.31,3.46):
        tube("Raised standing seam",[(x,y,z+.018) for y,z in profile[:5]],.018,"Zinc",1)
    for x in (-2.41,2.41):
        tube("Rolled transit handrail",[(x-1.08,1.37,1.23),(x-1.03,1.37,1.31),(x+1.02,1.37,1.31),
             (x+1.07,1.37,1.23)],.044,"Zinc",2)
    panel("Weatherproof timetable casing",0,2.72,-1.55,2.83,.61,.24,"Blue",.075)
    graphic("Market timetable",[(-1.33,-1.571,2.449),(1.33,-1.571,2.449),
                               (1.33,-1.571,2.997),(-1.33,-1.571,2.997)],"Market")


def transfer_gatehouse():
    section("Chamfered extraction hall",[
        [(x,y,z) for x,y in chamfered(w,d,.17,0,.65)]
        for z,w,d in [(.03,5.36,1.77),(.35,5.36,1.77),(2.88,5.29,1.68),(3.25,4.95,1.58)]],
        "Ceramic",.035)
    panel("Recessed interlocked freight door",0,1.39,-.285,4.71,2.73,.108,"Deep",.137)
    for row in range(12):
        panel("Folded weatherproof gate slat",0,.33+row*.187,-.307,4.23,.178,.075,"Jade",.032,.008)
    slab("Extruded storm canopy",3.21,5.59,-1.45,.82,.21,"Blue",.192)
    section("Raised control-room deck and projecting eaves",[
        [(x,y,z) for x,y in chamfered(w,d,.19,0,.75)]
        for z,w,d in [(4.65,7.60,2.72),(4.86,8.86,3.20),(5.17,8.86,3.20),
                      (6.77,8.78,2.89),(7.13,9.12,3.30),(7.29,8.76,3.12)]],
        lambda i,j:"Ceramic" if j==2 else "Blue",.042)
    for side in (-1,1):
        x=side*2.3
        steel_beam("Structural link between gate and control deck",(x,.02,3.37),(side*3.07,.03,4.91),.30,.46,"Red")
        tube("Vertical conduit and offset shoe",[(x+side*.149,-.42,.23),(x+side*.149,-.42,2.92),
             (x+side*.147,-.28,3.47),(x+side*.65,-.13,4.96)],.039,"Zinc",3)
    for x in (-3.52,-2.34,-1.17,0,1.17,2.34,3.52):
        panel("Control deck recessed glass seal",x,5.96,-.83,1.11,1.13,.196,"Deep",.087)
        panel("Glazed customs control bay",x,6.00,-.848,.964,.98,.028,"Glass",.045)
    slab("Glare shade and glazing drip edge",6.65,8.77,-1.07,-.67,.091,"Chalk",.093)
    for x in (-1.12,1.12):
        radial("Control deck ventilation riser",(x,1.66,0),2,
               [(7.27,.22),(7.31,.27),(7.78,.27),(7.83,.31),(7.94,.31)],"Zinc",16)


if __name__ == "__main__":
    for name,builder in [
        ("Tide Market Block",partial(borough,"market")),
        ("Customs Services Block",partial(borough,"customs")),
        ("Signal Exchange Block",partial(borough,"signal")),
        ("Ferry Works Hall",ferry_hall),
        ("Quay Skyline Terrace",partial(skyline,0)),
        ("Quay Skyline Survey",partial(skyline,1)),
        ("Cable Dock Crane",dock_crane),
        ("Port Freight Chest",hoist_case),
        ("Port Daytime Lamp",dock_lamp),
        ("North Transfer Span",north_span),
        ("Folded Loading Roof",platform_roof),
        ("Loading Shed Interior Bent",partial(shed_bent,False)),
        ("Pier Quay Deck",quay_deck),
        ("Pier Service Ferry",service_ferry),
        ("Harbor Pilot Launch",harbor_pilot_launch),
        ("Quay Shore Power",shore_power_pedestal),
        ("Tide Market Shelter",market_shelter),
        ("North Transfer Gatehouse",transfer_gatehouse),
    ]:
        export(name,builder)
