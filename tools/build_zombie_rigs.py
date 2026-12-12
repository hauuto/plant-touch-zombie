"""Compile the supplied AN01-04 archive. Run from repository root with Python 3."""
from pathlib import Path
from math import sin, cos, radians
import hashlib, struct, re, json, sys, zipfile
import xml.etree.ElementTree as ET

assets = Path('unity/Assets')
dest = assets / 'ZombieAnimation/Rigs'
archive = zipfile.ZipFile(sys.argv[1])
images = {Path(x).stem.lower(): x for x in archive.namelist() if x.endswith('.png') and '/reanim/' in x.lower()}
sources = {Path(x).stem.lower().replace('zombie_', ''): x for x in archive.namelist() if x.endswith('.reanim')}
template = (dest.parent / 'Art/Basic/BodyWalk/Walk_000.png.meta').read_text()
basic = (dest.parent / 'Prefabs/Basic_Animated_AN04.prefab').read_text()
face = basic[basic.index('  headSprite:'):basic.index('  collapseBodies:')]

def guid(path):
    return hashlib.md5(path.as_posix().encode()).hexdigest()

def meta(path, importer):
    Path(str(path)+'.meta').write_text(f'fileFormatVersion: 2\nguid: {guid(path)}\n{importer}\n', newline='\n')

for folder in [dest, dest/'Parts']:
    folder.mkdir(exist_ok=True)
    meta(folder, 'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}')
script = assets/'Scripts/Data/ZombieMotionRig.cs'
meta(script, 'MonoImporter:\n  serializedVersion: 2\n  defaultReferences: []')
meta(assets/'Scripts/Gameplay/RigZombieView.cs', 'MonoImporter:\n  serializedVersion: 2\n  defaultReferences: []')

def sprite(key):
    path = dest/'Parts'/f'{key}.png'
    path.write_bytes(archive.read(images[key]))
    data = re.sub('guid: .*', 'guid: '+guid(path), template)
    data = re.sub('spritePivot: .*', 'spritePivot: {x: 0.5, y: 0.5}', data)
    data = re.sub('spriteID: .*', 'spriteID: '+guid(path)[:16]+'0'*16, data)
    Path(str(path)+'.meta').write_text(data.replace('spritePixelsToUnits: 96','spritePixelsToUnits: 100'), newline='\n')
    return guid(path)

def tracks(src):
    tree = ET.fromstring('<r>'+archive.read(sources[src]).decode('utf-8-sig')+'</r>')
    result = []
    for t in tree.findall('track'):
        state = dict(x=0,y=0,kx=0,ky=0,sx=1,sy=1,f=0,a=1)
        keys = []
        for frame in t.findall('t'):
            for a in frame:
                if a.tag == 'i':
                    state['image'] = a.text.lower().removeprefix('image_reanim_')
                elif a.tag in state:
                    state[a.tag] = float(a.text)
            keys.append(state.copy())
        result.append((t.findtext('name').lower(),keys))
    return result, int(tree.findtext('fps'))

def keep(name, kind, src):
    if src == 'zombie':
        if 'screendoor' in name: return kind == 'ScreenDoor'
        if kind == 'ScreenDoor' and 'arm' in name: return False
        if 'duckytube' in name or 'whitewater' in name: return kind == 'DuckyTube'
        if name == 'anim_cone': return kind == 'Conehead'
        if name == 'anim_bucket': return kind == 'Buckethead'
    if src == 'boss': return 'leg' in name or name == 'boss_body2'
    return not re.search('jaw|hair|mustache|tongue|flaghand|anim_head(2|_look|_pupils|_glasses|_lips)', name)

def pose(k):
    key = k.get('image')
    if not key or k['f'] < 0 or k['a'] <= 0: return None
    if key not in images:
        assert key in ('zombie_boss_neck','zombie_boss_upperbody'),key
        return None
    w,h = dimensions[key]
    a,b = radians(k['kx']), radians(k['ky'])
    dx,dy = k['sx']*w/2, k['sy']*h/2
    x = k['x']+cos(a)*dx-sin(b)*dy
    y = k['y']+sin(a)*dx+cos(b)*dy
    return key,x,y,abs(cos(a)*dx)+abs(sin(b)*dy),abs(sin(a)*dx)+abs(cos(b)*dy),k

dimensions = {k:struct.unpack('>II',archive.read(v)[16:24]) for k,v in images.items()}
def build(kind, src, names, height):
    layers,fps = tracks(src)
    road = dict(layers).get('_ground')
    ranges = {n:[i for i,k in enumerate(dict(layers)['anim_'+n]) if k['f']>=0] for n in names.split()}
    layers = [(n,[pose(k) for k in frames]) for n,frames in layers if keep(n,kind,src)
              and any(frames[i].get('image') and pose(frames[i]) for indices in ranges.values() for i in indices)]
    main = next(iter(ranges.values()))
    base = [frames[i] for _,frames in layers for i in main if frames[i]]
    ground = max(p[2]+p[4] for p in base)
    top = min(p[2]-p[4] for p in base)
    center = (min(p[1]-p[3] for p in base)+max(p[1]+p[3] for p in base))/2
    scale = height/(ground-top)
    keys = []
    labels = [n for n,_ in layers]
    head = labels.index({'boss':'boss_body2','zamboni':'zombie_head'}.get(src,'anim_head1'))
    def encode(p):
        if not p: return dict(i=-1)
        key,x,y,_,_,k = p
        if key not in keys: keys.append(key)
        return dict(i=keys.index(key),x=round((x-center)*scale,4),y=round((ground-y)*scale,4),
                    r=-k['kx'],sx=round(k['sx']*scale*100,4),sy=round(k['sy']*scale*100,4),a=k['a'])
    clips = []
    for name,indices in ranges.items():
        assert indices
        if 'death' not in name: assert all(layers[head][1][i] for i in indices), (kind,name)
        poses = [encode(frames[i]) for i in indices for _,frames in layers]
        # Offsets between the source pool, aquarium and ground coordinate systems.
        dx,dy = (0,0)
        if src == 'snorkle' and name != 'aquarium_swim': dx,dy = .42,.78
        if src == 'snorkle' and name == 'walk':
            # Align standing flippers to the lane instead of the aquarium frame.
            dx,dy = (center-55)*scale, (max(frames[i][2]+frames[i][4] for label,frames in layers
                if 'foot' in label or 'toe' in label for i in indices if frames[i])-ground)*scale
        if src == 'balloon': dx,dy = -.28,.32
        if src == 'pogo' and name != 'pogo': dy = -.13
        for p in poses:
            if p['i'] >= 0:
                p['x'],p['y'] = round(p['x']+dx,4),round(p['y']+dy,4)
        stride = 0
        if road and name.startswith('walk'):
            xs = [road[i]['x'] for i in indices]
            stride = round((max(xs)-min(xs))*scale,5)
        clips.append(dict(name=name,stride=stride,poses=poses))
    print(kind, len(layers),round(center),round(ground),round(top),[(n,len(ids)) for n,ids in ranges.items()])
    if kind == 'DuckyTube':
        # The source bite has dry legs and a dry ring. Keep the bite above the
        # waterline and sample the matching float and wake from the swim cycle.
        swim, eat = clips[:2]
        wet = eat['poses'].copy()
        for j in range(len(wet)):
            label = labels[j % len(labels)]
            if 'leg_' in label or label in ('zombie_duckytube', 'zombie_whitewater'):
                wet[j] = swim['poses'][j % len(swim['poses'])]
        clips.append(dict(name='water_eat', stride=0, poses=wet))
    path = dest/(kind+'.json')
    path.write_text(json.dumps(dict(names=labels,head=head,fps=fps,clips=clips),separators=(',',':')))
    meta(path,'TextScriptImporter:\n  externalObjects: {}')
    rig = dest/(kind+'.asset')
    data = assets/'Data/Zombies'/(kind+'.asset')
    source = data.read_bytes().decode()
    header = source.split('  m_Script:')[0].replace('\r','')
    refs = ''.join('  - {fileID: 21300000, guid: '+sprite(k)+', type: 3}\n' for k in keys)
    rig.write_text(header+f'''  m_Script: {{fileID: 11500000, guid: {guid(script)}, type: 3}}
  m_Name: {kind}
  m_EditorClassIdentifier: Assembly-CSharp::PlantTouchZombie.Data.ZombieMotionRig
  motion: {{fileID: 4900000, guid: {guid(path)}, type: 3}}
  parts:
'''+refs+face, newline='\n')
    meta(rig,'NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 11400000')
    source = re.sub(r'  motionRig: .*\n','',source)
    nl = '\r\n' if '\r\n' in source else '\n'
    data.write_bytes(source.replace('  animatorController:', '  motionRig: {fileID: 11400000, guid: '+guid(rig)+', type: 2}'+nl+'  animatorController:').encode())

for name in ('Conehead','Buckethead','Bungee','ScreenDoor'):
    build(name,'zombie','walk eat death2',1.95 if name in ('Conehead','Buckethead') else 1.7)
build('DuckyTube','zombie','swim eat waterdeath walk death2',1.6)
build('Imp','imp','walk eat death thrown land',1.18)
build('Pogo','pogo','pogo walk eat death',1.85)
build('Football','football','walk eat death',1.78)
for name in ('Gargantuar','BossShroomGargantuar','BossFogGargantuar'):
    build(name,'gargantuar','walk smash throw death',2.15)
build('Newspaper','paper','walk eat walk_nopaper eat_nopaper death',1.65)
build('Balloon','balloon','swing pop walk eat death',2.35)
build('Snorkel','snorkle','aquarium_swim swim eat death walk',1.5)
build('BossShark','dolphinrider','ride',1.92)
build('BombCart','zamboni','drive wheelie1 wheelie2',1.68)
build('BossZomboss','boss','idle stomp_3',1.55)
