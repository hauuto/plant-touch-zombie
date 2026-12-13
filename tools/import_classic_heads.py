"""Rebuild the shared head for Basic, Conehead, Buckethead, Pogo, Imp and Newspaper after import_zombie_heads.py."""
from pathlib import Path
from zipfile import ZipFile
from PIL import Image
import re, sys, json, hashlib, io, math


z=ZipFile(sys.argv[1])
assert not z.testzip()
base=Path("unity/Assets/ZombieAnimation")
rigs=base/"Rigs"
out=rigs/"HeadArt"
target=out/"Classic.asset"
folder=out/"Classic"
folder.mkdir(exist_ok=True)
def guid(p): return hashlib.md5(p.as_posix().encode()).hexdigest()
def meta(p,body):
    Path(str(p)+".meta").write_text(f"fileFormatVersion: 2\nguid: {guid(p)}\n{body}\n",newline="\n")
meta(folder,'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}')
template=(out/'Snorkel/head_blank.png.meta').read_text()
def v(x,y): return f"{{x: {x:.7g}, y: {y:.7g}}}"
def read(p): return json.loads(z.read(p))
basic,cone,bucket=[read("A/"+name+"/anchors.json") for name in ("02_basic","03_conehead","05_buckethead")]
mx,my=basic['binding']['head_center_px']
for a in [basic,cone,bucket]:
    assert a['binding']['head_center_px']==[mx,my]
def point(pair): return v(pair[0]-mx,my-pair[1])
def layer(field,file,spec):
    data=z.read(file)
    if field not in ('skull','wide'):
        assert data==z.read('B'+file[1:])
    p=folder/(field+'.png')
    pic=Image.open(io.BytesIO(data))
    assert pic.size==(512,512) and pic.mode=='RGBA'
    x,y,r,b=pic.getbbox()
    dx,dy,w,h=spec['draw_rect_xywh'][Path(file).name]
    assert w==h==512
    p.write_bytes(data)
    txt=re.sub('guid: .*','guid: '+guid(p),template)
    txt=re.sub('spriteID: .*','spriteID: '+guid(p)[:16]+'0'*16,txt)
    Path(str(p)+'.meta').write_text(txt,newline='\n')
    return f"""  {field}:
    source: {{fileID: 21300000, guid: {guid(p)}, type: 3}}
    origin: {v(x,512-b)}
    size: {v(r-x,b-y)}
    offset: {point((dx+(x+r)/2,dy+(y+b)/2))}
"""
text=(out/'Snorkel.asset').read_text().split('  m_Name:')[0]
text+='  m_Name: Classic\n  m_EditorClassIdentifier: Assembly-CSharp::PlantTouchZombie.Data.ZombieHeadArt\n'
text+=layer("skull","A/02_basic/head_blank.png",basic)+layer("wide","B/02_basic/head_blank.png",basic)
text+=layer("neck","A/02_basic/neck.png",basic)
for key,file in [('front','bucket_front'),('back','bucket_back'),('dentFront','dent_front'),('dentBack','dent_back')]:
    text+=layer(key,'A/05_buckethead/'+file+'.png',bucket)
cfg=json.loads((base/'Data/BasicAnimation.json').read_text())
look=read('basic_collar_px.json')
x0,y0=cfg['bodyPivot']
coords=[]
for c in cfg['clips']:
    name=c['name']
    for i in range(len(c['frames'])):
        k=f'{name}_{i:03}'
        w,h=Image.open(base/'Art/Basic'/('Body'+name)/(k+'.png')).size
        x,y=look[k]
        coords.append(v((x-w*x0)/cfg['pixelsPerUnit'],((1-y0)*h-y)/cfg['pixelsPerUnit']))
assert len(coords)==len(look)==170
acc=cone['accessories']
w,h=Image.open(rigs/acc['source']).size
u,vv=acc['source_attachment_px']
angle=math.radians(-acc['angle_cw'])
x=(w/2-u)*acc['scale']
y=(vv-h/2)*acc['scale']
ax,ay=acc['head_attachment_px']
ink=basic['symbol']['ink_radius_px']
ids='dash I circle wave V L heart triangle N lightning M square E star hexagon'.split()
text+=f"""  sign: {point(basic['face_main'])}
  neckBase: {point(basic['neck_base'])}
  units: {1/cone['binding']['head_ppu']:.9f}
  basicUnit: {1/basic['binding']['head_ppu']:.9f}
  basicNeckUnit: {basic['binding']['neck_scale_body_px_per_asset_px']/cfg['pixelsPerUnit']:.9f}
  rigNeckUnit: {1/cone['binding']['neck_ppu']:.9f}
  safeRadius: {basic['safe_radius']}
  coneRadius: {cone['safe_radius']}
  bucketRadius: {bucket['safe_radius']}
  coneAngle: {-acc['angle_cw']}
  coneHeight: {h*acc['scale']}
  coneOffset: {v(ax-mx+x*math.cos(angle)-y*math.sin(angle),my-ay+x*math.sin(angle)+y*math.cos(angle))}
  inkScale:
"""
text+=''.join(f"  - {basic['symbol']['source_side']/ink[i]:.7f}\n" for i in ids)
text+='  collars:\n'+''.join('  - '+c+'\n' for c in coords)
# The olive alternative is a separate project sprite, independent of the A/B archive.
olive=folder/'olive.png'
if olive.exists():
    txt=re.sub('guid: .*','guid: '+guid(olive),template)
    txt=re.sub('spriteID: .*','spriteID: '+guid(olive)[:16]+'0'*16,txt)
    txt=txt.replace('maxTextureSize: 2048','maxTextureSize: 512').replace('enableMipMap: 0','enableMipMap: 1')
    Path(str(olive)+'.meta').write_text(txt,newline='\n')
    text+=f"""  variant: 2
  olive:
    source: {{fileID: 21300000, guid: {guid(olive)}, type: 3}}
    origin: {{x: 48, y: 20}}
    size: {{x: 414, y: 482}}
    offset: {{x: 0, y: 7}}
    height: 346
"""
target.write_text(text,newline='\n')
meta(target,'NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 11400000')
for p in [base/'Prefabs/Basic_Animated_AN04.prefab',rigs/'Buckethead.asset',rigs/'Conehead.asset',rigs/'Pogo.asset',rigs/'Imp.asset',rigs/'Newspaper.asset']:
    raw=p.read_bytes()
    txt,n=re.subn(rb'(  headArt: .*?guid: )\w+',rb'\g<1>'+guid(target).encode(),raw)
    assert n==1
    p.write_bytes(txt)
