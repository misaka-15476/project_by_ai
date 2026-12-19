from pathlib import Path
from PIL import Image
import imageio_ffmpeg, subprocess, shutil, wave
from slice_atlases import remove_magenta_chroma_key
root=Path(__file__).resolve().parents[1]
res=root/'ChronoEchoUnity/Assets/Resources'
out=res/'Art/Sliced/V03'
out.mkdir(parents=True,exist_ok=True)
sheet=Image.new('RGB',(900,750),'#141824')
i=0
for p in sorted((root/'art_raw/v0.3').glob('*.jpg')):
    im=Image.open(p)
    rows=4 if im.width==1248 else 3
    w,h=im.width//6,im.height//rows
    im,_=remove_magenta_chroma_key(im,dark_edges=True)
    for r in range(rows):
        for c in range(6):
            f=im.crop((c*w,r*h,(c+1)*w,(r+1)*h))
            if not f.getbbox():print('empty',p.stem,r,c)
            f.save(out/f'{p.stem}_{r}_{c}.png')
            f.thumbnail((50,50))
            sheet.paste(f,(i%18*50,i//18*50),f)
            i+=1
print(i)
(root/'art_raw/_QC').mkdir(exist_ok=True)
sheet.save(root/'art_raw/_QC/v03.png')
raw=root/'audio_raw/v0.3'
for p in raw.rglob('*.wav'):
    with wave.open(str(p)) as a:
        assert a.getframerate()==48000 and a.getnframes()>0
    shutil.copyfile(p,res/'Audio/SFX'/p.name)
subprocess.run([imageio_ffmpeg.get_ffmpeg_exe(),'-y','-loglevel','error','-i',str(next(raw.rglob('*.mp4'))),'-vn','-map_metadata','-1','-c:a','libvorbis','-q:a','5',str(res/'Audio/BGM/Clockwork_Dojo.ogg')],check=True)
