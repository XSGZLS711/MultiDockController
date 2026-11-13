"""big zoom on the screen-left arm: wz.py out.png name:f,..."""
import rig4 as R, sys
from PIL import Image, ImageDraw
spec=[(a.split(':')[0],int(a.split(':')[1])) for a in sys.argv[2].split(',')]; ts=[]
for n,f in spec:
    t=[e for e in R.ia[n][f] if e['sym']=='torso' and e['a']>0][0]['m']
    px,py=164*R.S+t[4]*0.5*R.S,293*R.S+t[5]*0.5*R.S
    c=R.frame(n,f).crop((int(px-300),int(py-260),int(px+300),int(py+60))).resize((900,480),Image.LANCZOS)
    ImageDraw.Draw(c).text((6,6),f'{n} {f}',fill='yellow'); ts.append(c)
s=Image.new('RGB',(900,480*len(ts))); [s.paste(t.convert('RGB'),(0,i*480)) for i,t in enumerate(ts)]; s.save(sys.argv[1])
