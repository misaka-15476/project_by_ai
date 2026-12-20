"""Import the six M1-A source assets using the project's sprite and audio pipeline."""
from pathlib import Path
import subprocess
import imageio_ffmpeg
from PIL import Image
from slice_atlases import remove_magenta_chroma_key

root = Path(__file__).resolve().parents[1]
resources = root / "ChronoEchoUnity/Assets/Resources"
out = resources / "Art/Sliced/M1"
# Measured gutters, including the cage hook above the nominal second row.
sheets = [
    ("ART-CHR-M1_BossAfter_Sheet", [0,680,1360,2040,2720], [0,765,1530],
     "Zhou0 Zhou1 Zhou2 Zhou3 Archon0 Archon1 Archon2 Archon3"),
    ("ART-CHR-M1_NpcPrologue_Sheet", [0,682,1365,2048], [0,682,1365,2048],
     "Kettle Asui Chen Gu Xiaozhou Elder Basket Tube Gear"),
    ("ART-PRP-M1_SeamGrid_Sheet", [0,584,1168,1752,2336], [0,535,1170,1752],
     "PipeOff PipeOn RedPipe Lamp Zipline Shaft Cage Bridge Valve Gate Dam Socket"),
    ("ART-UI-M1_LetterArchive", [0,2048], [0,1024,2048], "Letter Archive")
]

def slice_sheet(name, xs, ys, ids):
    with Image.open(root / "art_raw/M1-A" / (name + ".jpg")) as source:
        assert source.size == (xs[-1],ys[-1])
        sheet,_ = remove_magenta_chroma_key(source, dark_edges=True)
    cells = {}
    names = iter(ids.split())
    for top,bottom in zip(ys,ys[1:]):
        for left,right in zip(xs,xs[1:]):
            key = next(names)
            cell = sheet.crop((left,top,right,bottom))
            x,y,r,b = cell.getbbox()
            print(key, (x,y,r,b), flush=True)
            if key != "Dam":
                assert min(x,y,cell.width-r,cell.height-b) > 1, key
            cells[key] = cell.crop((x,y,r,b))
    # Keep the two sets of animation frames on a fixed baseline and scale.
    for actor in ("Zhou","Archon"):
        if actor+"0" not in cells:
            continue
        for i in range(4):
            key = actor+str(i)
            frame = cells[key]
            pad = Image.new("RGBA",(680,765))
            pad.paste(frame, ((680-frame.width)//2,704-frame.height))
            cells[key] = pad
    return cells

def main():
    sprites = {}
    for spec in sheets:
        sprites.update(slice_sheet(*spec))
    assert len(sprites) == 31
    out.mkdir(parents=True,exist_ok=True)
    qc = Image.new("RGB",(960,720),"#222936")
    for index,(key,frame) in enumerate(sprites.items()):
        frame.save(out/("M1_"+key+".png"))
        frame.thumbnail((148,112))
        qc.paste(frame,(index%6*160+80-frame.width//2,index//6*120+116-frame.height),frame)
    (root/"art_raw/_QC").mkdir(exist_ok=True)
    qc.save(root/"art_raw/_QC/M1.png")
    ff = imageio_ffmpeg.get_ffmpeg_exe()
    for name in ("Knight_TwelveLamps","Prologue_Kettle99"):
        src = root/"audio_raw/M1-A"/(name+".mp4")
        dest = resources/"Audio/BGM"/(name+".ogg")
        subprocess.run([ff,"-y","-loglevel","error","-i",str(src),"-map","0:a:0",
                        "-map_metadata","-1","-af","volume=-2dB","-ar","48000",
                        "-c:a","libvorbis","-q:a","6",str(dest)],check=True)
        result = subprocess.run([ff,"-i",str(dest),"-af","volumedetect","-f","null","-"],
                                capture_output=True,check=True)
        print(name,[line for line in result.stderr.decode(errors="replace").splitlines()
                    if "Duration:" in line or "_volume:" in line])

if __name__ == "__main__":
    main()
