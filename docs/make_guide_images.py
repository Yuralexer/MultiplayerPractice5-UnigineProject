# -*- coding: utf-8 -*-
from PIL import Image, ImageDraw, ImageFont, ImageFilter
import os, math

OUT = r"D:\MyProjects\Games\UNIGINE\MultiplayerPractice\docs\_guide_assets"
os.makedirs(OUT, exist_ok=True)

NAVY = "#14213D"
INK = "#1B263B"
MUTED = "#5C677D"
TEAL = "#2A9D8F"
BLUE = "#3A86FF"
ORANGE = "#F4A261"
RED = "#E63946"
LIGHT = "#F7F9FC"
WHITE = "#FFFFFF"
PALE_TEAL = "#E6F4F1"
PALE_BLUE = "#E8F0FF"
PALE_ORANGE = "#FFF1E6"

FONT = r"C:\Windows\Fonts\segoeui.ttf"
FONTB = r"C:\Windows\Fonts\segoeuib.ttf"

def font(size, bold=False):
    return ImageFont.truetype(FONTB if bold else FONT, size)

def wrap(draw, text, fnt, max_width):
    words = text.split()
    lines, line = [], ""
    for w in words:
        test = (line + " " + w).strip()
        if draw.textlength(test, font=fnt) <= max_width:
            line = test
        else:
            if line: lines.append(line)
            line = w
    if line: lines.append(line)
    return lines

def center_text(draw, box, text, fnt, fill=INK, bold=False, max_width=None):
    x0,y0,x1,y1 = box
    f = fnt
    if max_width is None: max_width = x1-x0-40
    lines = wrap(draw, text, f, max_width)
    total = len(lines) * (f.size + 8)
    y = y0 + (y1-y0-total)/2
    for line in lines:
        tw = draw.textlength(line, font=f)
        draw.text((x0+(x1-x0-tw)/2, y), line, font=f, fill=fill)
        y += f.size + 8

def card(draw, box, fill=WHITE, outline=None, radius=26, width=3, shadow=True):
    x0,y0,x1,y1 = box
    if shadow:
        sh = Image.new("RGBA", (x1-x0+40, y1-y0+40), (0,0,0,0))
        d = ImageDraw.Draw(sh)
        d.rounded_rectangle((20,24,x1-x0+20,y1-y0+24), radius=radius, fill=(20,33,61,35))
        sh = sh.filter(ImageFilter.GaussianBlur(12))
        draw._image.paste(sh, (x0-20, y0-20), sh)
    draw.rounded_rectangle(box, radius=radius, fill=fill, outline=outline, width=width)

def arrow(draw, p0, p1, color=BLUE, width=6, head=18, dashed=False):
    if dashed:
        # simple dashed line
        x0,y0=p0; x1,y1=p1
        dist=math.hypot(x1-x0,y1-y0); steps=max(1,int(dist//18))
        for i in range(steps):
            if i%2: continue
            a=i/steps; b=min(1,(i+0.6)/steps)
            draw.line((x0+(x1-x0)*a,y0+(y1-y0)*a,x0+(x1-x0)*b,y0+(y1-y0)*b), fill=color, width=width)
    else:
        draw.line((p0,p1), fill=color, width=width)
    ang=math.atan2(p1[1]-p0[1], p1[0]-p0[0])
    left=(p1[0]-head*math.cos(ang-0.45), p1[1]-head*math.sin(ang-0.45))
    right=(p1[0]-head*math.cos(ang+0.45), p1[1]-head*math.sin(ang+0.45))
    draw.polygon([p1,left,right], fill=color)

def capsule(draw, x, y, color, label):
    # character-like capsule with eyes
    draw.rounded_rectangle((x-48,y-92,x+48,y+40), radius=48, fill=color, outline=NAVY, width=4)
    draw.ellipse((x-18,y-48,x-4,y-34), fill=WHITE)
    draw.ellipse((x+4,y-48,x+18,y-34), fill=WHITE)
    draw.ellipse((x-13,y-43,x-7,y-37), fill=NAVY)
    draw.ellipse((x+7,y-43,x+13,y-37), fill=NAVY)
    draw.arc((x-18,y-20,x+18,y+2), 10, 170, fill=NAVY, width=4)
    f=font(22, True)
    tw=draw.textlength(label,font=f)
    draw.text((x-tw/2,y+52), label, font=f, fill=INK)

def save(img, name):
    img.save(os.path.join(OUT,name), "PNG")
    print("saved", name)

# ---------- COVER ILLUSTRATION ----------
W,H=1800,950
img=Image.new("RGB",(W,H),LIGHT)
d=ImageDraw.Draw(img)
# soft gradient
for yy in range(H):
    t=yy/H
    r=int(247*(1-t)+232*t); g=int(249*(1-t)+242*t); b=int(252*(1-t)+248*t)
    d.line((0,yy,W,yy), fill=(r,g,b))
# decorative circles
for (cx,cy,rad,col) in [(120,120,90,"#E8F0FF"),(1660,160,120,"#E6F4F1"),(1550,820,80,"#FFF1E6"),(220,800,110,"#FFF1E6")]:
    d.ellipse((cx-rad,cy-rad,cx+rad,cy+rad),fill=col)
# server cloud
cloud_col="#DDE7FF"
for (cx,cy,rad) in [(760,220,78),(850,195,92),(950,215,80),(880,255,90),(800,258,75)]:
    d.ellipse((cx-rad,cy-rad,cx+rad,cy+rad),fill=cloud_col)
d.rounded_rectangle((705,215,1045,390), radius=34, fill=NAVY)
# little lights
for i,c in enumerate([TEAL,ORANGE,RED]):
    d.ellipse((735+i*34,245,753+i*34,263), fill=c)
d.text((740,300),"СЕРВЕР", font=font(54,True), fill=WHITE)
d.text((742,356),"судья и главный", font=font(24), fill="#C9D6F2")
# arrows
arrow(d,(600,560),(720,400), color=BLUE, width=8, head=22)
arrow(d,(1230,400),(1330,560), color=TEAL, width=8, head=22)
d.text((545,470),"ввод",font=font(26,True),fill=BLUE)
d.text((1285,470),"снимок",font=font(26,True),fill=TEAL)
# players
capsule(d,470,650,BLUE,"Игрок 1")
capsule(d,1410,650,ORANGE,"Игрок 2")
# caption
d.text((700,840),"два игрока • один сервер • честная физика", font=font(26), fill=MUTED)
save(img,"cover.png")

# ---------- FLOW ----------
W,H=1800,950
img=Image.new("RGB",(W,H),LIGHT)
d=ImageDraw.Draw(img)
d.text((70,50),"Один ход игры: от клавиши до честной позиции", font=font(42,True), fill=NAVY)
boxes=[
 (70,160,430,330,"1. Клавиши",["Каждый кадр читаем","WASD, мышь, пробел, Shift"],BLUE,PALE_BLUE),
 (520,160,880,330,"2. Клиент предсказывает",["Сразу двигает человечка","у себя на экране"],TEAL,PALE_TEAL),
 (970,160,1330,330,"3. Письмо на сервер",["Только ввод и его номер","№ 125: вперёд + рывок"],ORANGE,PALE_ORANGE),
 (970,560,1330,730,"4. Сервер проверяет",["Кулдаун, земля, стены","и двигает игрока"],NAVY,"#E9EEF9"),
]
for (x0,y0,x1,y1,title,lines,col,pale) in boxes:
    card(d,(x0,y0,x1,y1),fill=pale,outline=col,width=4)
    d.text((x0+28,y0+24),title,font=font(26,True),fill=col)
    yy=y0+78
    for line in lines:
        d.text((x0+28,yy),line,font=font(22),fill=INK); yy+=32
card(d,(520,560,880,730),fill="#F3F0FF",outline="#7B61FF",width=4)
d.text((548,584),"5. Снимок клиенту",font=font(30,True),fill="#5B3FD6")
for i,line in enumerate(["«Ты на ходе №125,","вот где ты на самом деле»"]):
    d.text((548,638+i*32),line,font=font(22),fill=INK)
card(d,(70,560,430,730),fill="#FFF0F1",outline=RED,width=4)
d.text((98,584),"6. Сверка",font=font(30,True),fill=RED)
for i,line in enumerate(["Совпало — молодцы.","Не совпало — исправить","и повторить ходы"]):
    d.text((98,632+i*30),line,font=font(21),fill=INK)
arrow(d,(430,245),(520,245),color=BLUE)
arrow(d,(880,245),(970,245),color=ORANGE)
arrow(d,(1150,330),(1150,560),color=ORANGE)
arrow(d,(970,645),(880,645),color="#7B61FF")
arrow(d,(520,645),(430,645),color=RED)
d.text((70,820),"Клиент не ждёт ответа: он показывает движение сразу. Сервер всё равно решает, где игрок окажется в итоге.",font=font(22),fill=MUTED)
save(img,"flow.png")

# ---------- LEVELS ----------
W,H=1800,900
img=Image.new("RGB",(W,H),LIGHT)
d=ImageDraw.Draw(img)
d.text((70,45),"Два уровня: дверь и комната",font=font(42,True),fill=NAVY)
# menu panel
card(d,(70,140,780,760),fill=WHITE,outline="#D7E0EF",width=3)
d.text((105,170),"МЕНЮ",font=font(34,True),fill=NAVY)
d.text((105,220),"Menu.world — открывается первым",font=font(22),fill=MUTED)
card(d,(110,280,740,710),fill="#1B263B",outline=NAVY,width=3,radius=18)
d.text((145,310),"UNIGINE • Prediction Lab",font=font(24,True),fill=WHITE)
for i,(lab,val) in enumerate([("Имя","Player"),("IP","127.0.0.1"),("Порт","7777")]):
    y=370+i*66
    d.text((145,y),lab,font=font(20),fill="#C9D6F2")
    d.rounded_rectangle((240,y-8,700,y+34),radius=8,fill="#2B3A5A",outline="#40527A",width=2)
    d.text((255,y-2),val,font=font(20),fill=WHITE)
d.rounded_rectangle((145,580,405,635),radius=10,fill=TEAL)
d.text((178,592),"Создать сервер",font=font(20,True),fill=WHITE)
d.rounded_rectangle((425,580,700,635),radius=10,fill=BLUE)
d.text((465,592),"Подключиться",font=font(20,True),fill=WHITE)
d.text((145,668),"Ошибки IP/порта показываются здесь",font=font(18),fill="#F4A261")
# arena panel
card(d,(850,140,1700,760),fill=WHITE,outline="#D7E0EF",width=3)
d.text((885,170),"АРЕНА",font=font(34,True),fill=NAVY)
d.text((885,220),"Arena.world — здесь играют",font=font(22),fill=MUTED)
# top-down floor
d.rounded_rectangle((920,300,1630,700),radius=18,fill="#EAF2E8",outline="#8FB98B",width=4)
# obstacles
for (x,y,w,h,c) in [(1080,330,70,150,"#C9A27E"),(1380,380,130,70,"#C9A27E"),(1050,560,140,70,"#C9A27E"),(1420,540,70,120,"#C9A27E")]:
    d.rounded_rectangle((x,y,x+w,y+h),radius=8,fill=c,outline="#8A6844",width=2)
# spawns
for (x,y,col,label) in [(1010,400,BLUE,"спавн 1"),(1520,620,ORANGE,"спавн 2")]:
    d.ellipse((x-40,y-40,x+40,y+40), fill=col, outline=NAVY, width=3)
    d.text((x-18,y-14),"1" if col==BLUE else "2",font=font(28,True),fill=WHITE)
    d.text((x-55,y+50),label,font=font(18,True),fill=INK)
# arrows
arrow(d,(780,430),(850,430),color=TEAL,width=7)
d.text((752,382),"Создать /",font=font(15,True),fill=TEAL)
d.text((752,403),"Подключиться",font=font(15,True),fill=TEAL)
d.text((70,815),"Меню ничего не симулирует: оно только собирает адрес и запускает нужный режим. Арена уже содержит геометрию, точки спавна и сетевую игру.",font=font(21),fill=MUTED)
save(img,"levels.png")

# ---------- SERVER QUEUE ----------
W,H=1800,950
img=Image.new("RGB",(W,H),LIGHT)
d=ImageDraw.Draw(img)
d.text((70,45),"Сервер: почтовый ящик и очередь ходов",font=font(40,True),fill=NAVY)
# mailbox
card(d,(70,150,620,760),fill=WHITE,outline="#D7E0EF",width=3)
d.text((100,180),"1. Пришли письма",font=font(30,True),fill=NAVY)
d.text((100,225),"Пакеты могут прийти не по порядку.",font=font(21),fill=MUTED)
for i,(seq,off) in enumerate([("№ 9",80),("№ 7",-20),("№ 8",20)]):
    x=120+ (i%2)*250
    y=310+i*120
    d.rounded_rectangle((x,y,x+190,y+80),radius=10,fill=PALE_ORANGE,outline=ORANGE,width=3)
    d.text((x+18,y+12),"письмо",font=font(17),fill=MUTED)
    d.text((x+18,y+36),seq,font=font(28,True),fill=ORANGE)
# arrow sort
arrow(d,(620,470),(745,470),color=ORANGE,width=8,head=22)
# sorting box
card(d,(745,230,1110,710),fill="#F3F0FF",outline="#7B61FF",width=4)
d.text((775,260),"2. Сортировка",font=font(30,True),fill="#5B3FD6")
for i,s in enumerate(["№ 7","№ 8","№ 9"]):
    y=330+i*105
    d.rounded_rectangle((790,y,1060,y+70),radius=10,fill=WHITE,outline="#7B61FF",width=2)
    d.text((815,y+14),s,font=font(26,True),fill=INK)
    d.text((895,y+20),"по порядку",font=font(17),fill=MUTED)
arrow(d,(1110,470),(1215,470),color="#7B61FF",width=8,head=22)
# result
card(d,(1215,230,1715,710),fill=PALE_TEAL,outline=TEAL,width=4)
d.text((1245,260),"3. Один общий мир",font=font(28,True),fill=TEAL)
d.text((1245,320),"Сервер двигает игрока",font=font(21),fill=INK)
d.text((1245,350),"тем же кодом, что и клиент,",font=font(21),fill=INK)
d.text((1245,380),"но проверяет каждый шаг.",font=font(21),fill=INK)
d.rounded_rectangle((1245,440,1685,600),radius=14,fill=WHITE,outline=TEAL,width=3)
d.text((1265,458),"Снимок состояния",font=font(20,True),fill=TEAL)
d.text((1265,492),"позиция, скорость,",font=font(18),fill=INK)
d.text((1265,518),"рывок, yaw,",font=font(18),fill=INK)
d.text((1265,544),"«подтверждаю № 9»",font=font(18,True),fill=ORANGE)
d.text((1245,645),"20 раз в секунду",font=font(19),fill=MUTED)
d.text((70,820),"Сервер не принимает готовую позицию. Он берёт только «я нажал вперёд» и сам считает, что из этого выйдет.",font=font(21),fill=MUTED)
save(img,"server_queue.png")

# ---------- RECONCILE ----------
W,H=1800,950
img=Image.new("RGB",(W,H),LIGHT)
d=ImageDraw.Draw(img)
d.text((70,45),"Клиент: сверить с судьёй и переиграть",font=font(40,True),fill=NAVY)
# history
d.text((80,150),"Клиент уже нарисовал у себя:",font=font(26,True),fill=INK)
seqs=[11,12,13,14]
for i,s in enumerate(seqs):
    x=90+i*210
    col=TEAL if i<2 else ORANGE
    d.rounded_rectangle((x,200,x+180,300),radius=12,fill="#E6F4F1" if i<2 else PALE_ORANGE,outline=col,width=3)
    d.text((x+22,215),f"ход №{s}",font=font(24,True),fill=col)
    d.text((x+22,252),"моё движение",font=font(17),fill=MUTED)
# snapshot
card(d,(80,370,820,560),fill="#E8F0FF",outline=BLUE,width=4)
d.text((110,395),"Пришёл снимок от сервера",font=font(26,True),fill=BLUE)
d.text((110,445),"«Ты на ходе № 10.",font=font(23),fill=INK)
d.text((110,480),"Твоя настоящая позиция — A».",font=font(23),fill=INK)
# old predicted
card(d,(980,390,1660,580),fill="#FFF0F1",outline=RED,width=4)
d.text((1010,415),"Было (предсказание)",font=font(24,True),fill=RED)
d.text((1010,462),"Клиент убежал вперёд и,",font=font(20),fill=INK)
d.text((1010,492),"возможно, ошибся.",font=font(20),fill=INK)
# steps
steps=[("1","Откатиться","поставить себя в позицию A — как сказал сервер"),
       ("2","Повторить","заново проиграть ходы 11, 12, 13, 14"),
       ("3","Показать","на экране оказывается честная позиция")]
for i,(num,t,sub) in enumerate(steps):
    y=620+i*90
    d.ellipse((90,y,140,y+50),fill=TEAL)
    d.text((108,y+10),num,font=font(24,True),fill=WHITE)
    d.text((160,y+2),t,font=font(25,True),fill=INK)
    d.text((330,y+8),sub,font=font(21),fill=MUTED)
d.text((70,860),"Если всё совпало — игрок ничего не замечает. Если нет — происходит коррекция, и в HUD увеличивается счётчик.",font=font(21),fill=MUTED)
save(img,"reconcile.png")
