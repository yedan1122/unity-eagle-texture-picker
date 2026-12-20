import os, sys, math, wave, subprocess, time
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

W, H, FPS = 1600, 900, 15
ROOT = Path(r"Q:\Products\DeepSeedWorkStatesion")
CAP = ROOT / "tmp-demo-capture"
OUT = ROOT / "deliverables" / "eagle-workbench-user-demo"
OUT.mkdir(parents=True, exist_ok=True)
TMP = ROOT / "tmp-video-render-user"
FFMPEG = ROOT / "tmp-video-tools" / "ffmpeg.exe"

C_TEXT=(247,249,252); C_MUTED=(164,173,187); C_BLUE=(80,166,255); C_CYAN=(72,205,235)
C_ORANGE=(255,157,82); C_GREEN=(88,212,156); C_PINK=(244,143,177); C_LINE=(57,65,79)
FONT_REG=r"C:\Windows\Fonts\msyh.ttc"; FONT_BOLD=r"C:\Windows\Fonts\msyhbd.ttc"
_f={}
def font(sz,bold=False):
    k=(sz,bold)
    if k not in _f: _f[k]=ImageFont.truetype(FONT_BOLD if bold else FONT_REG, sz)
    return _f[k]
def txt(d,xy,s,sz=30,fill=C_TEXT,bold=False,anchor="la",align="left",spacing=8):
    d.multiline_text(xy,s,font=font(sz,bold),fill=fill,anchor=anchor,align=align,spacing=spacing)
def rr(d,box,r=18,fill=None,outline=None,width=1):
    d.rounded_rectangle(box,radius=r,fill=fill,outline=outline,width=width)

# Scene boundaries
T={"intro":0.0,"before":5.5,"open":12.5,"color":20.5,"trial":30.5,"change":36.0,"restore":39.5,"apply1":47.5,"apply2":55.5,"undo":62.5,"extras":69.5,"outro":83.0,"total":89.0}
# Wait: scene spans below determined by sorted boundaries; keep 89s comfortable user pace.

subs=[
 (0.5,3.1,"给 Unity 模型换纹理，不用再在 EAGLE 和工程之间来回切换。"),
 (3.1,5.5,"EAGLE 纹理工作台：找图、试效果、应用，一个窗口完成。"),
 (5.8,8.9,"先看一个小例子：给还没贴图的小球，换上一张蓝色能量纹理。"),
 (8.9,11.2,"它现在只有蓝灰色材质，右侧 Albedo 贴图槽还是空的。"),
 (11.2,12.5,"目标很明确：让它变成一个好看的蓝色能量球。"),
 (12.8,15.6,"在材质的纹理入口打开 EAGLE，工作台已经知道你要改哪个材质。"),
 (15.6,18.4,"左边逛 Eagle 图库，中间直接看缩略图，右边是当前的小球通道。"),
 (18.4,20.5,"不用先导出文件，也不用回到 Unity 再手动拖给模型。"),
 (20.8,23.6,"想找蓝色系？点开顶部筛选，选择「颜色」。"),
 (23.6,26.6,"点一下蓝色块，图库马上只留下蓝色素材：从 1,462 张缩到 218 张。"),
 (26.6,28.8,"还可以输入自己的色值，或者调整颜色准确度。"),
 (28.8,30.5,"挑一张顺眼的蓝色能量纹理，右侧立刻能看清细节。"),
 (30.8,33.8,"点一下卡片，纹理先「试穿」到小球上：蓝黑色能量纹路马上出现在表面。"),
 (33.8,36.4,"这时只是预览：小球已经变了，但正式材质里的贴图还没有改动。"),
 (36.4,39.5,"不会往工程里写文件，不满意也不会弄乱原来的材质。"),
 (39.8,43.0,"如果觉得不合适，点「恢复」，小球立刻回到原来的蓝灰色。"),
 (43.0,45.5,"刚才的候选还留着，可以继续选别的纹理，随时再试。"),
 (45.5,47.5,"先看效果再决定，比导进来再删除轻松多了。"),
 (47.8,51.1,"确定要用这张蓝色能量纹理，就点「导入并应用」。"),
 (51.1,53.7,"工作台会把原图自动导入当前 Unity 工程，并写入小球的材质。"),
 (53.7,55.5,"右上角会明确显示：已经导入并应用到 1 个目标。"),
 (55.8,59.0,"回到场景，小球上的蓝色能量纹路保留了下来。"),
 (59.0,62.5,"再看右侧材质：Albedo 槽里已经是刚才那张贴图，所见即所得。"),
 (62.8,65.5,"万一点错了、想反悔？按一次 Ctrl+Z。"),
 (65.5,67.7,"小球和材质里的贴图一起恢复到应用前的样子。"),
 (67.7,69.5,"试贴放心，正式应用也有退路。"),
 (69.8,72.6,"除了颜色，还能按标签、文件夹、形状、评分和格式筛选。"),
 (72.6,75.0,"缩略图密度随手拖；排列、搜索也都在同一排。"),
 (75.0,76.5,"左下角的筛选，用来快速找到左边的目录。"),
 (76.5,80.4,"先从 Eagle 找到灵感，再在 Unity 里亲眼确认效果。"),
 (80.4,83.0,"先从 Eagle 找到灵感，再到 Unity 里亲眼确认效果。"),
 (83.0,84.0,""),
 (84.3,86.6,"EAGLE 纹理工作台：选得准、试得快、应用可撤销。"),
 (86.6,89.0,"把时间留给创作，而不是来回找文件。"),
]

def bg(grid=True):
    yy=np.linspace(0,1,H)[:,None]; xx=np.linspace(0,1,W)[None,:]
    g=12+8*(1-yy)+7*np.exp(-((xx-.68)**2+(yy-.35)**2)/.28)
    r=g*0.91; b=g*1.38+4
    arr=np.dstack([r,g,b]).clip(0,255).astype(np.uint8)
    im=Image.fromarray(arr,"RGB"); d=ImageDraw.Draw(im)
    if grid:
        for x in range(0,W,80): d.line((x,0,x,H),fill=(24,28,36),width=1)
        for y in range(0,H,80): d.line((0,y,W,y),fill=(23,27,35),width=1)
    return im

def header(d,badge,title,question=None):
    # badge
    f=font(19,True); bw=d.textbbox((0,0),badge,font=f)[2]+34
    rr(d,(72,40,72+bw,78),r=19,fill=(24,35,49),outline=(45,83,125),width=1)
    txt(d,(72+bw//2,59),badge,19,C_BLUE,True,"mm")
    txt(d,(72,94),title,41,C_TEXT,True)
    if question: txt(d,(74,146),question,21,C_MUTED)

def pill(d,xy,s,col=C_BLUE,sz=20,bold=True,padx=16,pady=8,bg=None):
    f=font(sz,bold); b=d.textbbox((0,0),s,font=f); w=b[2]-b[0]+padx*2; h=b[3]-b[1]+pady*2-2
    x,y=xy; rr(d,(x,y,x+w,y+h),r=h//2,fill=bg or (22,31,43),outline=(col[0]//2,col[1]//2,col[2]//2),width=1)
    txt(d,(x+padx,y+pady-2),s,sz,col,bold); return x+w,y+h

def img_fit(path,size):
    return Image.open(path).convert("RGB").resize(size,Image.Resampling.LANCZOS)

def add_shadow(im,x,y,w,h,r=12):
    ov=Image.new("RGBA",im.size,(0,0,0,0)); od=ImageDraw.Draw(ov)
    od.rounded_rectangle((x-8,y-6,x+w+8,y+h+10),radius=r+6,fill=(0,0,0,150))
    ov=ov.filter(ImageFilter.GaussianBlur(13))
    return Image.alpha_composite(im.convert("RGBA"),ov).convert("RGB")

def screenshot_card(im,name,x=110,y=184,w=1380,h=556,shadow=True):
    shot=img_fit(CAP/name,(w,h))
    if shadow: im=add_shadow(im,x,y,w,h)
    im.paste(shot,(x,y)); d=ImageDraw.Draw(im)
    rr(d,(x-1,y-1,x+w+1,y+h+1),r=3,outline=(71,80,95),width=2)
    return im,(x,y,w/2000.0,h/806.0)

def hl(im,frame,box,col=C_BLUE,width=4,r=10,glow=True,label=None,lxy=None,label_col=None):
    x0,y0,sx,sy=frame; a=x0+box[0]*sx; b=y0+box[1]*sy; c=x0+box[2]*sx; e=y0+box[3]*sy
    if glow:
        ov=Image.new("RGBA",im.size,(0,0,0,0)); od=ImageDraw.Draw(ov)
        od.rounded_rectangle((a-5,b-5,c+5,e+5),radius=r+4,outline=(col[0],col[1],col[2],115),width=width+9)
        im=Image.alpha_composite(im.convert("RGBA"),ov.filter(ImageFilter.GaussianBlur(6))).convert("RGB")
    d=ImageDraw.Draw(im); rr(d,(a,b,c,e),r=r,outline=col,width=width)
    if label:
        lx,ly=lxy if lxy else (a,max(0,b-46)); lc=label_col or col
        tw=d.textbbox((0,0),label,font=font(21,True))[2]+30
        rr(d,(lx,ly,lx+tw,ly+38),r=10,fill=(13,19,27),outline=lc,width=2)
        txt(d,(lx+15,ly+7),label,21,lc,True)
    return im

def round_thumb(im,src,box,xy,size,radius=18,outline=(90,108,132)):
    x0,y0,x1,y1=box; crop=Image.open(src).convert("RGB").crop((x0,y0,x1,y1)).resize(size,Image.Resampling.LANCZOS)
    mask=Image.new("L",size,0); ImageDraw.Draw(mask).rounded_rectangle((0,0,size[0]-1,size[1]-1),radius=radius,fill=255)
    im.paste(crop,xy,mask)
    d=ImageDraw.Draw(im); rr(d,(xy[0],xy[1],xy[0]+size[0],xy[1]+size[1]),r=radius,outline=outline,width=2)
    return im

def scene_intro():
    im=bg(); d=ImageDraw.Draw(im)
    # left title block
    rr(d,(74,196,84,580),r=5,fill=C_BLUE)
    txt(d,(112,204),"把 Eagle 里的好纹理",58,C_TEXT,True)
    txt(d,(112,278),"直接「穿」到模型上",58,C_CYAN,True)
    txt(d,(115,386),"EAGLE 纹理工作台 · 新用户使用演示",30,C_MUTED)
    x=114; y=462
    for label,col in [("找图",C_BLUE),("试效果",C_ORANGE),("应用",C_GREEN),("可撤销",(196,153,255))]:
        x,_=pill(d,(x,y),label,col,23,padx=20,pady=11); x+=15
    txt(d,(115,556),"一个真实的小例子：给蓝灰色小球换一张蓝色能量纹理",25,(205,215,228))
    txt(d,(115,636),"实机操作 · 完整流程约 1 分钟",20,C_MUTED)
    # before / after cards right
    before=CAP/'12_undo_main.webp'; after=CAP/'11_applied_main.webp'
    # crop around spheres from main window 1675x1032
    crop=(505,155,1115,610)
    bx,by=(900,176); ax,ay=(1190,326)
    im=add_shadow(im,bx,by,300,225,18); im=round_thumb(im,before,crop,(bx,by),(300,225),18,(105,123,149))
    im=add_shadow(im,ax,ay,330,248,18); im=round_thumb(im,after,crop,(ax,ay),(360,272),20,C_CYAN)
    d=ImageDraw.Draw(im)
    pill(d,(bx+18,by+16),"原来",C_MUTED,18,padx=13,pady=6)
    pill(d,(ax+18,ay+16),"换上新纹理",C_CYAN,20,padx=15,pady=8)
    # arrow
    d.line((1135,420,1198,420),fill=C_ORANGE,width=5)
    d.polygon([(1198,420),(1175,406),(1175,434)],fill=C_ORANGE)
    return im

def scene_before():
    im=bg(); d=ImageDraw.Draw(im)
    header(d,"演示案例","先认识一下主角：一颗还没贴图的小球","用真实的 Unity 场景，演示从「没有纹理」到「换好材质」的全过程")
    src=CAP/'12_undo_main.webp'
    # big Game view crop; inspector crop right
    im=add_shadow(im,70,202,940,444,16); im=round_thumb(im,src,(286,128,1325,606),(70,202),(940,444),16,(75,91,112))
    # inspector top crop
    im=add_shadow(im,1040,190,400,640,16); im=round_thumb(im,src,(1338,96,1668,760),(1040,190),(400,640),16,(75,91,112))
    d=ImageDraw.Draw(im)
    pill(d,(86,214),"Unity 场景：蓝灰色小球",C_BLUE,19,padx=14,pady=8)
    pill(d,(1052,204),"材质面板",C_MUTED,18,padx=13,pady=7)
    # highlight Albedo empty slot inside inspector crop: source region x1470..? crop starts 1338; local (100..?); map: right crop display 400 from330, factor1.212; vertical640/664=.964
    # source empty Albedo texture box at x1478..1655,y147..185 approx -> local x140..317, y51..86; display x1040+169..? use normalized crop
    rr(d,(1190,288,1450,335),r=8,outline=C_ORANGE,width=4)
    pill(d,(1054,350),"Albedo：还没有贴图",C_ORANGE,20,padx=14,pady=8)
    # small caption bottom of game crop
    rr(d,(90,590,770,622),r=14,fill=(14,24,37))
    txt(d,(108,596),"这个小球只用了纯色材质，还没有任何纹理",20,(205,218,235))
    return im

def scene_open():
    im=bg(); d=ImageDraw.Draw(im)
    header(d,"第一步","在材质贴图入口打开工作台，目标已经帮你选好","无需先导出图片，也不用在 Unity 里手动寻找对应材质")
    im,fr=screenshot_card(im,'02_workbench_open.webp')
    im=hl(im,fr,(1828,42,2000,318),C_ORANGE,3,10,True)
    d=ImageDraw.Draw(im)
    # zoom right rail
    crop=Image.open(CAP/'02_workbench_open.webp').convert('RGB').crop((1828,42,2000,318)).resize((310,497),Image.Resampling.LANCZOS)
    im=add_shadow(im,1190,250,310,497,14); im.paste(crop,(1190,250)); d=ImageDraw.Draw(im)
    rr(d,(1189,249,1501,748),r=12,outline=C_ORANGE,width=3)
    pill(d,(1190,206),"当前小球 · 主纹理",C_ORANGE,20,padx=14,pady=8)
    return im

def scene_color():
    im=bg(); d=ImageDraw.Draw(im)
    header(d,"第二步","想找蓝色系？按颜色一筛，1,462 张变 218 张","点开顶部筛选 → 颜色 → 点蓝色块；也可以输入自己的色值、调准确度")
    im,fr=screenshot_card(im,'04_blue_filtered.webp')
    im=hl(im,fr,(198,78,425,278),C_ORANGE,4,12,True)
    im=hl(im,fr,(208,52,280,62),C_CYAN,3,6,False)
    d=ImageDraw.Draw(im)
    # stat card
    rr(d,(1050,88,1530,166),r=16,fill=(20,34,46),outline=(63,112,148),width=2)
    txt(d,(1078,99),"1,462",31,(190,203,220),True); txt(d,(1190,99),"→",31,C_ORANGE,True); txt(d,(1250,96),"218",40,C_CYAN,True)
    txt(d,(1330,111),"张蓝色系素材",22,C_MUTED)
    return im

def scene_trial():
    im=bg(); d=ImageDraw.Draw(im)
    header(d,"第三步","点一下卡片，先「试穿」到小球上看看","选中的纹理立刻显示在真实模型上；这时还只是预览，不是最终写入")
    im,fr=screenshot_card(im,'05_trial_energyring.webp')
    im=hl(im,fr,(716,274,838,402),C_CYAN,4,10,True)
    im=hl(im,fr,(1828,42,2000,320),C_ORANGE,3,10,True)
    d=ImageDraw.Draw(im)
    # zoom status/preview rail
    crop=Image.open(CAP/'05_trial_energyring.webp').convert('RGB').crop((1828,42,2000,320)).resize((300,484),Image.Resampling.LANCZOS)
    im=add_shadow(im,1215,240,300,484,14); im.paste(crop,(1215,240)); d=ImageDraw.Draw(im)
    rr(d,(1214,239,1515,724),r=12,outline=C_ORANGE,width=3)
    pill(d,(1214,171),"试贴中 · 只是预览",C_ORANGE,20,padx=14,pady=8)
    return im

def scene_change():
    im=bg(); d=ImageDraw.Draw(im)
    header(d,"效果看看","同一颗小球，点一下立刻换上新纹理","左：原来的蓝灰色；右：试贴后的蓝色能量球（截图来自真实 Unity 运行画面）")
    before=CAP/'12_undo_main.webp'; after=CAP/'06_after_trial_main.webp'
    crop=(400,120,1220,640)
    im=add_shadow(im,74,220,660,407,20); im=round_thumb(im,before,crop,(74,220),(660,407),20,(103,121,145))
    im=add_shadow(im,866,220,660,407,20); im=round_thumb(im,after,crop,(866,220),(660,407),20,C_CYAN)
    d=ImageDraw.Draw(im)
    pill(d,(96,238),"原来",C_MUTED,22,padx=18,pady=9)
    pill(d,(888,238),"试贴后",C_CYAN,22,padx=18,pady=9)
    # arrow between
    d.line((758,424,840,424),fill=C_ORANGE,width=6)
    d.polygon([(840,424),(812,407),(812,441)],fill=C_ORANGE)
    # bottom points
    pill(d,(98,660),"模型上已经看到新纹理",C_GREEN,23,padx=18,pady=10)
    pill(d,(892,660),"正式材质还没有被修改",C_ORANGE,23,padx=18,pady=10)
    txt(d,(100,726),"觉得不错，可以继续试别的；觉得不合适，可以一键恢复。",24,C_TEXT,True)
    return im

def scene_restore():
    im=bg(); d=ImageDraw.Draw(im)
    header(d,"第四步","不喜欢？点「恢复」，立刻回到原样","试贴只在预览中生效：不写工程文件、不弄乱材质，候选还留在列表里")
    src=CAP/'09_restored_main.webp'
    im=add_shadow(im,78,206,950,446,16); im=round_thumb(im,src,(286,128,1325,606),(78,206),(950,446),16,(75,91,112))
    im=add_shadow(im,1070,188,390,640,16); im=round_thumb(im,src,(1338,96,1668,760),(1070,188),(390,640),16,(75,91,112))
    d=ImageDraw.Draw(im)
    pill(d,(94,222),"恢复之后：蓝灰色小球回来了",C_GREEN,21,padx=15,pady=8)
    pill(d,(1082,202),"材质面板",C_MUTED,18,padx=13,pady=7)
    rr(d,(1210,284,1452,334),r=8,outline=C_GREEN,width=4)
    pill(d,(1090,350),"贴图槽回到空白，没有留下改动",C_GREEN,19,padx=13,pady=8)
    pill(d,(96,678),"候选还留着，可以接着挑、接着试",C_BLUE,22,padx=17,pady=9)
    return im

def scene_apply1():
    im=bg(); d=ImageDraw.Draw(im)
    header(d,"第五步","满意了，点「导入并应用」","原图自动导入当前 Unity 工程，并写入小球对应的材质")
    im,fr=screenshot_card(im,'10_applied_workbench.webp')
    im=hl(im,fr,(1828,42,2000,310),C_GREEN,4,10,True)
    d=ImageDraw.Draw(im)
    crop=Image.open(CAP/'10_applied_workbench.webp').convert('RGB').crop((1828,42,2000,310)).resize((310,483),Image.Resampling.LANCZOS)
    im=add_shadow(im,1190,250,310,483,14); im.paste(crop,(1190,250)); d=ImageDraw.Draw(im)
    rr(d,(1189,249,1501,734),r=12,outline=C_GREEN,width=3)
    pill(d,(1190,206),"已导入并应用到 1 个目标",C_GREEN,20,padx=14,pady=8)
    return im

def scene_apply2():
    im=bg(); d=ImageDraw.Draw(im)
    header(d,"应用之后","模型和材质都真正换上了，所见即所得","右侧 Albedo 槽里已经写入刚才选择的蓝色能量纹理")
    src=CAP/'11_applied_main.webp'
    im=add_shadow(im,70,206,960,450,16); im=round_thumb(im,src,(286,128,1325,606),(70,206),(960,450),16,(78,96,116))
    im=add_shadow(im,1070,184,390,640,16); im=round_thumb(im,src,(1338,96,1668,760),(1070,184),(390,640),16,(78,96,116))
    d=ImageDraw.Draw(im)
    pill(d,(86,218),"Unity 场景：蓝色能量球",C_CYAN,20,padx=15,pady=8)
    pill(d,(1082,198),"材质面板",C_MUTED,18,padx=13,pady=7)
    # highlight textured Albedo row + preview at bottom maybe outline spanning top of inspector
    rr(d,(1208,282,1452,334),r=8,outline=C_GREEN,width=4)
    pill(d,(1074,350),"Albedo：已写入真实贴图",C_GREEN,19,padx=13,pady=8)
    return im

def scene_undo():
    im=bg(); d=ImageDraw.Draw(im)
    header(d,"后悔药","点错了？按一次 Ctrl+Z，一步撤回","模型恢复原来的蓝灰色，材质里的贴图也一并还原")
    before=CAP/'12_undo_main.webp'
    im=add_shadow(im,74,210,860,430,18); im=round_thumb(im,before,(286,128,1325,606),(74,210),(860,430),18,(91,117,140))
    d=ImageDraw.Draw(im)
    pill(d,(94,228),"Ctrl+Z 之后：恢复原样",C_GREEN,22,18,pady=9)
    # right cards
    rr(d,(1000,220,1520,360),r=18,fill=(22,32,44),outline=(58,94,132)); txt(d,(1030,244),"模型",22,C_MUTED); txt(d,(1030,282),"恢复为原来的蓝灰色小球",30,C_TEXT,True)
    rr(d,(1000,392,1520,532),r=18,fill=(22,32,44),outline=(58,94,132)); txt(d,(1030,416),"材质",22,C_MUTED); txt(d,(1030,454),"贴图槽回到应用前的空白状态",30,C_TEXT,True)
    # big undo badge
    d.ellipse((1018,570,1160,712),fill=(25,41,55),outline=C_CYAN,width=4)
    txt(d,(1089,641),"Ctrl+Z",27,C_CYAN,True,"mm")
    txt(d,(1190,594),"试贴放心试",34,C_CYAN,True)
    txt(d,(1190,648),"正式应用也能撤回",30,C_TEXT)
    return im

def scene_extras():
    im=bg(); d=ImageDraw.Draw(im)
    header(d,"更多顺手操作","常用的找图与看图工具，都在同一屏","顶部筛选、密度滑轨、排序搜索，还有只筛左侧目录的小输入框")
    im,fr=screenshot_card(im,'02_workbench_open.webp')
    d=ImageDraw.Draw(im)
    im=hl(im,fr,(360,38,468,66),C_CYAN,3,8,False)
    im=hl(im,fr,(1595,38,1815,66),C_ORANGE,3,8,False)
    im=hl(im,fr,(10,764,195,800),C_GREEN,3,8,False)
    d=ImageDraw.Draw(im)
    pill(d,(484,209),"缩略图大小随手拖",C_CYAN,19,padx=13,pady=7)
    pill(d,(1090,209),"排列 · 筛选 · 搜索",C_ORANGE,19,padx=13,pady=7)
    pill(d,(82,748),"左下筛选：只筛左边目录",C_GREEN,18,padx=13,pady=6)
    return im

def scene_outro():
    im=bg(False); d=ImageDraw.Draw(im)
    # glow
    gl=Image.new("RGBA",(W,H),(0,0,0,0)); gd=ImageDraw.Draw(gl); gd.ellipse((430,110,1170,650),fill=(45,130,230,60))
    im=Image.alpha_composite(im.convert("RGBA"),gl.filter(ImageFilter.GaussianBlur(105))).convert("RGB"); d=ImageDraw.Draw(im)
    txt(d,(800,180),"EAGLE 纹理工作台",72,C_TEXT,True,"ma")
    txt(d,(800,274),"选得准 · 试得快 · 应用可撤销",36,C_CYAN,True,"ma")
    # step pills row
    steps=[("1","找图",C_BLUE),("2","试效果",C_ORANGE),("3","应用",C_GREEN),("4","可撤销",(196,153,255))]
    x=260; y=386
    for num,label,col in steps:
        rr(d,(x,y,x+230,y+96),r=22,fill=(22,31,42),outline=col,width=2)
        txt(d,(x+34,y+24),num,36,col,True); txt(d,(x+86,y+28),label,32,C_TEXT,True)
        x+=256
    # before/after small
    before=CAP/'12_undo_main.webp'; after=CAP/'11_applied_main.webp'; crop=(505,155,1115,610)
    im=round_thumb(im,before,crop,(586,552),(190,142),16,(100,119,143))
    im=round_thumb(im,after,crop,(824,552),(190,142),16,C_CYAN)
    d=ImageDraw.Draw(im); d.line((794,624,814,624),fill=C_ORANGE,width=4); d.polygon([(814,624),(801,615),(801,633)],fill=C_ORANGE)
    txt(d,(800,752),"EAGLE 纹理工作台 · Unity Editor 插件",23,C_MUTED,anchor="ma")
    return im

SCENES=[("intro",T["intro"],T["before"],scene_intro),("before",T["before"],T["open"],scene_before),("open",T["open"],T["color"],scene_open),("color",T["color"],T["trial"],scene_color),("trial",T["trial"],T["change"],scene_trial),("change",T["change"],T["restore"],scene_change),("restore",T["restore"],T["apply1"],scene_restore),("apply1",T["apply1"],T["apply2"],scene_apply1),("apply2",T["apply2"],T["undo"],scene_apply2),("undo",T["undo"],T["extras"],scene_undo),("extras",T["extras"],T["outro"],scene_extras),("outro",T["outro"],T["total"],scene_outro)]

def wrap_cn(s,maxc=38):
    if not s: return []
    if len(s)<=maxc: return [s]
    cut=len(s)//2; best=cut; bestdist=99
    for i,ch in enumerate(s):
        if ch in "，。；：、？！": 
            if abs(i-cut)<bestdist and 12<=i<=len(s)-8: best=i+1; bestdist=abs(i-cut)
    return [s[:best].strip(),s[best:].strip()]

def draw_subs(im,t):
    s=""
    for a,b,x in subs:
        if a<=t<b: s=x; break
    if not s: return
    lines=wrap_cn(s,36); d=ImageDraw.Draw(im,"RGBA")
    h=28+42*len(lines); y0=878-h-10
    rr(d,(88,y0,W-88,y0+h),r=17,fill=(8,12,18,224),outline=(80,92,110,210),width=2)
    d.rounded_rectangle((108,y0+15,114,y0+h-15),radius=3,fill=C_CYAN)
    for i,line in enumerate(lines):
        d.text((W//2,y0+17+i*42),line,font=font(30),fill=(250,252,255),anchor="ma")

def compose(t,cache):
    key,a,b,fn=SCENES[-1]
    for sc in SCENES:
        if sc[1]<=t<sc[2]: key,a,b,fn=sc; break
    if key not in cache: cache[key]=fn()
    im=cache[key].copy(); d=ImageDraw.Draw(im,"RGBA")
    local=t-a
    if local<0.32:
        ov=Image.new("RGBA",(W,H),(0,0,0,int(255*(1-local/0.32)))); im=Image.alpha_composite(im.convert("RGBA"),ov).convert("RGB")
    draw_subs(im,t)
    # slim progress bar at bottom
    d=ImageDraw.Draw(im,"RGBA"); d.rectangle((0,888,W,900),fill=(11,14,19,255)); p=max(0,min(1,t/T["total"])); d.rounded_rectangle((0,888,int(W*p),900),radius=0,fill=C_CYAN)
    for k in list(T.values())[:-1]:
        x=int(W*k/T["total"]); d.line((x,884,x,900),fill=(152,185,219,255),width=1)
    # fade start/end
    fade=0.0
    if t<0.5: fade=1-t/0.5
    if t>T["total"]-0.7: fade=(t-(T["total"]-0.7))/0.7
    if fade>0:
        ov=Image.new("RGBA",(W,H),(0,0,0,int(255*max(0,min(1,fade))))); im=Image.alpha_composite(im.convert("RGBA"),ov).convert("RGB")
    # tiny brand top right
    d=ImageDraw.Draw(im,"RGBA"); d.text((1528,56),"EAGLE 纹理工作台",font=font(20,True),fill=(150,164,184),anchor="ra")
    return im

def make_audio(path,dur):
    sr=44100; n=int(dur*sr); t=np.arange(n)/sr; s=np.zeros(n)
    chords=[(130.81,196.0,261.63,329.63),(110.0,164.81,220.0,293.66),(146.83,220.0,293.66,369.99),(98.0,146.83,196.0,246.94)]
    seg=4.0
    for k in range(int(dur/seg)+1):
        st=k*seg; en=min(dur,st+seg); i0=int(st*sr); i1=min(n,int(en*sr))
        if i1<=i0: continue
        tt=t[i0:i1]-st; env=np.clip(np.minimum(tt/0.7,np.minimum((seg-tt)/0.7,1)),0,1)
        ch=chords[k%len(chords)]; tone=np.zeros_like(tt)
        for f in ch:
            tone+=np.sin(2*np.pi*f*tt)*0.052
            tone+=np.sin(2*np.pi*f*2.003*tt)*0.012
        s[i0:i1]+=tone*env
    # warm, bright little plucks every quarter-beat-ish, user-friendly gentle groove
    notes=[523.25,659.25,783.99,659.25,587.33,783.99,880.0,783.99]
    for k in range(int(dur/0.375)):
        st=k*0.375; i0=int(st*sr); length=int(0.34*sr); i1=min(n,i0+length)
        if i1<=i0: continue
        tt=np.arange(i1-i0)/sr; f=notes[k%len(notes)]
        env=np.exp(-tt*10.0)*np.minimum(tt/0.006,1)
        # every 4 steps a soft low warmth
        s[i0:i1]+=np.sin(2*np.pi*f*tt)*0.024*env
    # light soft kick/click every 0.75s? subtle
    for k in range(int(dur/0.75)):
        st=k*0.75; i0=int(st*sr); length=int(0.14*sr); i1=min(n,i0+length)
        tt=np.arange(i1-i0)/sr
        s[i0:i1]+=np.sin(2*np.pi*(82-38*tt)*tt)*0.04*np.exp(-tt*28)*np.minimum(tt/0.005,1)
    s*=(0.86+0.14*np.sin(2*np.pi*0.09*t))
    s*=np.clip(t/1.2,0,1)*np.clip((dur-t)/1.8,0,1)
    s=np.clip(s,-0.85,0.85); pcm=(s*32767).astype(np.int16)
    with wave.open(str(path),"w") as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(sr); w.writeframes(pcm.tobytes())

def write_srt(path):
    def fmt(x):
        ms=int(round(x*1000)); hh=ms//3600000; ms%=3600000; mm=ms//60000; ms%=60000; ss=ms//1000; ms%=1000
        return f"{hh:02d}:{mm:02d}:{ss:02d},{ms:03d}"
    lines=[]; idx=0
    for a,b,s in subs:
        if not s: continue
        idx+=1; lines += [str(idx),f"{fmt(a)} --> {fmt(b)}",s,""]
    path.write_text("\n".join(lines),encoding="utf-8-sig")

def write_chapters(path):
    titles={"intro":"开场：把 Eagle 的好纹理直接穿到模型上","before":"演示案例：一颗还没贴图的小球","open":"第一步：从材质入口打开工作台","color":"第二步：按颜色找到蓝色能量纹理","trial":"第三步：点选卡片，实时试贴到小球","change":"效果对照：原来 vs 试贴后","restore":"第四步：一键恢复原样","apply1":"第五步：导入并应用","apply2":"应用之后：模型与材质都真正更新","undo":"Ctrl+Z：一步撤回","extras":"更多顺手操作：筛选、密度、搜索","outro":"结束：把时间留给创作"}
    lines=[]
    for k,a,b,_ in SCENES:
        ms=int(a*1000); hh=ms//3600000; ms%=3600000; mm=ms//60000; ms%=60000; ss=ms//1000; ms%=1000
        lines.append(f"{hh:02d}:{mm:02d}:{ss:02d}.{ms:03d}  {titles[k]}")
    path.write_text("\n".join(lines)+"\n",encoding="utf-8")

def render(mode,out=None):
    write_srt(OUT/"EAGLE纹理工作台_用户演示字幕.srt"); write_chapters(OUT/"chapters.txt")
    cache={}
    if mode=="preview":
        for sec in [1.0,7.0,15.0,24.0,34.0,42.0,51.0,58.0,66.0,73.0,80.5,86.0]:
            compose(sec,cache).save(OUT/f"preview_{sec:04.1f}.png")
        return
    audio=TMP/"user_demo_audio.wav"
    if not audio.exists(): make_audio(audio,T["total"])
    cmd=[str(FFMPEG),"-y","-hide_banner","-loglevel","error","-f","rawvideo","-pix_fmt","rgb24","-s",f"{W}x{H}","-r",str(FPS),"-i","-","-i",str(audio),"-c:v","libx264","-preset","medium","-crf","20","-pix_fmt","yuv420p","-c:a","aac","-b:a","128k","-shortest","-movflags","+faststart",str(out)]
    p=subprocess.Popen(cmd,stdin=subprocess.PIPE); total=int(T["total"]*FPS); t0=time.time()
    for i in range(total):
        p.stdin.write(compose(i/FPS,cache).tobytes())
        if i%150==0: print(f"frame {i}/{total}",flush=True)
    p.stdin.close(); rc=p.wait(); print("rc",rc,"sec",round(time.time()-t0,1),flush=True)
    if rc: raise SystemExit(rc)

if __name__=="__main__":
    mode=sys.argv[1] if len(sys.argv)>1 else "preview"
    render(mode, sys.argv[2] if len(sys.argv)>2 else None)
