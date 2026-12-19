"""Rebuild the approved v0.2 slices and audio. Requires Pillow and imageio-ffmpeg."""
from pathlib import Path
import shutil
import subprocess
import wave
import imageio_ffmpeg
from PIL import Image
from slice_atlases import remove_magenta_chroma_key

ROOT = Path(__file__).resolve().parents[1]
RES = ROOT / "ChronoEchoUnity/Assets/Resources"
ART = RES / "Art/Sliced/V02"
QC = ROOT / "art_raw/_QC"
RAW = ROOT / "audio_raw/v0.2"
TRACKS = {
    "Time_Between_Ticks": "Echoes_of_Tomorrow",
    "Brass_Escapement": "Broken_Clockwork",
    "Twelve_Bar_Siege": "Temporal_Rush",
    "Weight_of_the_Titan": "ARCHON_0",
    "The_Broken_Mainspring": "Protocol_Collapse",
}
GRIDS = {"Combat_VFX": (6,4), "Echo_VFX": (6,4), "Boss_VFX": (6,4),
         "Echo_UI": (3,2), "HUD": (4,4), "Mechanism": (4,4),
         "Tutorial": (4,3), "UI_Panel": (4,3)}


def slices():
    ART.mkdir(parents=True, exist_ok=True)
    QC.mkdir(parents=True, exist_ok=True)
    sheet = Image.new("RGB", (12*84, 12*84), "#141824")
    index = 0
    for name, (cols,rows) in GRIDS.items():
        raw = Image.open(ROOT / f"art_raw/v0.2/{name}_Master.jpg")
        cell = raw.width // cols
        if raw.size != (cell*cols,cell*rows):
            raise ValueError(name)
        keyed, _ = remove_magenta_chroma_key(raw, dark_edges=True)
        for y in range(rows):
            for x in range(cols):
                left, right = x*cell, (x+1)*cell
                if name == "Mechanism" and y < 2:
                    # The first three requested pieces arrived as one continuous plate.
                    left,right = (0,256,512,752,1024)[x:x+2]
                if name == "HUD":
                    left,right = (0,224,506,782,1024)[x:x+2]
                frame = keyed.crop((left,y*cell,right,(y+1)*cell))
                if not frame.getbbox():
                    raise ValueError((name,y,x))
                if not name.endswith("VFX"):
                    if name == "Mechanism" and y < 2:
                        frame = frame.crop((37 if left == 0 else 0, 44 if y==0 else 90,
                                            [256,256,218,272][x],241))
                        if x==3:
                            frame = frame.crop(frame.getbbox())
                    else:
                        frame = frame.crop(frame.getbbox())
                frame.save(ART / f"{name}_{y}_{x}.png")
                frame.thumbnail((80,80))
                sheet.paste(frame,((index%12)*84+(84-frame.width)//2,(index//12)*84+(84-frame.height)//2),frame)
                index += 1
    sheet.save(QC / "v02.png")
    print(index, "sprites")


def audio():
    for kind in ("BGM","SFX"):
        (RES/"Audio"/kind).mkdir(parents=True, exist_ok=True)
    for src in (RAW/"SFX").glob("*.wav"):
        with wave.open(str(src)) as wav:
            assert wav.getframerate()==48000 and wav.getnchannels()==1 and wav.getnframes()>0
        shutil.copyfile(src, RES/"Audio/SFX"/src.name)
    for src, dest in TRACKS.items():
        subprocess.run([imageio_ffmpeg.get_ffmpeg_exe(), "-loglevel","error","-y","-i",
                        str(RAW/f"BGM/{src}.mp4"),"-map","0:a:0","-vn","-map_metadata","-1",
                        "-af","afade=t=in:d=0.02,areverse,afade=t=in:d=0.18,areverse",
                        "-c:a","libvorbis","-q:a","5",str(RES/f"Audio/BGM/{dest}.ogg")],check=True)
        print(dest)


if __name__ == "__main__":
    slices()
    audio()
