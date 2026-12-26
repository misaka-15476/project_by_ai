"""Pack enemy sprite frames. Run from repository root with Pillow and numpy."""
from pathlib import Path
import re, uuid
import numpy as np
from PIL import Image,ImageFilter
assets=Path('ChronoEchoUnity/Assets')
dest=assets/'Resources/Art/Sliced/Enemies'
dest.mkdir(exist_ok=True)
meta=(dest.parent/'V03/Hammer_Guard_0_0.png.meta').read_text().replace('textureType: 8','textureType: 0').replace('spriteMode: 1','spriteMode: 0')
qc=Path('Playtests/EnemyArt')
qc.mkdir(exist_ok=True,parents=True)
report=['sheet,frame,x,y,w,h,edgePixels']
def cuts(count):
    result=[0]
    for k in (512,1024,1536):
        cost=np.convolve(count[k-65:k+66],np.ones(9),mode='valid')
        result.append(k-61+int(np.argmin(cost+abs(np.arange(-61,62))*.01)))
    return result+[2048]
for name,n in dict(Archon=10,Hammer=6,Jammer=4,Relay=4,Shield=6,Stalker=8,Turret=4,Zhou=10).items():
    out=Image.new('RGBA',(2048,128*n))
    for i in range(n):
        key=f'{name}_{i+1:02}'
        im=Image.open(assets/f'Scripts/Core/Enemies/{name}/{key}.jpg').convert('RGB')
        assert im.size==(2048,2048)
        r,g,b=np.asarray(im,dtype=np.int16).transpose(2,0,1)
        mask=(np.minimum(r,b)-g<48)&((r+b<390)|(g>100))
        alpha=Image.fromarray(mask.astype('uint8')*255).filter(ImageFilter.MedianFilter(3))
        im.putalpha(alpha)
        a=np.asarray(alpha)>0
        ys=cuts(a.sum(1))
        issues=[]
        for row,(top,end) in enumerate(zip(ys,ys[1:])):
            xs=cuts(a[top:end].sum(0))
            for col,(x,right) in enumerate(zip(xs,xs[1:])):
                f=row*4+col
                m=a[top:end,x:right]
                edge=int(m[[0,-1]].sum()+m[:,[0,-1]].sum())
                if edge>5: issues.append((f+1,edge))
                xx=np.where(m.sum(0)>3)[0]; yy=np.where(m.sum(1)>3)[0]
                left,up=x+xx[0],top+yy[0]
                tile=im.crop((left,up,x+xx[-1]+1,top+yy[-1]+1))
                w,h=tile.size
                report.append(f'{key},{f+1},{left},{up},{w},{h},{edge}')
                scale=min(.234,126/max(w,h))
                tile=tile.resize((round(w*scale),round(h*scale)),Image.Resampling.LANCZOS)
                middle=name=='Jammer' or key=='Archon_10' or (key=='Zhou_06' and f>=12)
                out.paste(tile,(128*f+(128-tile.width)//2,128*i+((128-tile.height)//2 if middle else 126-tile.height)))
        if issues:print(key,issues)
    file=dest/(name+'.png')
    out.save(file)
    file.with_suffix('.png.meta').write_text(re.sub('guid: [a-f0-9]+','guid: '+uuid.uuid5(uuid.NAMESPACE_URL,file.as_posix()).hex,meta,count=1))
    preview=Image.new('RGB',out.size,'#263643')
    preview.paste(out,mask=out)
    preview.resize((896,n*56)).save(qc/(name+'.png'))
(qc/'qc.csv').write_text('\n'.join(report))

# Flag cross-sheet pose reuse for human review. Color-only pulses can be valid.
rows=['actor,sheetA,rowA,sheetB,rowB,relativeSilhouetteDifference']
for file in sorted(dest.glob('*.png')):
    atlas=np.asarray(Image.open(file))
    frames=atlas.reshape(-1,128,16,128,4).transpose(0,2,1,3,4)
    masks=(frames[...,3]>128).reshape(len(frames)*4,-1).astype('float32')
    area=masks.sum(axis=1)
    assert (area>0).all(),file
    delta=(area[:,None]+area-2*(masks@masks.T))/area[:,None]
    for (i,j),score in np.ndenumerate(delta):
        if i//4>j//4 and score<.05:
            rows.append(f'{file.stem},{i//4+1},{i%4+1},{j//4+1},{j%4+1},{score:.4f}')
(qc/'similar.csv').write_text('\n'.join(rows))
