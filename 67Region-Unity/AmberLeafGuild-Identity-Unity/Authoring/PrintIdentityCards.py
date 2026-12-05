"""Print both faces for the card model with Pillow and the fonts bundled with the project."""
from pathlib import Path
from math import sin, cos, pi
import random
import sys
from PIL import Image, ImageDraw, ImageFont, ImageOps

root = Path(__file__).resolve().parents[1]
out = root/"Assets/Guild/Resources/Guild/Cards"
fonts = root/"Assets/Guild/Art"
crest = Image.open(out.parent/"UI/LeafSeal.png").convert("RGBA")
W,H=1024,632
ink="#432d2d"; gold="#be955b"; pale="#f1d9a9"
def font(size,serif=False):
    return ImageFont.truetype(str(fonts/("Cormorant-Bold.ttf" if serif else "Inter-Regular.ttf")),size)
def letterspace(d,x,y,s,sz,color,spacing):
    f=font(sz)
    for c in s:
        d.text((x,y),c,font=f,fill=color,anchor="lm")
        x+=d.textlength(c,font=f)+spacing
def line(d,pts,col,w=2):
    d.line(pts,fill=col,width=w,joint="curve")
def border(d,k,col,w=2):
    r=21
    pts=[(k+r,k),(W-k-r,k),(W-k,k+r),(W-k,H-k-r),(W-k-r,H-k),(k+r,H-k),(k,H-k-r),(k,k+r),(k+r,k)]
    line(d,pts,col,w)
def rosette(d,x,y,r,k,col):
    for phase in range(8):
        pts=[]
        for i in range(1051):
            a=i*2*pi/1050
            v=r*(.79+.185*cos(k*a+phase*pi/4))
            pts.append((x+v*cos(a),y+v*sin(a)))
        line(d,pts,col,1)
def noise(im):
    rand=random.Random(108)
    grain=Image.frombytes("L",(W,H),bytes(rand.randrange(95,159) for _ in range(W*H)))
    return Image.blend(im,Image.merge("RGB",(grain,grain,grain)),.052)
def print_crest(im, center, size):
    art = ImageOps.contain(crest, size, Image.Resampling.LANCZOS)
    im.paste(art,(center[0]-art.width//2,center[1]-art.height//2),art)
def fang_badge(im, center, size):
    """A curved silver canine, stamped into a notched blue-steel escutcheon."""
    badge = Image.new("RGBA", (192,192))
    d = ImageDraw.Draw(badge)
    shield = [(96,5),(163,26),(164,100),(148,139),(118,169),(96,187),(58,160),(32,126),(26,93),(29,26)]
    d.polygon(shield, fill="#223748", outline="#c8d3d8", width=5)
    d.line([(36,32),(96,14),(155,32),(155,97)], fill="#95a7ac", width=3)
    tooth = [(53,72),(69,43),(89,37),(113,44),(142,40),(137,72),(127,103),(113,127),(92,145),(64,156),(80,132),(91,104),(93,83),(82,76),(67,80)]
    d.polygon(tooth,fill="#ece9de",outline="#798991",width=2)
    d.polygon([(113,53),(130,52),(124,83),(112,110),(92,136),(79,146),(98,119),(109,88)],fill="#acbdc3")
    d.line([(61,69),(74,50),(88,45),(104,49)],fill="#ffffff",width=4)
    badge.thumbnail(size,Image.Resampling.LANCZOS)
    im.paste(badge,(center[0]-badge.width//2,center[1]-badge.height//2),badge)

def front(rank,color,silver_fang=False):
    im=Image.new("RGB",(W,H),"#f4e2bd");d=ImageDraw.Draw(im)
    d.rectangle((0,0,W,135),fill=color)
    for i in range(-180,W+180,18):
        line(d,[(i,0),(i+120,135)],"#ac915e",1)
    d.rectangle((39,24,985,115),fill=color)
    (fang_badge if silver_fang else print_crest)(im,(102,70),(96,88))
    line(d,[(162,37),(162,106)],gold)
    letterspace(d,190,47,"УДОСТОВЕРЕНИЕ АВАНТЮРИСТА",18,pale,3)
    d.text((187,91),"Гильдия «Серебряный клык»" if silver_fang else "Гильдия «Красный Дракон»",font=font(54,True),fill="#fff2d3",anchor="lm")
    line(d,[(26,128),(998,128)],gold,3)
    # Physical photograph aperture, in the same 1024 x 632 print coordinates as GuildCardPhoto.
    d.rectangle((55,169,382,542),fill="#bba079")
    d.rectangle((53,166,383,543),fill="#fdf3db",outline=gold,width=2)
    left,top,right,bottom=65,179,372,532
    for y in range(top,bottom+1):
        t=(y-top)/(bottom-top)
        shade=tuple(round(a+(b-a)*t) for a,b in zip((151,145,125),(210,192,158)))
        line(d,[(left,y),(right,y)],shade,1)
    d.rectangle((left-1,top-1,right+1,bottom+1),outline="#8b795e")
    letterspace(d,423,205,"ИМЯ ВЛАДЕЛЬЦА",21,ink,3)
    line(d,[(423,331),(963,331)],gold,2)
    rosette(d,495,435,78,13,"#a98b5a")
    d.ellipse((443,383,547,487),fill=color,outline=gold,width=3)
    d.ellipse((449,389,541,481),outline=gold,width=1)
    d.text((495,435),rank,font=font(74,True),fill="#fff1d0",anchor="mm")
    d.text((495,531),"РАНГ",font=font(20),fill=ink,anchor="mm")
    letterspace(d,628,401,"НОМЕР В РЕЕСТРЕ",18,color,2)
    line(d,[(603,373),(603,512)],gold)
    line(d,[(61,568),(963,568)],gold)
    d.polygon([(505,568),(512,562),(519,568),(512,574)],fill=gold)
    for k,col,w in [(9,ink,3),(18,gold,2),(25,gold,1)]: border(d,k,col,w)
    noise(im).save(out/("SilverFangA.png" if silver_fang else "Face"+rank+".png"),optimize=True)
def reverse(silver_fang=False):
    color = "#223348" if silver_fang else "#423234"
    accent = "#b1c4cc" if silver_fang else gold
    im=Image.new("RGB",(W,H),color);d=ImageDraw.Draw(im)
    for y in range(39,590,12):
        line(d,[(x,y+11*sin(x*.023+y*.026)) for x in range(29,995,3)],"#364d60" if silver_fang else "#58403c",1)
    for x in (125,899):
        for y in (112,520): rosette(d,x,y,43,13,accent if silver_fang else "#8d6d51")
    for k,c,w in [(10,accent,3),(18,accent,1),(28,accent,2)]:border(d,k,c,w)
    (fang_badge if silver_fang else print_crest)(im,(512,251),(354,329))
    d.text((512,481),"Гильдия «Серебряный клык»" if silver_fang else "Гильдия «Красный Дракон»",font=font(52,True),fill="#e4eaeb" if silver_fang else pale,anchor="mm")
    d.text((512,542),"Действительно при наличии записи в книге гильдии",font=font(21),fill=accent if silver_fang else pale,anchor="mm")
    noise(im).save(out/("SilverFangBack.png" if silver_fang else "Reverse.png"),optimize=True)

if __name__ == "__main__":
    if "--silver-fang" not in sys.argv:
        for rank,color in zip("FEDCBAS",["#69483f","#3d6354","#32656b","#484e79","#674569","#8b4637","#816331"]):
            front(rank,color)
        reverse()
    front("A","#304a5b",silver_fang=True)
    reverse(silver_fang=True)
