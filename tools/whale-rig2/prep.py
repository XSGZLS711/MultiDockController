"""Set up a working folder for the retarget preview.

Usage (from the repo root, with the scratch branch fetched):
    git fetch origin +scratch/vanilla-motion-ref:refs/remotes/origin/scratch/vanilla-motion-ref
    python3 tools/whale-rig2/prep.py /path/to/work

Creates:
    work/vm/scratch/vanilla-motion/   motion.json and symbols/ from the scratch branch (vanilla reference, never shipped)
    work/rig2/                        the scripts, art/ (R1..R7) and k/ (keyed RGBA)
Then, inside work/rig2:
    HEAD_K=1.6 python3 build2.py                      # cut parts into p/
    python3 play2.py out working_pre,working_loop_1,working_loop_5,working_loop_3,working_pst
    ffmpeg -framerate 30 -i out/f%04d.png -vf scale=882:-2 -c:v libx264 -pix_fmt yuv420p preview.mp4
Needs: pillow, numpy, scipy.
"""
import os, shutil, subprocess, sys, glob
from PIL import Image

here = os.path.dirname(os.path.abspath(__file__))
repo = os.path.abspath(os.path.join(here, '..', '..'))
work = os.path.abspath(sys.argv[1])
rig = os.path.join(work, 'rig2'); vm = os.path.join(work, 'vm')
os.makedirs(os.path.join(rig, 'art'), exist_ok=True); os.makedirs(os.path.join(rig, 'k'), exist_ok=True); os.makedirs(vm, exist_ok=True)
subprocess.check_call(['git', '--work-tree=' + vm, 'checkout', 'origin/scratch/vanilla-motion-ref', '--', 'scratch/vanilla-motion'], cwd=repo)
subprocess.check_call(['git', 'reset', '-q'], cwd=repo)
for f in glob.glob(os.path.join(here, '*.py')): shutil.copy(f, rig)
sys.path.insert(0, here)
from key import key_green
for f in sorted(glob.glob(os.path.join(repo, 'docs/art-preview/rig2/R*.png'))):
    shutil.copy(f, os.path.join(rig, 'art'))
    key_green(Image.open(f).convert('RGB')).save(os.path.join(rig, 'k', os.path.basename(f)))
print('ready:', rig)
