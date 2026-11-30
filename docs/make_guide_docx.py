# -*- coding: utf-8 -*-
import os
from docx import Document
from docx.shared import Cm, Pt, RGBColor
from docx.enum.text import WD_ALIGN_PARAGRAPH, WD_BREAK
from docx.enum.table import WD_TABLE_ALIGNMENT, WD_ALIGN_VERTICAL
from docx.enum.section import WD_SECTION
from docx.oxml import OxmlElement
from docx.oxml.ns import qn

ROOT = r"D:\MyProjects\Games\UNIGINE\MultiplayerPractice"
ASSETS = os.path.join(ROOT, "docs", "_guide_assets")
OUT = os.path.join(ROOT, "docs", "Как_устроен_проект.docx")

NAVY = RGBColor(0x14, 0x21, 0x3D)
INK = RGBColor(0x1B, 0x26, 0x3B)
MUTED = RGBColor(0x5C, 0x67, 0x7D)
TEAL = RGBColor(0x2A, 0x9D, 0x8F)
BLUE = RGBColor(0x3A, 0x86, 0xFF)
ORANGE = RGBColor(0xC9, 0x6A, 0x1F)
RED = RGBColor(0xD6, 0x27, 0x3A)
WHITE = RGBColor(0xFF, 0xFF, 0xFF)
PALE = "F4F7FB"

def hexrgb(c):
    return str(c)

def shade(cell, fill):
    tcPr = cell._tc.get_or_add_tcPr()
    shd = OxmlElement("w:shd")
    shd.set(qn("w:fill"), fill)
    tcPr.append(shd)

def borders(cell, color="D7E0EF", sz=8, edges=("top","left","bottom","right"), left_color=None, left_sz=None):
    tcPr = cell._tc.get_or_add_tcPr()
    tcBorders = tcPr.first_child_found_in("w:tcBorders")
    if tcBorders is None:
        tcBorders = OxmlElement("w:tcBorders")
        tcPr.append(tcBorders)
    for edge in edges:
        tag = "w:" + edge
        el = tcBorders.find(qn(tag))
        if el is None:
            el = OxmlElement(tag)
            tcBorders.append(el)
        el.set(qn("w:val"), "single")
        el.set(qn("w:sz"), str(left_sz if edge == "left" and left_sz else sz))
        el.set(qn("w:space"), "0")
        el.set(qn("w:color"), left_color if edge == "left" and left_color else color)

def cell_margins(cell, top=110, bottom=110, left=160, right=160):
    tcPr = cell._tc.get_or_add_tcPr()
    mar = OxmlElement("w:tcMar")
    for tag, val in (("top",top),("bottom",bottom),("left",left),("right",right)):
        el = OxmlElement("w:" + tag)
        el.set(qn("w:w"), str(val))
        el.set(qn("w:type"), "dxa")
        mar.append(el)
    tcPr.append(mar)

def no_split(row):
    trPr = row._tr.get_or_add_trPr()
    cant = OxmlElement("w:cantSplit")
    trPr.append(cant)

def set_repeat_header(row):
    trPr = row._tr.get_or_add_trPr()
    el = OxmlElement("w:tblHeader")
    trPr.append(el)

def set_col_width(table, widths_cm):
    table.autofit = False
    for row in table.rows:
        for i, w in enumerate(widths_cm):
            row.cells[i].width = Cm(w)
    for i, w in enumerate(widths_cm):
        table.columns[i].width = Cm(w)

def para_border(p, color="2A9D8F", sz=12, space=4):
    pPr = p._p.get_or_add_pPr()
    pBdr = OxmlElement("w:pBdr")
    bottom = OxmlElement("w:bottom")
    bottom.set(qn("w:val"), "single")
    bottom.set(qn("w:sz"), str(sz))
    bottom.set(qn("w:space"), str(space))
    bottom.set(qn("w:color"), color)
    pBdr.append(bottom)
    pPr.append(pBdr)

def H1(doc, text, new_page=True):
    p = doc.add_paragraph(style="Heading 1")
    if new_page:
        p.paragraph_format.page_break_before = True
    p.add_run(text)
    para_border(p)
    return p

def H2(doc, text):
    p = doc.add_paragraph(style="Heading 2")
    p.add_run(text)
    return p

def H3(doc, text):
    p = doc.add_paragraph(style="Heading 3")
    p.add_run(text)
    return p

def P(doc, text, style=None, size=None, color=None, italic=False, bold=False, align=None, space_after=None, space_before=None):
    p = doc.add_paragraph(style=style) if style else doc.add_paragraph()
    r = p.add_run(text)
    if size: r.font.size = Pt(size)
    if color: r.font.color.rgb = color
    r.font.italic = italic
    r.font.bold = bold
    if align is not None: p.alignment = align
    if space_after is not None: p.paragraph_format.space_after = Pt(space_after)
    if space_before is not None: p.paragraph_format.space_before = Pt(space_before)
    return p

def LEAD(doc, text):
    return P(doc, text, style="Lead")

def bullets(doc, items, size=10.5):
    for item in items:
        p = doc.add_paragraph(style="List Bullet")
        r = p.add_run(item)
        r.font.size = Pt(size)
        p.paragraph_format.space_after = Pt(2)

def callout(doc, title, text, fill="E8F0FF", accent="3A86FF", title_color=BLUE):
    t = doc.add_table(rows=1, cols=1)
    t.alignment = WD_TABLE_ALIGNMENT.CENTER
    set_col_width(t, [17.0])
    cell = t.cell(0,0)
    shade(cell, fill)
    borders(cell, color=fill, sz=4, left_color=accent, left_sz=24)
    cell_margins(cell, 150, 150, 220, 180)
    no_split(t.rows[0])
    p = cell.paragraphs[0]
    p.paragraph_format.space_after = Pt(2)
    r = p.add_run(title)
    r.bold = True
    r.font.size = Pt(11)
    r.font.color.rgb = title_color
    p2 = cell.add_paragraph()
    p2.paragraph_format.space_after = Pt(2)
    r2 = p2.add_run(text)
    r2.font.size = Pt(10)
    r2.font.color.rgb = INK
    doc.add_paragraph().paragraph_format.space_after = Pt(2)

def code(doc, text, caption=None):
    t = doc.add_table(rows=1, cols=1)
    t.alignment = WD_TABLE_ALIGNMENT.CENTER
    set_col_width(t, [17.0])
    cell = t.cell(0,0)
    shade(cell, "F2F4F7")
    borders(cell, color="E1E6EF", sz=4, left_color="2A9D8F", left_sz=24)
    cell_margins(cell, 120, 120, 200, 160)
    no_split(t.rows[0])
    p = cell.paragraphs[0]
    p.paragraph_format.space_after = Pt(0)
    p.paragraph_format.line_spacing = 1.0
    lines = text.strip("\n").split("\n")
    for i, line in enumerate(lines):
        if i > 0:
            p = cell.add_paragraph()
            p.paragraph_format.space_after = Pt(0)
            p.paragraph_format.line_spacing = 1.0
        r = p.add_run(line if line else " ")
        r.font.name = "Consolas"
        r._element.rPr.rFonts.set(qn("w:eastAsia"), "Consolas")
        r.font.size = Pt(8.4)
        r.font.color.rgb = RGBColor(0x24,0x2C,0x3A)
    if caption:
        cp = doc.add_paragraph(style="Caption")
        cp.alignment = WD_ALIGN_PARAGRAPH.CENTER
        cp.add_run(caption)
    else:
        doc.add_paragraph().paragraph_format.space_after = Pt(2)

def image(doc, filename, caption=None, width=17.0):
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    p.paragraph_format.space_before = Pt(4)
    p.paragraph_format.space_after = Pt(2)
    p.add_run().add_picture(os.path.join(ASSETS, filename), width=Cm(width))
    if caption:
        cp = doc.add_paragraph(style="Caption")
        cp.alignment = WD_ALIGN_PARAGRAPH.CENTER
        cp.add_run(caption).font.size = Pt(8.5)

def table(doc, headers, rows, widths, header_fill="14213D", font_size=9.2):
    t = doc.add_table(rows=1, cols=len(headers))
    t.alignment = WD_TABLE_ALIGNMENT.CENTER
    t.style = "Table Grid"
    set_col_width(t, widths)
    hdr = t.rows[0]
    set_repeat_header(hdr)
    for i, h in enumerate(headers):
        cell = hdr.cells[i]
        shade(cell, header_fill)
        cell.vertical_alignment = WD_ALIGN_VERTICAL.CENTER
        cell_margins(cell, 80, 80, 100, 100)
        p = cell.paragraphs[0]
        p.paragraph_format.space_after = Pt(0)
        r = p.add_run(h)
        r.bold = True
        r.font.size = Pt(font_size)
        r.font.color.rgb = WHITE
    for ri, row in enumerate(rows):
        tr = t.add_row()
        no_split(tr)
        for ci, val in enumerate(row):
            cell = tr.cells[ci]
            if ri % 2 == 1:
                shade(cell, "F7F9FC")
            cell.vertical_alignment = WD_ALIGN_VERTICAL.TOP
            cell_margins(cell, 70, 70, 100, 100)
            p = cell.paragraphs[0]
            p.paragraph_format.space_after = Pt(0)
            p.paragraph_format.line_spacing = 1.05
            r = p.add_run(val)
            r.font.size = Pt(font_size)
            r.font.color.rgb = INK
    doc.add_paragraph().paragraph_format.space_after = Pt(2)

def add_page_field(par):
    run = par.add_run()
    fld1 = OxmlElement("w:fldChar"); fld1.set(qn("w:fldCharType"), "begin")
    instr = OxmlElement("w:instrText"); instr.set(qn("xml:space"), "preserve"); instr.text = "PAGE"
    fld2 = OxmlElement("w:fldChar"); fld2.set(qn("w:fldCharType"), "separate")
    txt = OxmlElement("w:t"); txt.text = "1"
    fld3 = OxmlElement("w:fldChar"); fld3.set(qn("w:fldCharType"), "end")
    run._r.append(fld1); run._r.append(instr); run._r.append(fld2); run._r.append(txt); run._r.append(fld3)

def add_pages_field(par):
    run = par.add_run()
    fld1 = OxmlElement("w:fldChar"); fld1.set(qn("w:fldCharType"), "begin")
    instr = OxmlElement("w:instrText"); instr.set(qn("xml:space"), "preserve"); instr.text = "NUMPAGES"
    fld2 = OxmlElement("w:fldChar"); fld2.set(qn("w:fldCharType"), "separate")
    txt = OxmlElement("w:t"); txt.text = "1"
    fld3 = OxmlElement("w:fldChar"); fld3.set(qn("w:fldCharType"), "end")
    run._r.append(fld1); run._r.append(instr); run._r.append(fld2); run._r.append(txt); run._r.append(fld3)

# ---------------- document ----------------
doc = Document()
doc.core_properties.title = "Как устроен Multiplayer Prediction Lab"
doc.core_properties.subject = "Простое объяснение сетевого проекта на UNIGINE и C#"
doc.core_properties.author = "Multiplayer Prediction Lab"
doc.core_properties.keywords = "UNIGINE, C#, multiplayer, prediction, reconciliation"
sec = doc.sections[0]
sec.page_width = Cm(21.0)
sec.page_height = Cm(29.7)
sec.top_margin = Cm(1.9)
sec.bottom_margin = Cm(1.7)
sec.left_margin = Cm(2.0)
sec.right_margin = Cm(2.0)
sec.header_distance = Cm(0.8)
sec.footer_distance = Cm(0.8)
sec.different_first_page_header_footer = True

styles = doc.styles
normal = styles["Normal"]
normal.font.name = "Segoe UI"
normal._element.rPr.rFonts.set(qn("w:eastAsia"), "Segoe UI")
normal.font.size = Pt(10.5)
normal.font.color.rgb = INK
normal.paragraph_format.line_spacing = 1.22
normal.paragraph_format.space_after = Pt(4)

for name, size, color, before, after in [("Heading 1",21,NAVY,6,10),("Heading 2",14,TEAL,10,4),("Heading 3",11.5,BLUE,8,3)]:
    st = styles[name]
    st.font.name = "Segoe UI"
    st._element.rPr.rFonts.set(qn("w:eastAsia"), "Segoe UI")
    st.font.size = Pt(size)
    st.font.bold = True
    st.font.color.rgb = color
    st.paragraph_format.space_before = Pt(before)
    st.paragraph_format.space_after = Pt(after)
    st.paragraph_format.keep_with_next = True

from docx.enum.style import WD_STYLE_TYPE
if "Lead" not in [s.name for s in styles]:
    styles.add_style("Lead", WD_STYLE_TYPE.PARAGRAPH)
if "Caption" not in [s.name for s in styles]:
    styles.add_style("Caption", WD_STYLE_TYPE.PARAGRAPH)

styles["Lead"].font.name = "Segoe UI"
styles["Lead"].font.size = Pt(12)
styles["Lead"].font.italic = True
styles["Lead"].font.color.rgb = MUTED
styles["Lead"].paragraph_format.space_after = Pt(8)

styles["Caption"].font.name = "Segoe UI"
styles["Caption"].font.size = Pt(8.5)
styles["Caption"].font.italic = True
styles["Caption"].font.color.rgb = MUTED
styles["Caption"].paragraph_format.space_after = Pt(8)

# header / footer (not on cover)
hp = sec.header.paragraphs[0]
hp.alignment = WD_ALIGN_PARAGRAPH.RIGHT
hr = hp.add_run("Multiplayer Prediction Lab  ·  UNIGINE 2.22 / C#")
hr.font.size = Pt(8)
hr.font.color.rgb = MUTED

fp = sec.footer.paragraphs[0]
fp.alignment = WD_ALIGN_PARAGRAPH.CENTER
fr = fp.add_run("стр. ")
fr.font.size = Pt(8.5); fr.font.color.rgb = MUTED
add_page_field(fp)
fr2 = fp.add_run(" из ")
fr2.font.size = Pt(8.5); fr2.font.color.rgb = MUTED
add_pages_field(fp)
for rr in fp.runs:
    rr.font.size = Pt(8.5); rr.font.color.rgb = MUTED

# ---------------- cover ----------------
p = doc.add_paragraph()
p.paragraph_format.space_before = Pt(18)
p.alignment = WD_ALIGN_PARAGRAPH.LEFT
r = p.add_run("ПРОСТОЕ ОБЪЯСНЕНИЕ ПРОЕКТА")
r.bold = True; r.font.size = Pt(10); r.font.color.rgb = ORANGE

p = doc.add_paragraph()
p.paragraph_format.space_before = Pt(6)
r = p.add_run("Как устроен\nMultiplayer Prediction Lab")
r.bold = True; r.font.size = Pt(30); r.font.color.rgb = NAVY
p.paragraph_format.line_spacing = 1.0

p = doc.add_paragraph()
p.paragraph_format.space_before = Pt(10)
r = p.add_run("Сетевая игра на UNIGINE и C# — без страшных слов.\nДля практики №4: предсказание, сервер и два уровня.")
r.font.size = Pt(13); r.font.color.rgb = MUTED
p.paragraph_format.line_spacing = 1.15

image(doc, "cover.png", width=17.0)

p = doc.add_paragraph()
p.paragraph_format.space_before = Pt(6)
r = p.add_run("Внутри: 15 коротких глав, 5 схем и словарик")
r.font.size = Pt(9); r.font.color.rgb = MUTED
p.alignment = WD_ALIGN_PARAGRAPH.CENTER


# ---------------- 1 ----------------
H1(doc, "1. Сначала — самое главное")
LEAD(doc, "Этот проект — маленькая сетевая игра. Два игрока заходят на один сервер, бегают по арене, прыгают и делают рывок. Один из них — хозяин сервера. Второй подключается по IP.")
P(doc, "Самое важное правило звучит так:")
callout(doc, "Клиент просит — сервер решает", "Клиент никогда не присылает готовую позицию. Он присылает только то, что нажал: «вперёд», «прыжок», «рывок». Сервер сам проверяет и сам двигает игрока. Поэтому клиент не может случайно (или специально) телепортироваться.", fill="E8F0FF", accent="3A86FF", title_color=BLUE)
P(doc, "Почему же тогда игра не тормозит? Потому что клиент не ждёт ответа сервера. Он сразу рисует движение у себя — это называется предсказание. А когда приходит ответ, клиент сверяется: если он ошибся, его аккуратно возвращают на честное место.")
H2(doc, "Что ты увидишь, когда запустишь")
bullets(doc, [
    "Первым открывается меню: имя, IP, порт и две кнопки.",
    "«Создать свой сервер» — запускает сервер и сразу заходит в арену.",
    "«Подключиться» — заходит на уже запущенный сервер по IP.",
    "В арене ты смотришь от первого лица. Другой игрок — цветная капсула.",
    "WASD — ходьба, мышь — обзор, Space — прыжок, Shift — рывок.",
])
H2(doc, "Как читать эту книжку")
P(doc, "Главы идут от простого к сложному. Сначала — что видит игрок, потом — кто в проекте за что отвечает, потом — как устроены сервер, клиент и сеть. В конце — готовый сценарий для защиты и ответы на частые вопросы.")
callout(doc, "Не нужно запоминать всё сразу", "Достаточно понять три вещи: сервер — судья, клиент — предсказатель, снимок — фотография от судьи. Всё остальное — детали.", fill="E6F4F1", accent="2A9D8F", title_color=TEAL)


# ---------------- 2 ----------------
H1(doc, "2. Два уровня: дверь и комната")
LEAD(doc, "В проекте ровно два мира. Первый — меню. Второй — арена. Это как дверь и комната: сначала выбираешь, куда идти, потом играешь.")
image(doc, "levels.png", caption="Слева — Menu.world с полями подключения. Справа — Arena.world с препятствиями и двумя точками спавна.")
H2(doc, "Menu.world — входная дверь")
P(doc, "Здесь нет ни героя, ни физики, ни сервера. Только камера, тёмный фон и окно с настройками. Меню ничего не симулирует — оно собирает адрес сервера и решает, какой режим запустить.")
bullets(doc, [
    "Поле «Имя» — как тебя зовут в логах и на сервере.",
    "Поле «IP» — адрес сервера. Для двух окон на одном компьютере — 127.0.0.1.",
    "Поле «Порт» — обычно 7777. Порт должен быть свободен.",
    "«Создать свой сервер» — этот же процесс становится сервером.",
    "«Подключиться» — процесс становится клиентом и ищет сервер по адресу.",
])
H2(doc, "Arena.world — комната игры")
P(doc, "Арена — это обычный мир UNIGINE: земля, солнце, стены, ящики, цилиндр. Но у неё есть важная особенность: все препятствия лежат внутри узла Level. Из их габаритов код собирает список коробок для физики.")
P(doc, "Ещё в арене есть две пустые точки — Spawn_0 и Spawn_1. Сервер выдаёт их игрокам по очереди. Поэтому два игрока не появляются в одном месте.")
callout(doc, "Почему меню открывается первым?", "В проекте указан стартовый мир Menu. Если запустить игру без указания мира, через полсекунды она сама загрузит меню. Так сделано, чтобы прямой запуск exe тоже попадал в меню, а не в пустоту.", fill="FFF1E6", accent="F4A261", title_color=ORANGE)


# ---------------- 3 ----------------
H1(doc, "3. Один ход игры: от клавиши до честной позиции")
LEAD(doc, "Игра делает 60 маленьких шагов в секунду. Каждый шаг называется тик. Один тик — примерно 16 миллисекунд. За это время происходит целая история.")
image(doc, "flow.png", caption="Шесть шагов одного хода. Клиент показывает движение сразу, а сервер подтверждает его чуть позже.")
H2(doc, "По шагам")
bullets(doc, [
    "Клиент читает клавиши: куда идти, куда смотреть, прыжок, рывок.",
    "Клиент сразу двигает человечка у себя — это предсказание. Экран не ждёт сеть.",
    "Клиент отправляет на сервер только ввод и его номер: «ход №125: вперёд и рывок».",
    "Сервер ставит ввод в очередь, проверяет кулдаун, землю и стены и двигает игрока.",
    "Раз в 50 миллисекунд сервер отправляет снимок: где игрок на самом деле и какой ход подтверждён.",
    "Клиент сравнивает снимок со своим предсказанием. Совпало — играет дальше. Не совпало — исправляется и повторяет неподтверждённые ходы.",
])
H2(doc, "Два разных ритма")
table(doc,
    ["Что происходит", "Сколько раз в секунду", "Зачем"],
    [
        ["Клиент читает ввод и предсказывает", "60", "Движение должно быть плавным"],
        ["Сервер симулирует игроков", "60", "Физика должна быть одинаковой"],
        ["Сервер отправляет снимки", "20", "Сеть не нужно нагружать 60 разами"],
        ["Клиент рисует чужих игроков", "каждый кадр", "Капсулы двигаются плавно между снимками"],
    ],
    [6.2, 4.2, 6.6])
P(doc, "60 и 20 — не случайные числа. 60 тиков дают привычную физику, а 20 снимков в секунду достаточно, чтобы другой игрок выглядел плавно. Между снимками клиент сам придумывает промежуточные положения — это интерполяция.")
callout(doc, "Запомни главное", "Ввод отправляется 60 раз в секунду. Снимок приходит 20 раз в секунду. Это нормально: ввод — маленький, снимок — большой.", fill="F3F0FF", accent="7B61FF", title_color=RGBColor(0x5B,0x3F,0xD6))


# ---------------- 4 ----------------
H1(doc, "4. Слова, которые будут встречаться", new_page=False)
LEAD(doc, "Это не определения из учебника, а бытовые объяснения. Их достаточно, чтобы понимать код.")
table(doc,
    ["Слово", "Бытовая картинка", "Что означает в проекте"],
    [
        ["Тик (tick)", "Удар метронома", "Один шаг физики. 60 ударов в секунду, примерно каждые 16,7 мс."],
        ["Ввод (input)", "Записка «я нажал вперёд»", "Оси движения, поворот, прыжок, рывок. Без координат!"],
        ["Состояние", "Положение человечка", "Позиция, скорость, на земле или в воздухе, таймеры рывка."],
        ["Снимок (snapshot)", "Фотография от судьи", "Сервер присылает состояние всех игроков и номер подтверждённого хода."],
        ["Ack", "Штамп «подтверждаю»", "Номер последнего ввода, который сервер уже применил."],
        ["Предсказание", "«Я примерно знаю, что будет»", "Клиент двигает себя сразу, не дожидаясь сервера."],
        ["Сверка (reconciliation)", "Сличить с фотографией", "Клиент сравнивает себя со снимком и исправляет ошибку."],
        ["Интерполяция", "Мультик между кадрами", "Плавное движение чужой капсулы между двумя снимками."],
        ["Listen Server", "Судья тоже играет", "Один процесс — и сервер, и игрок. Второй игрок подключается к нему."],
    ],
    [3.1, 5.1, 8.8], font_size=8.9)
P(doc, "Слово «лаг» здесь почти не используется. Вместо него есть конкретные вещи: задержка, потеря пакета, коррекция. Так проще понимать, что именно происходит.")


# ---------------- 5 ----------------
H1(doc, "5. Карта проекта: кто где живёт")
LEAD(doc, "Проект небольшой. Важно запомнить три этажа: уровни, игровые сцены и сеть. Плюс отдельная библиотека с общей физикой.")
code(doc, """MultiplayerPractice/
├── data/
│   ├── Menu.world              ← первый уровень
│   ├── Arena.world             ← второй уровень
│   └── Components/             ← старые учебные компоненты
├── source/
│   ├── main.cs                 ← точка входа
│   ├── AppSystemLogic.cs       ← живёт всё время, держит сеть
│   ├── AppWorldLogic.cs        ← выбирает сцену для мира
│   ├── Game/
│   │   ├── MenuScene.cs        ← меню и кнопки
│   │   └── ArenaScene.cs       ← камера, HUD, ввод, капсулы
│   └── Net/
│       ├── NetworkService.cs   ← общий выключатель сети
│       ├── NetServer.cs        ← сервер-судья
│       └── NetClient.cs        ← клиент-предсказатель
└── ../MpCore/core/Mp.Core/
    ├── Movement/               ← общая физика и состояние
    └── Net/                    ← формат пакетов и эмулятор сети""", "Дерево проекта. Слева — игра, справа — общая библиотека.")
H2(doc, "Кто за что отвечает")
table(doc,
    ["Файл", "Одна фраза", "Что делает"],
    [
        ["main.cs", "Зажигание", "Запускает движок и передаёт управление логике."],
        ["AppSystemLogic.cs", "Дежурный", "Создаёт NetworkService, обновляет сеть, не даёт игре уснуть в фоне."],
        ["AppWorldLogic.cs", "Швейцар", "Смотрит, какой мир загружен, и создаёт MenuScene или ArenaScene."],
        ["MenuScene.cs", "Входная дверь", "Рисует меню, проверяет IP/порт, запускает сервер или клиент."],
        ["ArenaScene.cs", "Комната", "Собирает уровень, камеру, HUD, читает ввод, рисует чужие капсулы."],
        ["NetworkService.cs", "Пульт", "Хранит сервер и клиент, запускает и останавливает их."],
        ["NetServer.cs", "Судья", "Принимает ввод, двигает игроков, рассылает снимки."],
        ["NetClient.cs", "Предсказатель", "Сразу двигает себя, сверяется со снимками, повторяет ходы."],
    ],
    [4.2, 3.6, 9.2], font_size=8.9)


# ---------------- 6 ----------------
H1(doc, "6. Меню: входная дверь")
LEAD(doc, "MenuScene — самый простой класс проекта. Его задача — показать окно и запустить один из двух режимов.")
P(doc, "Сначала создаётся камера и тёмный фон. Потом собирается окно: заголовок, подсказка, три поля и две кнопки. Кнопки подключаются к методам OnCreateServer и OnConnect. Никакой физики здесь нет.")
H2(doc, "Что происходит по нажатию")
bullets(doc, [
    "Код читает порт и проверяет, что это число от 1024 до 65535.",
    "Для подключения дополнительно проверяется IP или имя хоста.",
    "«Создать сервер» вызывает NetworkService.StartHost(port).",
    "«Подключиться» вызывает NetworkService.StartClient(ip, port, name).",
    "Если всё хорошо — World.LoadWorld(\"Arena\") загружает второй уровень.",
    "Если порт занят или адрес неправильный — внизу появляется понятная ошибка.",
])
code(doc, """private void OnCreateServer()
{
    if (!TryReadPort(out int port)) return;

    _net.PlayerName = _nameEdit.Text;
    if (!_net.StartHost(port))
    {
        _status.Text = "Ошибка: " + _net.LastError;
        return;
    }

    World.LoadWorld("Arena");
}""", "Фрагмент MenuScene.cs: проверка, запуск сервера и переход на арену.")
callout(doc, "Почему это важно", "Меню — единственное место, где игрок выбирает роль: хозяин сервера или гость. Дальше вся логика уже не спрашивает «кто ты», а смотрит на NetworkService.", fill="E8F0FF", accent="3A86FF", title_color=BLUE)


# ---------------- 7 ----------------
H1(doc, "7. Арена: комната, камера и капсулы")
LEAD(doc, "ArenaScene — самый большой игровой класс. Он собирает уровень, двигает камеру, читает клавиши, обновляет HUD и рисует чужих игроков.")
H2(doc, "Сначала — физика уровня")
P(doc, "Сервер и клиент должны одинаково понимать, где стены. Поэтому оба читают узел Level, обходят все объекты и сохраняют их габариты как коробки (AABB). Пол получается отдельной плоскостью z = 0.")
code(doc, """Node levelNode = World.GetNodeByName("Level");
CollectBoxes(levelNode, boxes);

_level = new Level(0.0, boxes);""", "Фрагмент ArenaScene.cs: сбор коробок столкновений из мира.")
H2(doc, "Что ещё делает арена")
bullets(doc, [
    "Создаёт камеру от первого лица и ставит её на точку спавна.",
    "Каждый кадр читает мышь и клавиши, собирает MoveInput.",
    "Двигает локального игрока 60 раз в секунду через NetClient.",
    "Создаёт капсулы для чужих игроков и плавно двигает их между снимками.",
    "Показывает HUD: роль, пинг, предсказание, эмуляцию, коррекции.",
])
H2(doc, "Почему камера отдельно от капсулы")
P(doc, "Свой персонаж в first-person не виден: камера стоит у него в голове. Чужие игроки видны как капсулы. Это не заглушка «на потом», а нормальный способ показать другого игрока, когда нет анимаций и моделей.")
callout(doc, "Кто двигает капсулу?", "Не сервер напрямую. Сервер присылает позиции, а ArenaScene на каждом кадре ставит капсулу в вычисленную промежуточную точку. Поэтому она едет плавно, а не прыгает 20 раз в секунду.", fill="E6F4F1", accent="2A9D8F", title_color=TEAL)


# ---------------- 8 ----------------
H1(doc, "8. Сервер: судья с почтовым ящиком")
LEAD(doc, "NetServer — главный человек на поле. Он не верит клиенту на слово и не принимает координаты. Он принимает только ввод.")
image(doc, "server_queue.png", caption="Пакеты приходят как попало, сервер раскладывает их по номерам и применяет строго по порядку.")
H2(doc, "Как выглядит один серверный тик")
bullets(doc, [
    "Достать из очереди все новые письма-пакеты.",
    "Для каждого игрока взять следующий ввод по номеру (seq).",
    "Применить его через MovementSimulator — тот же код, что и у клиента.",
    "Запомнить, какой номер подтверждён (ack).",
    "Раз в три тика собрать снимок всех игроков и разослать его.",
])
code(doc, """uint first = player.Buffer.Keys.First();
if (first > player.LastApplied + 1)
    player.LastApplied = first - 1;

MoveInput input = player.Buffer[first];
player.Buffer.Remove(first);
player.State = MovementSimulator.Step(
    player.State, input, _config, _level, out events);
player.LastApplied = first;""", "Фрагмент NetServer.cs: строгий порядок ходов и подтверждение.")
H2(doc, "Что сервер проверяет")
bullets(doc, [
    "Кулдаун рывка: нельзя делать рывок каждые 16 мс.",
    "Нахождение на земле: в воздухе рывок запрещён.",
    "Стены и ящики: движение по осям, скольжение, остановка.",
    "Скорость и тоннелирование: за тик нельзя проскочить сквозь стену.",
    "Таймаут: если клиент молчит 12 секунд, игрок удаляется.",
])
callout(doc, "Почему сервер не берёт позицию", "Если бы клиент присылал «я стою здесь», любой мог бы написать «я на другом конце карты». Поэтому сервер берёт только «я нажал вперёд» и считает результат сам.", fill="FFF0F1", accent="E63946", title_color=RED)


# ---------------- 9 ----------------
H1(doc, "9. Клиент: предсказатель с блокнотом", new_page=False)
LEAD(doc, "NetClient — самая хитрая часть. Он должен показать движение мгновенно и при этом не разойтись с сервером навсегда.")
image(doc, "reconcile.png", caption="Снимок говорит: «ты на ходе №10, позиция A». Клиент откатывается к A и заново проигрывает ходы 11–14.")
H2(doc, "Блокнот предсказаний")
P(doc, "Каждый раз, когда клиент двигает себя, он записывает в историю: номер хода, ввод и получившееся состояние. Это и есть saved moves из практики — сохранённые ходы.")
P(doc, "Когда приходит снимок, клиент смотрит на ack — номер последнего хода, который сервер уже применил. Всё, что новее, сервер ещё не видел. Эти ходы нужно повторить.")
H2(doc, "Четыре шага сверки")
table(doc,
    ["Шаг", "Действие", "Зачем"],
    [
        ["1", "Взять авторитетное состояние из снимка", "Это единственная правда о мире"],
        ["2", "Найти в истории состояние на ходе ack", "Понять, насколько клиент ошибся"],
        ["3", "Заново применить все ходы новее ack", "Предсказание остаётся плавным"],
        ["4", "Заменить историю пересчитанной", "Следующая сверка будет честной"],
    ],
    [1.4, 10.4, 5.2])
code(doc, """PlayerState state = authoritative;
foreach (HistoryEntry entry in _history)
{
    if (entry.Seq <= ack) continue;
    state = MovementSimulator.Step(
        state, entry.Input, _config, _level, out _);
}
Predicted = state;""", "Фрагмент NetClient.cs: откат к снимку и повтор неподтверждённых ходов.")
P(doc, "Если позиция разошлась больше чем на 2 сантиметра, счётчик коррекций в HUD увеличивается. Это не ошибка игры — это видимая работа серверной сверки.")
callout(doc, "Почему это не «читерство»", "Клиент предсказывает только собственное движение. Он не может предсказать чужое или изменить мир. Сервер всё равно пришлёт своё состояние.", fill="F3F0FF", accent="7B61FF", title_color=RGBColor(0x5B,0x3F,0xD6))

H2(doc, "Проверь себя")
bullets(doc, [
    "Почему клиент не отправляет на сервер свою позицию?",
    "Что клиент делает, если снимок не совпал с его предсказанием?",
    "Зачем в истории хранятся старые ходы, если сервер их уже подтвердил?",
])
P(doc, "Если ответы находятся в голове без подглядывания — глава понята. Если нет, вернись к схеме сверки: там всего четыре шага.", italic=True, color=MUTED)


# ---------------- 10 ----------------
H1(doc, "10. Письма по сети: формат и потери")
LEAD(doc, "Клиент и сервер переписываются маленькими двоичными открытками. Каждая начинается с одного байта — типа сообщения.")
table(doc,
    ["Тип", "Кто шлёт", "Что внутри", "Зачем"],
    [
        ["Hello", "клиент", "версия, имя", "«Я хочу играть»"],
        ["Welcome", "сервер", "id игрока, точка спавна", "«Заходи, ты №2»"],
        ["Input", "клиент", "номер, три ввода подряд", "«Я нажал вперёд»"],
        ["Snapshot", "сервер", "все игроки, ack, состояние", "«Вот как на самом деле»"],
        ["Ping / Pong", "оба", "номер и время", "Измерить задержку"],
        ["Reject", "сервер", "причина", "«Полно» или «версия не та»"],
    ],
    [3.0, 2.6, 6.4, 5.0], font_size=8.9)
H2(doc, "Почему UDP, а не TCP")
P(doc, "TCP — как доставка с подписью: если письмо потерялось, он будет носить его снова и задержит все следующие. Для игры это плохо: старое движение не должно тормозить новое. UDP — как открытки: могли потеряться, зато не ждут друг друга.")
P(doc, "Но потеряться может важный ввод. Поэтому в каждом пакете Input лежат три хода: текущий и два предыдущих. Потерялся один пакет — сервер всё равно получил ходы из следующего.")
H2(doc, "Эмулятор сети")
P(doc, "Чтобы показать задержку и потери на защите, в NetEmulator есть два параметра: задержка в миллисекундах и процент потерь. Он стоит на клиенте и работает в обе стороны.")
table(doc,
    ["Клавиша", "Профиль", "Что показывает"],
    [
        ["1", "100 мс, 0% потерь", "Задержка без потерь. Видно, что предсказание помогает."],
        ["2", "175 мс, 4% потерь", "Плохая сеть. Видны редкие коррекции."],
        ["0", "Без эмуляции", "Чистая локальная сеть."],
    ],
    [2.2, 5.2, 9.6])
callout(doc, "Задержка считается в одну сторону", "100 мс в профиле — это 100 мс от клиента до сервера и ещё 100 мс обратно. Итого полный круг около 200 мс.", fill="FFF1E6", accent="F4A261", title_color=ORANGE)


# ---------------- 11 ----------------
H1(doc, "11. Движение: общий учебник физики")
LEAD(doc, "Самая важная папка — Mp.Core/Movement. Она не знает ни про UNIGINE, ни про сеть. Это чистая математика, которой пользуются и клиент, и сервер.")
H2(doc, "Из чего состоит состояние игрока")
table(doc,
    ["Поле", "Что значит", "Пример"],
    [
        ["Position", "Где стоит человечек", "(0, −15, 0)"],
        ["Velocity", "Куда и как быстро летит", "(0, 6, 0)"],
        ["OnGround", "Стоит на земле?", "да / нет"],
        ["DashTicksLeft", "Сколько тиков ещё длится рывок", "10"],
        ["DashCooldownLeft", "Сколько тиков ждать до нового рывка", "120"],
        ["DashDirX / Y", "Куда направлен рывок", "0 / 1"],
        ["YawQ", "Поворот камеры в сжатом виде", "0…65535"],
    ],
    [4.0, 8.0, 5.0], font_size=9.0)
H2(doc, "Что делает MovementSimulator")
P(doc, "Один вызов Step берёт состояние и ввод и возвращает новое состояние. Внутри — строгий порядок: повернуть ввод по камере, проверить рывок, прыжок, гравитацию, движение по X, по Y, по Z и столкновения.")
code(doc, """if (input.Dash)
{
    if (dashTicks > 0 || cooldown > 0)
        events |= StepEvents.DashRejectedCooldown;
    else if (!s.OnGround)
        events |= StepEvents.DashRejectedAirborne;
    else
    {
        dashTicks = cfg.DashDurationTicks;
        cooldown  = cfg.DashCooldownTicks;
        events   |= StepEvents.DashStarted;
    }
}""", "Фрагмент MovementSimulator.cs: серверные проверки рывка.")
P(doc, "Клиент и сервер вызывают один и тот же Step с одинаковым конфигом и одинаковым уровнем. Поэтому при одинаковом вводе они получают одинаковый результат. Это и есть честная физика.")
callout(doc, "Почему это важно для сверки", "Если бы клиент и сервер считали движение по-разному, они расходились бы каждый тик. Один общий код — единственный способ сделать предсказание полезным.", fill="E6F4F1", accent="2A9D8F", title_color=TEAL)


# ---------------- 12 ----------------
H1(doc, "12. Кто кого запускает")
LEAD(doc, "Чтобы игра пережила смену уровня, сеть живёт не в сцене, а в системной логике. Сцена может исчезнуть, а сервер и клиент — остаться.")
H2(doc, "Порядок запуска")
bullets(doc, [
    "main.cs вызывает Engine.Init и Engine.Main.",
    "AppSystemLogic.Init создаёт NetworkService и включает фоновое обновление.",
    "Загружается Menu.world. AppWorldLogic.Init видит имя Menu и создаёт MenuScene.",
    "Игрок нажимает кнопку. Создаётся сервер или клиент, загружается Arena.world.",
    "AppWorldLogic.Shutdown убирает меню. AppWorldLogic.Init создаёт ArenaScene.",
    "Сеть уже существует — она просто получает новый уровень и продолжает работу.",
])
code(doc, """string worldName = Path.GetFileNameWithoutExtension(World.Path);

if (worldName == "Menu")
    new MenuScene().Init();
else if (worldName == "Arena")
    new ArenaScene().Init();""", "Фрагмент AppWorldLogic.cs: выбор сцены по имени мира.")
H2(doc, "Почему игра не засыпает в фоне")
P(doc, "По умолчанию UNIGINE останавливает обновление, когда окно теряет фокус. Для сетевой игры это плохо: сервер перестанет тикать, а клиент — отправлять ввод. Поэтому в AppSystemLogic включён режим BACKGROUND_UPDATE_RENDER_ALWAYS.")
callout(doc, "Что это даёт", "Можно переключиться в браузер или свернуть окно — сервер и клиент продолжат обмениваться пакетами. Клавиатура в фоне не читается (это нормально), но сеть не рвётся.", fill="E8F0FF", accent="3A86FF", title_color=BLUE)


# ---------------- 13 ----------------
H1(doc, "13. Как показать это на защите")
LEAD(doc, "Не нужно рассказывать весь код. Покажи пять понятных сценариев — и практика закрыта.")
H2(doc, "Сценарий по шагам")
bullets(doc, [
    "Запусти два окна игры.",
    "В первом нажми «Создать свой сервер» (порт 7777).",
    "Во втором введи 127.0.0.1 и порт 7777, нажми «Подключиться».",
    "Покажи, что оба игрока видят друг друга капсулами и могут ходить.",
    "На клиенте нажми P — предсказание выключится. Сравни отклик.",
    "Включи профиль 1 или 2 и повтори движение.",
    "Нажми F9 — вызови расхождение. Покажи рост Corrections.",
    "Нажми F8 — попробуй рывок в обход кулдауна. Сервер отклонит.",
])
H2(doc, "Матрица тестов простыми словами")
table(doc,
    ["Тест", "Условия", "Что сделать", "Что должно быть видно"],
    [
        ["T1", "Без эмуляции", "Походить, прыгнуть, рывок", "Плавно, без коррекций"],
        ["T2", "100 мс, 0%", "Выключить P, походить", "Заметная задержка, рывки камеры"],
        ["T3", "100 мс, 0%", "Включить P, походить", "Отклик сразу, сервер согласен"],
        ["T4", "175 мс, 4%", "Движение и рывок", "Игра не ломается, редкие коррекции"],
        ["T5", "175 мс, 4%", "Нажать F9 или F8", "Коррекция и возврат к серверу"],
    ],
    [1.4, 4.2, 6.0, 5.4], font_size=8.9)
P(doc, "Главная фраза для защиты: «Клиент отправляет не позицию, а ввод. Сервер применяет его своим симулятором. Клиент предсказывает, а при расхождении откатывается и повторяет неподтверждённые ходы».")
callout(doc, "Что показать на экране", "HUD: Ping, Prediction ВКЛ/ВЫКЛ, Emulation, Corrections. Нажми F9 — счётчик вырастет. Это самое наглядное доказательство, что сверка работает.", fill="FFF1E6", accent="F4A261", title_color=ORANGE)


# ---------------- 14 ----------------
H1(doc, "14. Если что-то непонятно: частые вопросы")
LEAD(doc, "Шесть вопросов, которые чаще всего задают на защите.")
qa = [
    ("Почему сервер не доверяет клиенту?",
     "Потому что клиент — это чужая программа. Её можно изменить и прислать любые координаты. Сервер доверяет только вводу, который сам проверяет."),
    ("Что будет, если пакет потерялся?",
     "В каждом пакете Input лежат три хода. Если один пакет пропал, следующие два всё равно донесут ввод. Если пропало всё — клиент повторит ход после сверки."),
    ("Почему чужой игрок плавный, хотя снимки приходят 20 раз в секунду?",
     "ArenaScene хранит несколько снимков и рисует капсулу между двумя ближайшими. Это интерполяция — как мультик между кадрами."),
    ("Почему при alt-tab игра не отключается?",
     "В AppSystemLogic включён BACKGROUND_UPDATE_RENDER_ALWAYS. UNIGINE продолжает обновлять логику и сеть, даже когда окно не в фокусе."),
    ("Почему клиент иногда «дёргается»?",
     "Это коррекция. Клиент предсказал одно, сервер посчитал другое (например, рывок был отклонён). Клиент возвращается к честному состоянию и повторяет ходы."),
    ("Можно ли телепортироваться?",
     "Нет. Клиент не отправляет позицию. Даже если изменить клиент, сервер применит только допустимый ввод и пришлёт своё состояние."),
]
for i,(q,a) in enumerate(qa):
    H3(doc, f"{i+1}. {q}")
    P(doc, a, space_after=6)


# ---------------- 15 ----------------
H1(doc, "15. Что можно улучшить")
LEAD(doc, "Проект уже рабочий, но это прототип. Вот честный список того, чего в нём нет.")
table(doc,
    ["Идея", "Что добавит", "Сложность"],
    [
        ["Lag compensation", "Стрельба «в прошлое» с учётом задержки", "Высокая"],
        ["NAT traversal", "Подключение без проброса портов", "Высокая"],
        ["Шифрование", "Защита пакетов от подделки", "Средняя"],
        ["Анимации", "Вместо капсул — модели с движением", "Средняя"],
        ["Больше действий", "Приседание, спринт, выносливость", "Низкая"],
        ["Чат и никнеймы", "Общение и подписи над игроками", "Низкая"],
    ],
    [5.0, 9.4, 2.6])
P(doc, "Для практики важнее не количество функций, а честная демонстрация: сервер авторитетен, клиент предсказывает, расхождение исправляется.")
H2(doc, "Мини-словарик")
table(doc,
    ["Термин", "Перевод на человеческий"],
    [
        ["Server authority", "Сервер — главный, ему верят"],
        ["Client-side prediction", "Клиент рисует движение, не дожидаясь ответа"],
        ["Server reconciliation", "Клиент сверяется с сервером и исправляется"],
        ["Saved move", "Запись хода в блокноте клиента"],
        ["Snapshot", "Фотография состояния от сервера"],
        ["Interpolation", "Плавный переход между фотографиями"],
    ],
    [6.0, 11.0], font_size=9.0)
callout(doc, "Финальная мысль", "Сеть — это не магия. Это три привычки: отправляй намерение, проверяй на сервере, честно исправляй расхождения. Всё остальное — детали реализации.", fill="E6F4F1", accent="2A9D8F", title_color=TEAL)

# ---------------- save ----------------
doc.save(OUT)
print("saved", OUT, os.path.getsize(OUT))
