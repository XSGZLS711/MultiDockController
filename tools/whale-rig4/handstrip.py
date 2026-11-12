"""hand regression: crop around each hand (hand_paint position) at high zoom. handstrip.py out.png label"""
import rig4 as R, sys
from PIL import Image, ImageDraw
spec=[('working_pre',48),('working_pre',54),('working_pre',62),('working_loop_1',10),('working_loop_1',44),('working_loop_3',21),('working_loop_5',40),('working_pst',12)]
ts=[]
for n,f in spec:
    els=R.elements(n,f); im=R.frame(n,f)
    hs=[e for e in els if e['sym']=='hand_paint']; e=min(hs,key=lambda e:e['m'][4])
    px,py=164*R.S+e['m'][4]*0.5*R.S,293*R.S+e['m'][5]*0.5*R.S
    c=im.crop((int(px-90),int(py-90),int(px+90),int(py+90))).resize((270,270),Image.LANCZOS); ImageDraw.Draw(c).text((4,4),f'{sys.argv[2]} {n[8:]} {f}',fill='yellow'); ts.append(c)
s=Image.new('RGB',(270*len(ts),270)); [s.paste(t.convert('RGB'),(i*270,0)) for i,t in enumerate(ts)]; s.save(sys.argv[1])
