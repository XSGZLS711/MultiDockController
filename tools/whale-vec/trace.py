# 把设计稿 G13（docs/art-preview/rig3/G13-body34.png）里的头按颜色分块，逐块描成矢量多边形，生成 head_g13.js。
#   python3 trace.py        （在 tools/whale-vec 目录下运行；需要 opencv-python-headless、numpy、scipy）
# 做法：放大 4 倍 → 按颜色把每个像素归到 墨线/头发/皮肤/白/蓝/其他 → 取连通块 → 轮廓平滑后化简成多边形。
# 墨线也是一层填色，所以线的粗细和设计稿一致。眼睛的虹膜、瞳孔、高光用拟合出来的椭圆，保证干净。
# 下面按编号取的连通块（comp(HAIR,5) 之类）是对这张图数出来的，换图要重新对一遍。
import cv2, numpy as np, json, os, math
from scipy import ndimage as ndi
HERE=os.path.dirname(os.path.abspath(__file__))
im=cv2.imread(os.path.join(HERE,'../../docs/art-preview/rig3/G13-body34.png'))

# ---------- 1. 按颜色分类 ----------
X0,Y0,X1,Y1=60,60,480,500; S=4
c=im[Y0:Y1,X0:X1]
c=cv2.resize(c,None,fx=S,fy=S,interpolation=cv2.INTER_CUBIC)
c=cv2.bilateralFilter(c,9,40,5)
b,g,r=[c[...,i].astype(int) for i in range(3)]
mx=np.maximum(np.maximum(r,g),b); mn=np.minimum(np.minimum(r,g),b)
cls=np.zeros(c.shape[:2],np.uint8)
GREEN=1;INK=2;HAIR=3;SKIN=4;WHITE=5;BLUE=6;OTHER=7
green=(g>150)&(r<120)&(b<120)
ink=(mx<75)&~green
white=(mn>205)&(r-b<22)&~green
skin=(r>190)&(g>140)&(b>120)&(r-b>=22)&~white
hair=(~green)&(~ink)&(b>r+20)&(mx<150)&(b-r<95)
blue=(~green)&(~ink)&(~hair)&(b>r+40)&~white
cls[green]=GREEN; cls[ink]=INK; cls[hair]=HAIR; cls[skin]=SKIN; cls[white]=WHITE; cls[blue&(cls==0)]=BLUE
cls[cls==0]=OTHER

# ---------- 2. 小碎块并到邻居 ----------
def clean(cls, minarea=260):
    out=cls.copy()
    for k in range(2,8):
        lab,n=ndi.label(out==k)
        if n==0: continue
        ar=ndi.sum(np.ones_like(lab),lab,range(1,n+1))
        small=np.isin(lab,[i+1 for i,a in enumerate(ar) if a<minarea])
        out[small]=0
    # OTHER 细边：开运算后消失的归零
    oth=(out==7); keep=cv2.morphologyEx(oth.astype(np.uint8),cv2.MORPH_OPEN,np.ones((7,7),np.uint8))>0
    keep=cv2.dilate(keep.astype(np.uint8),np.ones((9,9),np.uint8))>0
    out[oth&~keep]=0
    # 0 的像素取最近的非 0 类
    d,idx=ndi.distance_transform_edt(out==0,return_indices=True)
    out=out[idx[0],idx[1]]
    return out
cls=clean(cls); img=c

# ---------- 3. 描轮廓 ----------
H,W=cls.shape
PXU=1.85; OX,OY=300.0,466.0
def U(x,y): return ((x/S+X0-OX)/PXU, -3-(OY-(y/S+Y0))/PXU)
INK,HAIR,SKIN,WHITE,BLUE,OTH=2,3,4,5,6,7
lab={k:ndi.label(cls==k)[0] for k in (HAIR,SKIN,WHITE,BLUE,OTH)}
def comp(k,*ids): return np.isin(lab[k],ids)
def at(k,x,y):   # 取包含 (x,y) 的那一块
    i=lab[k][y,x]; assert i>0,(k,x,y); return lab[k]==i
ink=cls==INK
def dil(m,r): return cv2.dilate(m.astype(np.uint8),cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*r+1,2*r+1)))>0
def close(m,r): return cv2.morphologyEx(m.astype(np.uint8),cv2.MORPH_CLOSE,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*r+1,2*r+1)))>0
def fill(m): return ndi.binary_fill_holes(m)
def box(x0,y0,x1,y1):
    m=np.zeros((H,W),bool); m[y0:y1,x0:x1]=True; return m
def color(m):
    px=img[m]; b,g,r=np.median(px,axis=0); return '#%02x%02x%02x'%(int(r),int(g),int(b))
def smooth(c,sig):
    c=c.astype(float); n=len(c)
    if n<8: return c
    k=int(sig*3)+1; xs=np.arange(-k,k+1); w=np.exp(-xs*xs/(2*sig*sig)); w/=w.sum()
    out=np.zeros_like(c)
    for d,wt in zip(xs,w): out+=wt*np.roll(c,-d,axis=0)
    return out
def polys(m,sig=3.2,eps=0.45,minarea=60):
    m=m.astype(np.uint8)
    cs,hier=cv2.findContours(m,cv2.RETR_CCOMP,cv2.CHAIN_APPROX_NONE)
    out=[]
    for c in cs:
        if cv2.contourArea(c)<minarea: continue
        p=smooth(c[:,0,:],sig)
        p=cv2.approxPolyDP(p.astype(np.float32).reshape(-1,1,2),eps,True)[:,0,:]
        out.append([[round(float(v),2) for v in U(x+0.5,y+0.5)] for x,y in p])
    return out
P={}
def add(piece,c,m,**kw):
    ps=polys(m,**kw)
    if ps: P.setdefault(piece,[]).append({'c':c,'p':ps})
def ring(m,r=21): return (dil(m,r)&ink)|m

# ---------- 头饰 ----------
aho=comp(HAIR,1)
add('ahoge','ink',ring(aho)&~box(0,505,W,H)); add('ahoge','hair',aho)
bandW=[comp(WHITE,1,2,3,4,5)]
band=np.zeros((H,W),bool)
for m in bandW: band|=m
bandAll=fill(close(band|((cls==OTH)|(cls==HAIR)|(cls==BLUE))&dil(band,6)&box(380,340,1400,790),5))&~aho&~comp(HAIR,5)
add('band','ink',ring(bandAll)&box(360,330,1420,800))
add('band','#ffffff',bandAll)
bo=(cls==OTH)&bandAll
add('band','#c9cdea',bo,minarea=120)
bl=((cls==HAIR)|(cls==BLUE))&bandAll
add('band','#8f9bd0',bl,minarea=120)
for nm,bx in (('finN',box(100,700,500,960)),('finF',box(1415,680,1650,885))):
    f=((cls==BLUE)|(cls==WHITE)|(cls==OTH))&bx
    f=fill(close(f,4))
    l,n=ndi.label(f); f=l==(np.argmax(ndi.sum(f,l,range(1,n+1)))+1)
    add(nm,'ink',ring(f)&dil(bx,24)); 
    base=color((cls==BLUE)&f); add(nm,base,f)
    # 鳍上面偏亮/偏暗的蓝、白色波纹、紫色
    hsv=cv2.cvtColor(img,cv2.COLOR_BGR2HSV)
    bm=(cls==BLUE)&f
    lite=bm&(hsv[...,2]>np.percentile(hsv[...,2][bm],60))&(hsv[...,1]<np.percentile(hsv[...,1][bm],45))
    add(nm,color(lite) if lite.sum()>200 else base,close(lite,3),minarea=300)
    add(nm,'#c3a8f4',(cls==OTH)&f,minarea=150)
    add(nm,'#ffffff',(cls==WHITE)&f,minarea=150)

# ---------- 头发 ----------
h5=comp(HAIR,5)
back=h5|comp(HAIR,6,9,10,13,14)
cut=box(0,0,W,1712)
HC=color(h5)
backInk=ring(back,20)&cut
add('back','ink',fill(close(backInk,3))&~fill(close(comp(SKIN,3,4),30)) | backInk)
add('back','hair',back&cut)
add('front','ink',ring(h5,20)); add('front','hair',h5)

# ---------- 脸、耳朵 ----------
eyeN=box(722,1085,1065,1412); eyeF=box(1222,1095,1412,1385)
skin=comp(SKIN,1,2,3,4)
cand=((cls==WHITE)|(cls==OTH)|(cls==SKIN))&box(700,880,1425,1623)&~comp(WHITE,31,33)
face=fill(close(skin|cand|((eyeN|eyeF)&(cls!=HAIR)&~dil(cls==HAIR,14)),16))
face&=~(cls==1)
l,n=ndi.label(face); ar=ndi.sum(face,l,range(1,n+1)); face=np.isin(l,[i+1 for i,a_ in enumerate(ar) if a_>200])
add('face','ink',dil(face,17)&~(cls==1),sig=6); add('face','skin',face,sig=5)
ear=fill(close(comp(SKIN,5)|((cls==WHITE)|(cls==OTH))&box(410,1245,560,1500),5))
add('ear','ink',dil(ear,17)&~(cls==1),sig=6); add('ear','skin',ear,sig=5)
add('ear','#f3a79c',(cls==OTH)&box(440,1290,530,1350),minarea=100)

# ---------- 眼睛 ----------
def ell(e,grow=0,sx=1,sy=1,dx=0,dy=0):
    (cx,cy),(w,h),ang=e
    m=np.zeros((H,W),np.uint8)
    cv2.ellipse(m,((cx+dx,cy+dy),(max(w*sx+2*grow,1),max(h*sy+2*grow,1)),ang),1,-1,cv2.LINE_8)
    return m>0
def fit(m):
    cs,_=cv2.findContours(m.astype(np.uint8),cv2.RETR_EXTERNAL,cv2.CHAIN_APPROX_NONE)
    return cv2.fitEllipse(max(cs,key=cv2.contourArea))
gray=cv2.GaussianBlur(cv2.cvtColor(img,cv2.COLOR_BGR2GRAY).astype(float),(0,0),2)
for nm,bx,wid,bid,hid in (('eyeN',eyeN,19,8,22),('eyeF',eyeF,18,7,20)):
    ib=comp(BLUE,bid)
    iris0=fill(close(ib|(((cls==HAIR)|(cls==WHITE)|(cls==INK))&dil(ib,7)&~dil(~fill(close(ib,25)),9)),5))
    E=fit(fill(close(ib,25)))
    iris=ell(E)
    outline=ell(E,grow=12.5)
    ew=cv2.morphologyEx(comp(WHITE,wid).astype(np.uint8),cv2.MORPH_OPEN,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(15,15)))>0
    ew=fill(close(ew|ell(E,grow=5),6))&~dil(cls==HAIR,6)
    l,n=ndi.label(ew&~outline); ar=ndi.sum(ew,l,range(1,n+1)); ew=np.isin(l,[i+1 for i,a_ in enumerate(ar) if a_>1500])|(ew&outline)
    add(nm,'ink',(ink&bx)|outline,sig=2.6)
    add(nm,'#ffffff',ew,sig=5)
    add(nm,'ink',outline,sig=1.5)
    tone=iris&ib
    Z=np.float32(gray[tone]).reshape(-1,1)
    _,labels,cent=cv2.kmeans(Z,3,None,(cv2.TERM_CRITERIA_EPS+cv2.TERM_CRITERIA_MAX_ITER,50,0.2),5,cv2.KMEANS_PP_CENTERS)
    order=np.argsort(cent[:,0]); rank=np.argsort(order)[labels[:,0]]
    tl=np.zeros((H,W),np.int8)-1; tl[tone]=rank
    cols=[color(tl==i) for i in range(3)]
    (cx,cy),(w,h),ang=E
    if w>h: w,h=h,w
    add(nm,cols[0],iris,sig=1.5)
    # 中间一档：下半部，上缘是一道向上拱的弧；最亮一档：底下的小椭圆
    ytop1=cy-h/2+0.5*h; ytop2=cy-h/2+0.73*h
    bot=cy+h/2
    def lower(ytop,wide):
        m=np.zeros((H,W),np.uint8); hh=(bot-ytop)+8
        cv2.ellipse(m,((float(cx),float(ytop+hh)),(float(w*wide),float(2*hh)),0.0),1,-1); return (m>0)&iris
    add(nm,cols[1],lower(ytop1,1.5),sig=1.5); add(nm,cols[2],lower(ytop2,0.8)&ell(E,grow=-4),sig=1.5)
    pm=fill(iris0&(cls==INK))&ell(E,grow=-14)
    l,n=ndi.label(pm); pm=l==(np.argmax(ndi.sum(pm,l,range(1,n+1)))+1)
    add(nm,'#0a1036',ell(fit(pm)),sig=1.5)
    hm=comp(WHITE,hid); add(nm,'#ffffff',ell(fit(hm),grow=1.5)&ell(E,grow=3),sig=1.5)
    add(nm,'#dc968c',(cls==OTH)&dil(bx,40)&(np.arange(H)[:,None]<cy-h/2-10)&~dil(iris,8)&~dil(cls==HAIR,12)&box(900,1050,1420,1140),minarea=120,sig=2)
    print(nm,cols,E,ytop1,ytop2)

C={'hair':HC,'skin':color(comp(SKIN,4)),'ink':color(ink&dil(h5,10))}
print(C)
def bb(name):
    pts=np.array([q for it in P[name] for poly in it['p'] for q in poly]); return [round(float(v),1) for v in (pts[:,0].min(),pts[:,1].min(),pts[:,0].max(),pts[:,1].max())]
for k in P: print(k,len(P[k]),sum(len(pl) for it in P[k] for pl in it['p']),bb(k))
for nm,(x,y) in {'ahogeRoot':(955,497),'mouthL':(1068,1480),'mouthR':(1210,1480),'mouthBot':(1135,1503),'mole':(1220,1332)}.items(): print(nm,[round(v,1) for v in U(x,y)])
open(os.path.join(HERE,'head_g13.js'),'w').write("'use strict';\n// 由 trace.py 从设计稿 G13 的头逐块描出来的矢量形状（头的局部坐标：原点 = 脖子根，y 向上为负）。不要手改，改 trace.py 重新生成。\nconst G13 = "+json.dumps({'C':C,'P':P},separators=(',',':'))+";\n")

# ====================================================================
# 手：设计稿 G7-hands.png 里的 10 只手，对应原版 hand_paint 的 10 个帧号（手型和原版一一对应）。
# 每只手按原版那一帧的尺寸和枢轴摆进手的局部坐标（原点 = 手腕关节），所以直接套原版每帧的变换就行。
# VF = 原版 hand_paint 各帧的 (中心 x, 中心 y, 宽, 高)，单位是 kanim 单位，取自 motion.json 的符号表。
# ====================================================================
HAND_KS = 0.72
VF = {0: (2.0, 16.45, 66, 50), 1: (3.38, 14.6, 47, 51), 2: (6.6, 16.35, 49, 53), 10: (2.6, 11.77, 52, 42), 11: (3.3, 10.99, 53, 44), 12: (-3.67, 12.75, 51, 45),
      20: (-1.55, 8.92, 62, 46), 22: (2.95, 15.2, 58, 40), 52: (7.28, 15.79, 65, 57), 61: (5.02, 18.48, 61, 62)}
HB = [(105,137,305,295),(508,143,641,302),(852,136,1006,304),(1213,158,1363,282),(1579,154,1740,286),(130,565,287,703),(473,573,673,710),(838,582,1029,692),(1200,525,1392,723),(1575,538,1746,730)]
g7=cv2.imread(os.path.join(HERE,'../../docs/art-preview/rig3/G7-hands.png'))
HS=4; PAD=3; HANDS={}
for n,(x0,y0,x1,y1) in zip([0,1,2,10,11,12,20,22,52,61],HB):
    c=g7[y0-PAD:y1+PAD,x0-PAD:x1+PAD]; imw,imh=c.shape[1],c.shape[0]
    c=cv2.resize(c,None,fx=HS,fy=HS,interpolation=cv2.INTER_CUBIC); c=cv2.bilateralFilter(c,9,40,5)
    b,g,r=[c[...,i].astype(int) for i in range(3)]
    green=(g>150)&(r<120)&(b<120); dark=(np.maximum(np.maximum(r,g),b)<110)&~green
    l,k=ndi.label(~green); sil=l==(np.argmax(ndi.sum(~green,l,range(1,k+1)))+1); sil=ndi.binary_fill_holes(sil)
    skin=sil&~dark
    cx,cy,vw,vh=VF[n]; sc=math.sqrt(vw*vh/(imw*imh))      # 先按原版那一帧的面积对齐，再以手腕关节为中心整体缩到 HAND_KS
    def UH(x,y,cx=cx,cy=cy,sc=sc,imw=imw,imh=imh): return ((cx+(x/HS-imw/2)*sc)*HAND_KS, (cy+(y/HS-imh/2)*sc)*HAND_KS)
    def hp(m,sig=3.0):
        out=[]
        cs,_=cv2.findContours(m.astype(np.uint8),cv2.RETR_CCOMP,cv2.CHAIN_APPROX_NONE)
        for q in cs:
            if cv2.contourArea(q)<80: continue
            p=smooth(q[:,0,:],sig); p=cv2.approxPolyDP(p.astype(np.float32).reshape(-1,1,2),0.45,True)[:,0,:]
            out.append([[round(float(v),2) for v in UH(x+0.5,y+0.5)] for x,y in p])
        return out
    HANDS[n]=[{'c':'ink','p':hp(sil)},{'c':'skin','p':hp(skin)}]
    # 手腕那一头（原点附近、垂直于手臂方向）的宽度，接手臂时要对上
    ys,xs=np.nonzero(sil); ux,uy=UH(xs,ys)
    top=uy<uy.min()+3
    print('hand',n,'bbox x %.1f..%.1f y %.1f..%.1f'%(ux.min(),ux.max(),uy.min(),uy.max()),'wrist end: x %.1f..%.1f (width %.1f)'%(ux[top].min(),ux[top].max(),ux[top].max()-ux[top].min()))
open(os.path.join(HERE,'hands_g7.js'),'w').write("'use strict';\n// 由 trace.py 从设计稿 G7-hands 描出来的 10 种手型，键 = 原版 hand_paint 的帧号（手的局部坐标：原点 = 手腕关节）。不要手改。\nconst G7_HANDS = "+json.dumps(HANDS,separators=(',',':'))+";\n")
