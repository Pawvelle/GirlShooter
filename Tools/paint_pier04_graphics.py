"""Paint the original Pier 04 industrial sign plates and enamel finish swatches."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageFilter
import numpy as np

OUT = Path(__file__).resolve().parents[1] / "Assets/Env/Harbor/Pier04"
FONT = Path("/System/Library/Fonts/Supplemental")
INK, PAPER, TEAL, RED, GOLD = "#19394A", "#F4DEAC", "#267368", "#B53B29", "#EAAF3E"


def font(size, condensed=False):
    file = FONT / ("DIN Condensed Bold.ttf" if condensed else "Arial Bold.ttf")
    return ImageFont.truetype(str(file if file.exists() else "DejaVuSans-Bold.ttf"),size)


def label(draw, at, caption, size, fill=INK, condensed=False):
    draw.text(at,caption,font=font(size,condensed),anchor="lm",fill=fill)


def illustration(name, size, bg, paint):
    img=Image.new("RGB",size,bg)
    paint(ImageDraw.Draw(img), *size)
    img.save(OUT/f"{name}.png",optimize=True)


def directory(d,w,h):
    d.rectangle((8,8,w-9,h-9),outline=INK,width=7)
    d.rectangle((20,20,270,h-21),fill=INK)
    label(d,(43,h//2+8),"04",174,PAPER,True)
    d.line((302,h-45,w-29,h-45),fill=TEAL,width=8)
    label(d,(305,78),"KESTREL PORT AUTHORITY",31,TEAL)
    label(d,(304,154),"CUSTOMS  /  SOUTH QUAY",84,INK,True)
    label(d,(308,h-29),"FREIGHT CLEARANCE   •   PIER ROAD",22,INK)
    d.polygon([(w-102,86),(w-60,86),(w-32,121),(w-60,154),(w-102,154),(w-74,121)],fill=RED)


def factory(d,w,h):
    d.rectangle((5,8,w-7,h-9),outline=PAPER,width=5)
    d.rectangle((34,15,245,h-16),fill=GOLD)
    label(d,(48,h//2+4),"P04",77,INK,True)
    label(d,(291,h//2-3),"LANTERN HOUSE",78,PAPER,True)
    d.line((925,25,925,h-24),fill=GOLD,width=4)
    label(d,(959,h//2-3),"FERRY OFFICE    /    CREW CANTEEN",55,PAPER,True)
    for x in [1808,1880,1952]:
        d.polygon([(x,30),(x+35,30),(x+6,h-30),(x-30,h-30)],fill=GOLD)


def lunch_plate(d,w,h):
    # Three spot colors, a canteen bowl and the stepped silhouette of a quay crane.
    d.rounded_rectangle((12,12,w-13,h-13),36,fill=PAPER,outline=INK,width=8)
    d.rounded_rectangle((30,30,w-31,376),22,fill=RED)
    d.ellipse((80,43,359,324),fill=GOLD)
    d.polygon([(93,231),(192,231),(192,142),(241,89),(339,89),(339,102),
               (249,108),(218,147),(218,233),(350,233),(309,287),(145,287)],fill=INK)
    d.arc((75,155,367,332),0,180,fill=PAPER,width=12)
    d.line((284,106,284,188),fill=INK,width=4)
    d.arc((274,175,294,196),0,165,fill=INK,width=5)
    for x in (135,159):
        d.arc((x,159,x+18,197),62,227,fill=PAPER,width=7)
    label(d,(48,345),"K E S T R E L    /    0 4",20,PAPER)
    label(d,(43,427),"LANTERN",100,INK,True)
    label(d,(45,511),"MESS HALL",91,INK,True)
    d.rectangle((30,565,w-30,611),fill=TEAL)
    label(d,(52,589),"CREW LUNCH   /   11—16",28,PAPER,True)


def freight(d,w,h):
    d.rectangle((12,12,w-13,h-13),outline=INK,width=6)
    d.rectangle((22,24,w-25,73),fill=INK)
    label(d,(40,52),"K E S T R E L   C A R G O",35,PAPER,True)
    label(d,(43,131),"KSX  04026",105,INK,True)
    d.rectangle((31,186,w-33,247),fill=TEAL)
    label(d,(48,215),"SOUTH QUAY  •  ISO 22G1",33,PAPER)
    for i in range(29):
        if (i*13)%17 < 9:
            x=38+i*15
            d.line((x,h-60,x,h-31),fill=INK,width=4+(i%3))


def fleet(d,w,h):
    d.polygon([(0,0),(w,0),(w-80,h),(0,h)],fill=PAPER)
    d.polygon([(w-64,0),(w,0),(w-68,h),(w-128,h)],fill=RED)
    d.polygon([(33,73),(79,27),(127,73),(79,119)],fill=TEAL)
    d.polygon([(52,73),(79,49),(106,73),(79,94)],fill=PAPER)
    label(d,(150,59),"PORT AUTHORITY",61,INK,True)
    label(d,(153,119),"TERN 04   /   QUAY SERVICE",27,TEAL)


def hazard(d,w,h):
    d.rectangle((0,0,w,h),fill=GOLD)
    for x in range(-70,w+56,91):
        d.polygon([(x,0),(x+33,0),(x+94,h),(x+61,h)],fill=INK)
    d.rectangle((w//2-96,10,w//2+96,h-11),fill=GOLD,outline=INK,width=3)
    label(d,(w//2-68,h//2+2),"KEEP CLEAR",33,INK,True)


def intake(d,w,h):
    d.rectangle((7,7,w-8,h-8),outline=INK,width=5)
    d.rectangle((12,11,139,h-12),fill=TEAL)
    label(d,(32,h//2+5),"A1",89,PAPER,True)
    label(d,(171,67),"LOADING / INTAKE",65,INK,True)
    label(d,(174,126),"AUTHORIZED FREIGHT    3.8m CLEAR",23,TEAL)
    d.polygon([(626,63),(655,63),(682,86),(655,110),(626,110),(653,86)],fill=RED)


def soda(d,w,h):
    d.rounded_rectangle((6,6,w-7,h-7),radius=25,fill=TEAL,outline=PAPER,width=5)
    d.ellipse((28,18,122,112),fill=GOLD)
    d.arc((37,27,114,104),15,292,fill=INK,width=7)
    label(d,(146,h//2),"DAY SHIFT  /  SODA",72,PAPER,True)


def wayfinding(d,w,h,title,code,sub):
    d.rounded_rectangle((5,5,w-6,h-6),radius=12,fill=PAPER,outline=INK,width=5)
    d.rectangle((13,13,141,h-14),fill=TEAL)
    label(d,(24,95),code,85,PAPER,True)
    label(d,(164,62),title,58,INK,True)
    d.line((163,110,w-22,110),fill=TEAL,width=4)
    label(d,(164,137),sub,25,INK,True)


def enamel():
    # Wear follows runs from four fastener lines, a curved abrasion from loading,
    # and individual chips. The same painted marks determine normal and smoothness.
    size=512
    surface=Image.new("L",(size,size),0)
    d=ImageDraw.Draw(surface)
    for points,depth in [
        ([(107,67),(113,128),(110,217),(117,261)],23),
        ([(188,17),(190,111),(181,181),(178,294)],11),
        ([(425,39),(417,121),(413,194),(422,271)],24),
        ([(46,371),(73,359),(122,341),(155,338),(194,321)],36),
        ([(67,386),(93,370),(159,359)],19),
        ([(291,410),(306,403),(323,399),(372,384)],25),
    ]:
        d.line(points,fill=depth,width=2 if depth>15 else 4)
    for x,y in [(107,67),(188,17),(425,39),(123,340),(155,334),(327,396),(372,381)]:
        d.polygon([(x-2,y-3),(x+3,y-2),(x+1,y+4),(x-2,y+6)],fill=43)
    wear=np.array(surface.filter(ImageFilter.GaussianBlur(.8)),dtype=np.float32)/255
    yy,xx=np.mgrid[0:size,0:size]/size
    sheen=1.0+0.019*np.sin(xx*8*np.pi+1.6*np.sin(yy*2*np.pi))
    base=np.clip(248*sheen-wear*115,0,255).astype('uint8')
    Image.fromarray(np.stack([base,base,np.clip(base.astype(int)+4,0,255).astype('uint8')],axis=-1)).save(OUT/"Industrial enamel.png",optimize=True)
    grad_y,grad_x=np.gradient(-wear)
    magn=np.sqrt(1+(grad_x*2.6)**2+(grad_y*2.6)**2)
    n=np.dstack((-grad_x*2.6/magn,grad_y*2.6/magn,1/magn))
    Image.fromarray(np.rint((n+1)*127.5).astype('uint8')).save(OUT/"Industrial enamel normal.png",optimize=True)
    ao=(255-wear*95).astype('uint8')
    gloss=(128-wear*248).astype('uint8')
    Image.fromarray(np.stack([np.full_like(ao,255),ao,np.full_like(ao,255),gloss],axis=-1)).save(OUT/"Industrial enamel mask.png",optimize=True)


def contact_masks():
    y,x=np.mgrid[-1:1:128j,-1:1:128j]
    radius=np.hypot(x,y)
    angle=np.arctan2(y,x)
    rim=.54+.18*np.cos(angle*5+.6)+.07*np.cos(angle*3-1.1)
    coverage=np.clip((rim-radius)*13,0,1)
    core=np.clip(1-radius*2.1,0,1)
    rgba=np.stack((np.ones_like(x),.59+.41*core,.25+.75*core,coverage),axis=2)
    Image.fromarray(np.rint(rgba*255).astype("uint8")).save(OUT/"Emitter petal.png")
    sole=np.clip(1-(x/.59)**2-(y/.96)**2,0,1)**2
    Image.fromarray((np.dstack((np.ones_like(x),np.ones_like(x),np.ones_like(x),sole))*255).astype("uint8")).save(OUT/"Boot contact.png")


if __name__=="__main__":
    contact_masks()
    illustration("Lantern lunch plate",(448,640),INK,lunch_plate)
    illustration("Pier directory",(1440,256),PAPER,directory)
    illustration("Lantern House enamel",(2048,128),TEAL,factory)
    illustration("Kestrel freight plate",(560,320),PAPER,freight)
    illustration("Tern fleet identity",(768,152),TEAL,fleet)
    illustration("Loading hazard ribbon",(768,90),GOLD,hazard)
    illustration("Intake enamel",(710,162),PAPER,intake)
    illustration("Day Shift Soda label",(712,130),INK,soda)
    illustration("Tide Market authority",(768,176),PAPER,
                 lambda d,w,h: wayfinding(d,w,h,"TIDE MARKET","M2","QUAY SERVICES  /  LOCAL TRANSIT"))
    illustration("North transfer authority",(768,176),PAPER,
                 lambda d,w,h: wayfinding(d,w,h,"NORTH TRANSFER","N7","FERRY WORKS  /  CONTROL POINT"))
    illustration("Customs services authority",(768,176),PAPER,
                 lambda d,w,h: wayfinding(d,w,h,"CUSTOMS SERVICES","C4","INSPECTION HALL  /  STAFF ACCESS"))
    enamel()
