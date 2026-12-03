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


def skyline(kind):
    levels=[(0,5.6,4.4,0),(1.4,5.6,4.4,0),(7.7,5.15,4.05,0),
            (8.0,4.46,3.65,-.28),(9.2,4.46,3.65,-.28),(10.0,2.1 if kind else 3.6,2.92,.4 if kind else -.2)]
    section("Stepped port skyline mass",
            [[(x+shift,y,z) for x,y in chamfered(w,d,.29)] for z,w,d,shift in levels],
            lambda i,j:"Ceramic" if kind else "Chalk",.038)
    for level in range(1,6):
        z=1.42+level*.99
        for side in (-1,1):
            panel("Recessed skyline window ribbon",0,z,side*2.14,4.41,.42,.03,"Glass",.06,.004)
    if kind:
        radial("Comms port mast",(.43,.9,0),2,[(9.9,.088),(11.93,.027)],"Zinc",10)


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
        return "Chalk" if i in (1,2,3,4,5) else "Blue"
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
                    side*1.227,side*1.322,"Glass",axis=0,bevel=.027)
    for x in (-.68,0,.68):
        panel("Wheelhouse front window",x,2.864,-1.98,.48,.37,.13,"Glass",.069,.025)
    panel("Wheelhouse molded bonnet",0,2.89,-1.89,2.25,.83,2.24,"Chalk",.13,.049)
    slab("Wheelhouse overhang",3.28,2.33,-2.04,.49,.24,"Blue",.17)
    radial("Radar mast",(0,-.72,0),2,[(3.38,.094),(4.31,.042)],"Zinc",16)
    tube("Signal antenna crossbar",[(-.89,-.72,4.16),(.89,-.72,4.16)],.018,"Deep",2)
    radial("Service stack",(.68,1.8,0),2,[(2.53,.23),(3.18,.23),(3.24,.28)],"Red",24)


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
        ("Tide Market Shelter",market_shelter),
        ("North Transfer Gatehouse",transfer_gatehouse),
    ]:
        export(name,builder)
