# 极简 kanim 渲染：读游戏的 build / anim 二进制，把某一帧画成图，用来离线对位、出预览（不进游戏）。
# 帧可以带 img（直接给图）代替图集坐标，用来把自己画的部件套到原版骨架上。
import struct, numpy as np
from PIL import Image
def _rd(b):
    o=[0]
    def i():
        v=struct.unpack_from('<i',b,o[0])[0]; o[0]+=4; return v
    def f():
        v=struct.unpack_from('<f',b,o[0])[0]; o[0]+=4; return v
    def s():
        n=i(); v=b[o[0]:o[0]+n].decode(); o[0]+=n; return v
    return i,f,s,o
def build(p):
    b=open(p,'rb').read(); i,f,s,o=_rd(b); o[0]=4
    ver=i(); ns=i(); nf=i(); name=s(); syms={}
    for _ in range(ns):
        h=i(); path=i() if ver>9 else 0; col=i(); fl=i(); n=i(); fr=[]
        for _ in range(n):
            fn=i(); dur=i(); bi=i(); x,y,w,hh=f(),f(),f(),f(); u=[f() for _ in range(4)]
            fr.append(dict(fn=fn,dur=dur,x=x,y=y,w=w,h=hh,uv=u))
        syms[h]=fr
    nh=i(); names={}
    for _ in range(nh):
        hh=i(); names[hh]=s()
    return {names.get(h,str(h)):v for h,v in syms.items()}
def anim(p):
    b=open(p,'rb').read(); i,f,s,o=_rd(b); o[0]=4
    ver=i(); ne=i(); nf=i(); na=i(); out={}
    for _ in range(na):
        name=s(); h=i(); rate=f(); n=i(); frames=[]
        for _ in range(n):
            x,y,w,hh=f(),f(),f(),f(); m=i(); els=[]
            for _ in range(m):
                sym=i(); fr=i(); fold=i(); fl=i(); a,bb,g,r=f(),f(),f(),f(); mat=[f() for _ in range(6)]; order=f()
                els.append(dict(sym=sym,fr=fr,a=a,m=mat,order=order))
            frames.append(els)
        out[name]=frames
    mx=i(); nh=i(); names={}
    for _ in range(nh):
        hh=i(); names[hh]=s()
    for fr in out.values():
        for els in fr:
            for e in els: e['sym']=names.get(e['sym'],str(e['sym']))
    return out
def render(canvas, layers, scale=0.5, origin=(0,0), hidden=()):
    """layers: [(build, atlas Image, elements)]，按传入顺序叠（先传的在下面）。origin：kanim (0,0) 在画布上的位置。"""
    for bld, atlas, els in layers:
        W,H=atlas.size if atlas is not None else (1,1)
        for e in reversed(els):
            if e['a']<=0 or e['sym'] in hidden or e['sym'] not in bld: continue
            frs=[x for x in bld[e['sym']] if x['fn']<=e['fr']<x['fn']+max(1,x['dur'])] or [x for x in bld[e['sym']] if x['fn']==e['fr']]
            if not frs: continue
            fr=frs[0]
            if 'img' in fr:
                crop=fr['img']
            else:
                u1,v1,u2,v2=fr['uv']
                crop=atlas.crop((round(u1*W),round(v1*H),round(u2*W),round(v2*H)))
            if crop.width==0 or crop.height==0: continue
            crop=crop.resize((max(1,round(fr['w'])),max(1,round(fr['h']))))
            a,b,c,d,tx,ty=e['m']
            # 局部点 (lx,ly)：图片左上角 = (x-w/2, y-h/2)，y 向下
            # 世界：X = a*lx + c*ly + tx, Y = b*lx + d*ly + ty（kanim 里 y 向下）
            # 画布：px = ox + X*scale, py = oy + Y*scale
            M=np.array([[a*scale,c*scale],[b*scale,d*scale]])
            off=np.array([origin[0]+tx*scale, origin[1]+ty*scale]) + M@np.array([fr['x']-fr['w']/2, fr['y']-fr['h']/2])
            try: Mi=np.linalg.inv(M)
            except np.linalg.LinAlgError: continue
            # 输出像素 p → 源 q = Mi (p - off)
            co=-Mi@off
            img=crop.convert('RGBA').transform(canvas.size, Image.AFFINE, (Mi[0,0],Mi[0,1],co[0],Mi[1,0],Mi[1,1],co[1]), resample=Image.BILINEAR)
            if e['a']<1:
                arr=np.array(img); arr[...,3]=(arr[...,3]*e['a']).astype(np.uint8); img=Image.fromarray(arr)
            canvas.alpha_composite(img)
    return canvas
