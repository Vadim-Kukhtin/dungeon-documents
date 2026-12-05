"""Typeset the guild's printed intake form on a transparent layer for the physical vellum."""
import math
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
root=Path(__file__).resolve().parents[1]
s=3
im=Image.new("RGBA",(700*s,415*s))
d=ImageDraw.Draw(im)
wine="#682e37"; ink="#513020"; muted="#825c35"; gold="#ad803c"; faint="#c19b65"
def line(points,col=gold,width=1):
    d.line([(round(x*s),round(y*s)) for x,y in points],fill=col,width=max(1,round(width*s)))
def label(x,y,t,size,col=ink,serif=False,anchor="lm"):
    font=ImageFont.truetype(str(root/"Assets/Guild/Art"/("Cormorant-Bold.ttf" if serif else "Inter-Regular.ttf")),round(size*s))
    d.text((x*s,y*s),t,font=font,fill=col,anchor=anchor)
def polygon(pts,col):
    d.polygon([(round(x*s),round(y*s)) for x,y in pts],fill=col)
def leaf(x,y,k,side):
    line([(x,y),(x+side*20*k,y-15*k)],gold,1.3*k)
    for j in range(3):
        a=x+side*j*5*k;b=y-j*3.8*k
        polygon([(a,b),(a-side*1.8*k,b-6*k),(a+side*1.3*k,b-9*k),(a+side*2*k,b-3*k)],gold)
        polygon([(a+side*3*k,b-2*k),(a+side*8*k,b-2.5*k),(a+side*12*k,b-5*k),(a+side*7*k,b-5*k)],gold)
for x,sign in [(4,1),(696,-1)]:
    for y,sy in [(4,1),(411,-1)]:
        line([(x,y+sy*20),(x,y),(x+sign*38,y)],gold,1.3)
        line([(x+sign*4,y+sy*11),(x+sign*4,y+sy*4),(x+sign*19,y+sy*4)],faint,.7)
crest=Image.open(root/"Assets/Guild/Resources/Guild/UI/LeafSeal.png").convert("RGBA").resize((38*s,37*s),Image.Resampling.LANCZOS)
for cx in (104,596):
    line([(cx-46,34),(cx-22,34),(cx-13,30)],gold,.8)
    line([(cx+46,34),(cx+22,34),(cx+13,38)],gold,.8)
    im.alpha_composite(crest,((cx-19)*s,16*s))
for x,side in [(255,-1),(445,1)]: leaf(x,24,1.25,side)
label(350,16,"ГИЛЬДИЯ «КРАСНЫЙ ДРАКОН»",11,wine,False,"mm")
label(350,43,"Заявление о вступлении",31,ink,True,"mm")
for a,b in [(24,336),(364,676)]: line([(a,66),(b,66)],gold,.85)
polygon([(350,61),(355,66),(350,71),(345,66)],wine)
for i,txt in enumerate(["Имя","Специализация","Сильные стороны","Недостатки"]):
    y=83+i*33
    label(28,y+10,txt,16,ink,True)
    line([(181,y+21),(669,y+21)],faint,.8)
line([(26,218),(674,218)],gold)
label(28,236,"Стихийная склонность",19,wine,True)
label(28,256,"По показанию магической сферы",10,muted)
for i,t in enumerate(["Огонь","Вода","Воздух","Земля","Нет дара"]):
    x=30+(i%2)*101; y=271+(i//2)*24
    line([(x,y),(x+13,y),(x+13,y+13),(x,y+13),(x,y)],muted,1)
    label(x+20,y+7,t,12)
line([(224,230),(224,346)],faint,.7)
label(244,236,"Параметры",19,wine,True)
label(244,256,"По шестиграннику",10,muted)
label(244,280,"Шкала от 0 до 10",11)
label(244,300,"Отметь все шесть осей.",10,muted)
label(244,315,"Запись можно только повысить.",10,muted)
cx,cy=544,292
def point(i,r):
    a=i*math.pi/3
    return cx+math.sin(a)*r,cy-math.cos(a)*r
for n in [2,4,6,8,10]:
    pts=[point(i,7+n*4.65) for i in range(6)]
    line(pts+pts[:1],faint,.6)
for i,name in enumerate(["Сила","Ловкость","Магия","Внимание","Стойкость","Общение"]):
    line([(cx,cy),point(i,53.5)],muted,.9)
    for n in range(11):
        x,y=point(i,7+n*4.65)
        d.ellipse(((x-.9)*s,(y-.9)*s,(x+.9)*s,(y+.9)*s),fill=gold)
    x,y=point(i,64)
    label(x,y,name,10,ink,False,"mm" if i in (0,3) else "lm" if i in (1,2) else "rm")
# The six zero ticks sit at radius 7; leave their tips visible for the pen.
polygon([point(i,6.5) for i in range(6)], "#11100f")
label(cx,cy,"0",9,"#fff5dc",anchor="mm")
line([(26,366),(674,366)],gold,.75)
label(28,386,"Книга приёма",15,wine,True)
label(28,401,"Канцелярия гильдии",9,muted)
label(423,391,"Подпись",11,muted)
im.save(root/"Assets/Guild/Resources/Guild/IntakeLetterhead.png")
