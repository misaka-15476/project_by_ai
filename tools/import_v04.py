from pathlib import Path
from PIL import Image
import imageio_ffmpeg, subprocess
from slice_atlases import remove_magenta_chroma_key
root=Path(__file__).resolve().parents[1]
res=root/'ChronoEchoUnity/Assets/Resources'
out=res/'Art/Sliced/V04'
out.mkdir(parents=True,exist_ok=True)
sheet=Image.new('RGB',(600,700),'#141824')
i=0
for p in sorted((root/'art_raw/v0.4').glob('*.jpg')):
    im=Image.open(p)
    assert im.size==(1248,832)
    rows=4
    w,h=im.width//6,im.height//rows
    im,_=remove_magenta_chroma_key(im,dark_edges=True)
    for r in range(rows):
        for c in range(6):
            f=im.crop((c*w,r*h,(c+1)*w,(r+1)*h))
            assert f.getbbox() or (p.stem,r,c)==("Threat_Signs",3,5)
            f.save(out/f'{p.stem}_{r}_{c}.png')
            f.thumbnail((50,50))
            sheet.paste(f,(i%12*50,i//12*50),f)
            i+=1
print(i)
(root/'art_raw/_QC').mkdir(exist_ok=True)
sheet.save(root/'art_raw/_QC/v04.png')
raw=root/'audio_raw/v0.4'
assert i==168
for p in raw.rglob("*.mp4"):
    dest=res/"Audio/BGM"/(p.stem+".ogg")
    ff=imageio_ffmpeg.get_ffmpeg_exe()
    subprocess.run([ff,"-y","-loglevel","error","-i",str(p),"-map","0:a:0","-map_metadata","-1","-af","volume=-2dB","-ar","48000","-c:a","libvorbis","-q:a","6",str(dest)],check=True)
    stats=subprocess.run([ff,"-i",str(dest),"-af","volumedetect","-f","null","-"],capture_output=True,check=True).stderr.decode(errors="replace")
    print(p.stem,[x for x in stats.splitlines() if "Duration:" in x or "_volume:" in x])
