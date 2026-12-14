"""Import the supplied head layers without changing their pixels. Run after import_zombie_supplement."""
import hashlib, io, json, re, sys, zipfile
from pathlib import Path
from PIL import Image

assets = Path('unity/Assets')
base = assets/'ZombieAnimation'
rigs = base/'Rigs'
out = rigs/'HeadArt'
script = assets/'Scripts/Data/ZombieHeadArt.cs'
template = (rigs/'Supplement/Bungee/head.png.meta').read_text()
archive = zipfile.ZipFile(sys.argv[1])
assert archive.testzip() is None
def guid(p):
    return hashlib.md5(p.as_posix().encode()).hexdigest()
def meta(p,text):
    Path(str(p)+'.meta').write_text('fileFormatVersion: 2\nguid: '+guid(p)+'\n'+text+'\n',newline='\n')
def folder(p):
    p.mkdir(exist_ok=True)
    meta(p,'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}')
def vec(x,y):
    return f'{{x: {x:g}, y: {y:g}}}'
def link(p,art):
    raw=p.read_bytes()
    nl='\r\n' if b'\r\n' in raw else '\n'
    txt=re.sub('  headArt: .*?\n','',p.read_text())
    assert '  headSprite:' in txt
    txt=txt.replace('  headSprite:','  headArt: {fileID: 11400000, guid: '+guid(art)+', type: 2}\n  headSprite:')
    p.write_bytes(txt.replace('\n',nl).encode())
folder(out)
meta(script,'MonoImporter:\n  serializedVersion: 2\n  defaultReferences: []')
for key,name in [('06_football','Football'),('07_gargantuar','Gargantuar'),('10_snorkel','Snorkel')]:
    d=out/name
    folder(d)
    spec=json.loads(archive.read(key+'/anchors.json'))
    bind=spec['preview_binding']
    mx,my=bind['source_head_center_px']
    def local(pair): return vec(pair[0]-mx,my-pair[1])
    def delta(pair): return vec(pair[0],-pair[1])
    swim=bind.get('aquarium_swim_override',{})
    body=bind['body_index']
    timeline=json.loads((rigs/(name+'.json')).read_text())
    assert timeline['head']==bind['head_index'] and 'body' in timeline['names'][body]
    header=(rigs/(name+'.asset')).read_text().split('  m_Script:')[0]
    text=header+f"""  m_Script: {{fileID: 11500000, guid: {guid(script)}, type: 3}}
  m_Name: {name}Head
  m_EditorClassIdentifier: Assembly-CSharp::PlantTouchZombie.Data.ZombieHeadArt
  bodyIndex: {body}
  units: {bind['rig_units_per_pixel']:.6f}
  safeRadius: {spec['safe_radius']}
  sign: {local(spec['face_main'])}
  neckBase: {local(spec['neck_base'])}
  bodyOffset: {delta(bind['neck_base_body_local_px'])}
  swimOffset: {delta(swim.get('neck_base_body_local_px',[0,0]))}
  swimTilt: {-swim.get('extra_neck_rotation_cw_deg',0)}
"""
    if name in ('Football', 'Gargantuar'):
        text+='  faceStyle: {fileID: 11400000, guid: '+guid(out/'Classic.asset')+', type: 2}\n'
    for file in spec['back_to_front']:
        field={'head_blank':'skull','neck':'neck','helmet_front':'front','helmet_back':'back',
               'collar_front':'collar','goggle_strap_back':'back','goggle_frame_front':'front',
               'zombie_snorkle_snorkle':'tube'}[Path(file).stem]
        blob=archive.read(key+'/'+file)
        raw=Image.open(io.BytesIO(blob))
        assert raw.mode=='RGBA'
        x,y,r,b=raw.getbbox()
        px,py,w,h=spec['draw_rect_xywh'][file]
        # Preserve the native proportions of the supplied tube inside its draw rectangle.
        center=local((px+(x+r)*w/(2*raw.width),py+(y+b)*h/(2*raw.height)))
        path=d/file
        path.write_bytes(blob)
        settings=re.sub('guid: .*','guid: '+guid(path),template)
        settings=re.sub('spriteID: .*','spriteID: '+guid(path)[:16]+'0'*16,settings)
        Path(str(path)+'.meta').write_text(settings,newline='\n')
        text+=f"""  {field}:
    source: {{fileID: 21300000, guid: {guid(path)}, type: 3}}
    origin: {vec(x,raw.height-b)}
    size: {vec(r-x,b-y)}
    offset: {center}
"""
        if field=='tube': text+=f'  tubeScale: {h/raw.height:.7f}\n'
    target=out/(name+'.asset')
    target.write_text(text,newline='\n')
    meta(target,'NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 11400000')
    link(rigs/(name+'.asset'),target)
link(rigs/'DuckyTube.asset',out/'DuckyTube.asset')
link(rigs/'Balloon.asset',out/'Balloon.asset')
link(rigs/'Pogo.asset',out/'Classic.asset')
for name in ('Imp','Newspaper'): link(rigs/(name+'.asset'),out/'Classic.asset')
for name in ('Conehead','Buckethead','BombCart'):
    link(rigs/(name+'.asset'),out/('Football.asset' if name == 'BombCart' else 'Snorkel.asset'))
for name in ('Bungee','ScreenDoor'):
    link(rigs/'Supplement'/(name+'.asset'),out/'Snorkel.asset')
link(base/'Prefabs/Basic_Animated_AN04.prefab',out/'Snorkel.asset')
p=rigs/'Gargantuar.asset'
raw=re.sub('  passengerArt: .*?\n','',p.read_text())
p.write_text(raw+'  passengerArt: {fileID: 11400000, guid: '+guid(out/'Classic.asset')+', type: 2}\n',newline='\n')
