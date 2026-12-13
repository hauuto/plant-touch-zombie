"""Run from repository root: python tools/import_zombie_supplement.py <folder> <prior_damage.zip>."""
import hashlib
import json
import math
import posixpath
import re
import struct
import sys
import zipfile
from pathlib import Path

source = Path(sys.argv[1])
motion = zipfile.ZipFile(source / 'zombie_supplement_motion6.zip')
patch = zipfile.ZipFile(source / 'zombie_supplement_damage_patch18.zip')
prior = zipfile.ZipFile(sys.argv[2])
for archive in (motion,patch,prior):
    assert archive.testzip() is None
deps = json.loads(patch.read('zombie_supplement/damage/dependencies.json'))
assert hashlib.sha256(Path(sys.argv[2]).read_bytes()).hexdigest() == deps['prior_damage']['sha256']
assets = Path('unity/Assets')
rigs = assets/'ZombieAnimation/Rigs'
dest = rigs/'Supplement'
types = 'Imp Basic Conehead Pogo Buckethead Football Gargantuar Newspaper DuckyTube Snorkel Balloon ScreenDoor Bungee BombCart BossShroomGargantuar BossShark BossFogGargantuar BossZomboss'.split()
template = (rigs.parent/'Art/Basic/BodyWalk/Walk_000.png.meta').read_text()
source_png = {p.split('/Art/Fragments/')[1]:p for p in prior.namelist() if '/Art/Fragments/' in p and p.endswith('.png')}

def guid(path):
    return hashlib.md5(path.as_posix().encode()).hexdigest()

def meta(path, txt):
    Path(str(path)+'.meta').write_text('fileFormatVersion: 2\nguid: '+guid(path)+'\n'+txt+'\n',newline='\n')

def folder(path):
    path.mkdir(exist_ok=True)
    meta(path,'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}')

def sprite(path, blob):
    assert blob[:8] == b'\x89PNG\r\n\x1a\n' and blob[25] == 6, path
    path.write_bytes(blob)
    txt = re.sub('guid: .*','guid: '+guid(path),template)
    txt = re.sub('spritePivot: .*','spritePivot: {x: 0.5, y: 0.5}',txt)
    txt = re.sub('spriteID: .*','spriteID: '+guid(path)[:16]+'0'*16,txt)
    Path(str(path)+'.meta').write_text(txt.replace('spritePixelsToUnits: 96','spritePixelsToUnits: 100'),newline='\n')
    return '{fileID: 21300000, guid: '+guid(path)+', type: 3}'

def convert(name, key, path):
    rig = json.loads(motion.read(path+'rig.json'))
    clips = json.loads(motion.read(path+'clips.json'))['clips']
    target = dest/name
    folder(target)
    refs, sizes = {}, {}
    for part in rig['parts']:
        part_name = part['name']
        assert re.fullmatch('[a-z0-9_]+',part_name)
        blob = motion.read(posixpath.normpath(path+part['image']))
        refs[part_name] = sprite(target/(part_name+'.png'),blob)
        sizes[part_name] = struct.unpack('>II',blob[16:24])
    keys = list(refs)
    first = clips[0]['frames'][0]
    origin = first['anchors']['root']
    unit = {12:.00455,13:.00455,15:.0046,16:.00535,17:.0048,18:.00465}[key]
    layers = [n['name'] for n in sorted(first['nodes'],key=lambda n:n['z']) if n['part']]
    head = rig['headCapture']['nodes'][0]
    marks = ['face_main'] + (['face_passenger'] if 'passenger_head' in layers else [])
    def pose_frame(f):
        nodes = {p['name']:p for p in f['nodes']}
        cache = {}
        def world(label):
            if not label: return 0,0,0,1,1,1,False
            if label in cache: return cache[label]
            n = nodes[label]
            x,y,a,sx,sy,alpha,fish = world(n['parent'])
            dx,dy = n['x']*sx,n['y']*sy
            # Seat the jaw over the collar; raw preview has a gap on both human rigs.
            if label == 'head' and key in (12,13):
                dx += 10
                dy += 12
            if label in ('cap_back','brim_front'): dy += 21
            cache[label] = (x+dx*math.cos(a)-dy*math.sin(a),y+dx*math.sin(a)+dy*math.cos(a),
                            a+math.radians(n['rotation']),sx*n['sx'],sy*n['sy'],
                            alpha*n['alpha']*n['visible'],fish or label=='fish')
            return cache[label]
        result = []
        for label in layers:
            n = nodes[label]
            x,y,a,sx,sy,alpha,fish = world(label)
            w,h = n['width']*sx,n['height']*sy
            if label == 'head':
                # Grow around the original neck joint while keeping the glyph upright.
                factor = 1.27 if key == 16 else 1.14
                w *= factor
                h *= factor
            if label == 'passenger_head':
                w *= 1.13
                h *= 1.13
            if key == 16 and fish and not label.startswith('rider_') and label != 'head':
                x = 405 + (x-405)*.84
                w *= .84
            if key in (12,13) and label.startswith(('upper_arm','forearm','shin','thigh')):
                h *= 1.15
            px,py = n['pivot']
            dx,dy = (.5-px)*w,(.5-py)*h
            x += dx*math.cos(a)-dy*math.sin(a)
            y += dx*math.sin(a)+dy*math.cos(a)
            part = n['part']
            if f.get('waterMask') and fish and y-h*.5 > f['waterMask']['y']: alpha = 0
            if alpha < .002:
                result.append({'i':-1})
                continue
            iw,ih = sizes[part]
            result.append(dict(i=keys.index(part),x=round((x-origin['x'])*unit,5),y=round((origin['y']-y)*unit,5),
                sx=round(w*100*unit/iw,5),sy=round(h*100*unit/ih,5),r=round(-math.degrees(a),3),a=round(alpha,4)))
        for label in marks:
            m = f['anchors'][label]
            dx,dy = (10,12) if key in (12,13) else (0,0)
            if label == 'face_main' and key != 18:
                dy -= 7 if key == 16 else 4
            result.append(dict(i=0 if m['visible'] else -1,x=round((m['x']+dx-origin['x'])*unit,5),
                y=round((origin['y']-m['y']-dy)*unit,5),sx=round(m['safeRadius']*unit*(2.85 if key == 16 else 2.38 if key != 18 else 2),4),a=m['alpha']))
        return result
    output = []
    for c in clips:
        assert c['fps']==24 and not c['gameplayEvents']
        frames = c['frames']
        if c['name'] == 'collapse':
            # Unity handles the hold/fade; don't multiply the source fade across every child.
            frames = frames[:round(len(frames)*.77)]
            for f in frames:
                for n in f['nodes']:
                    if n['visible'] and n['alpha'] > 0 and n['name'] not in ('smoke','sparks','dust','fog_back','fog_front'):
                        n['alpha'] = 1
        output.append(dict(name=c['name'],poses=[p for f in frames for p in pose_frame(f)]))
    indices = [keys.index(p) for p in ('mesh_full','mesh_damage1','mesh_damage2','shell_intact','shell_damage1','shell_damage2') if p in keys]
    data = dict(names=layers+marks,head=layers.index(head),fps=24,clips=output,skins=indices,authored=True)
    text = dest/(name+'.json')
    text.write_text(json.dumps(data,separators=(',',':'),allow_nan=False))
    meta(text,'TextScriptImporter:\n  externalObjects: {}')
    yaml = (rigs/(name+'.asset')).read_text()
    new = dest/(name+'.asset')
    yaml = yaml.split('  motion:')[0]+'  motion: {fileID: 4900000, guid: '+guid(text)+', type: 3}\n  parts:\n'
    yaml += ''.join('  - '+v+'\n' for v in refs.values())
    if name == 'BossShroomGargantuar':
        yaml += '  headArt: {fileID: 11400000, guid: '+guid(rigs/'HeadArt/Classic.asset')+', type: 2}\n'
    yaml += '  headSprite:'+ (rigs/(name+'.asset')).read_text().split('  headSprite:')[1]
    new.write_text(yaml,newline='\n')
    meta(new,'NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 11400000')
    print(name,len(keys),len(output),sum(len(c['frames']) for c in clips))
    return guid(new)

folder(dest)
folder(dest/'Fragments')
catalog = json.loads(prior.read(next(n for n in prior.namelist() if n.endswith('/PartsCatalog.json'))))
entries = {v['id']:v for v in catalog['fragments']}
profiles = json.loads(prior.read(next(n for n in prior.namelist() if n.endswith('/MotionProfiles.json'))))
motion_file = dest/'DropMotions.json'
assert all(not p['loop'] and not p['animationEvents'] and p['frames'] for p in profiles['profiles'])
motion_file.write_text(json.dumps(profiles,separators=(',',':')))
meta(motion_file,'TextScriptImporter:\n  externalObjects: {}')
extras = {}
for fx in ['paper_scrap_extra','ring_light_deflate']:
    item = next(v for v in entries.values() if v['event']==fx)
    extras[fx] = sprite(dest/'Fragments'/(fx+'.png'),prior.read(source_png[item['image'].split('Fragments/')[1]]))
for p in sorted(patch.namelist()):
    if not p.endswith('/thresholds.json'): continue
    t = json.loads(patch.read(p))
    key = t['key']
    idx = int(key[:2])
    name = types[idx-1]
    config = assets/'Data/Zombies'/(name+'.asset')
    raw = config.read_bytes().decode()
    nl = '\r\n' if '\r\n' in raw else '\n'
    raw = raw.replace('\r\n','\n')
    assert int(re.search('maxHp: (\\d+)',raw)[1]) == t['referenceMaxHp']
    path = 'zombie_supplement/motion/'+key+'/'
    if path+'rig.json' in motion.namelist():
        new = convert(name,idx,path)
        raw = re.sub(r'(motionRig: .*guid: )\w+',r'\g<1>'+new,raw)
    aliases = {v['id']:v for v in json.loads(patch.read(p.replace('thresholds.json','detached/aliases.json')))}
    events = [(v['effect'],v['hpLost'],v['visualStateOnly']) for v in t['thresholds']]
    events += [(v,-1,False) for v in t['firstDirectHit']] + [(v,-2,False) for v in t['onDeathOnlyIfStillPresent']]
    rules = ''
    if name == 'DuckyTube':
        # Detach the actual three animated segments together. The sprite is a legacy fallback.
        arm = guid(dest/'Fragments/02_normal__front_forearm.png')
        rules += f"""  - effect: front_arm
    profile: arm
    pivot: {{x: 0.500000, y: 0.500000}}
    lost: 1
    stateOnly: 0
    nodes: 'zombie_outerarm_upper,zombie_outerarm_lower,zombie_outerarm_hand'
    fragment: {{fileID: 21300000, guid: {arm}, type: 3}}
"""
    for event,lost,state in events:
        alias = aliases[event]
        png = prior.read(source_png[alias['reuse']['path'].split('Fragments/')[1]])
        assert re.fullmatch('[a-z0-9_]+',event)
        ref = sprite(dest/'Fragments'/(event+'.png'),png)
        nodes = ','.join(j['node'] for j in alias.get('jointCompatibleReplacement',[]) if j.get('node'))
        spec = entries[event]
        assert spec['profile'] in {p['name'] for p in profiles['profiles']}
        x,y = spec['pivot']
        rules += f"  - effect: {alias['event']}\n    profile: {spec['profile']}\n    pivot: {{x: {x:.6f}, y: {y:.6f}}}\n    lost: {lost}\n    stateOnly: {int(state)}\n    nodes: '{nodes}'\n    fragment: {ref}\n"
    raw = re.sub(r'  breakParts:.*?\n(?=  animatorController:)', '', raw,flags=re.S)
    raw = raw.replace('  animatorController:',('  breakParts:\n'+rules if rules else '  breakParts: []\n')+'  animatorController:')
    raw = re.sub(r'  (dropMotions|extraDebris): .*\n','',raw)
    if rules:
        links = '  dropMotions: {fileID: 4900000, guid: '+guid(motion_file)+', type: 3}\n'
        if name == 'Newspaper':
            links += '  extraDebris: '+extras['paper_scrap_extra']+'\n'
        if name == 'DuckyTube':
            links += '  extraDebris: {fileID: 21300000, guid: '+guid(dest/'BossShark/bubbles.png')+', type: 3}\n'
        raw = raw.replace('  breakParts:',links+'  breakParts:')
    if name == 'Basic':
        raw = re.sub('  damagedBody: .*\n','',raw)
        raw = raw.replace('  animatorController:', '  damagedBody: {fileID: 11400000, guid: '+guid(rigs/'Conehead.asset')+', type: 2}\n  animatorController:')
    elif rules:
        # Static prefab variants use these layers once their baked pose loses a part.
        source = re.search(r'  motionRig: (.*)',raw).group(1)
        raw = re.sub(r'  damagedBody: .*\n','',raw)
        raw = raw.replace('  animatorController:', '  damagedBody: '+source+'\n  animatorController:')
    config.write_bytes(raw.replace('\n',nl).encode())
# Reuse the green-edged human face under hats, without overwriting the original imported rigs.
for name in ('Buckethead','Conehead'):
    asset = rigs/(name+'.asset')
    raw = re.sub(r'(headSprite: .*guid: )\w+',r'\g<1>'+guid(dest/'ScreenDoor/head.png'),asset.read_text())
    asset.write_text(raw,newline='\n')
for stem in ('RigZombieView.Supplement','ZombieBreakParts','ZombieFragment'):
    meta(assets/('Scripts/Gameplay/'+stem+'.cs'),'MonoImporter:\n  serializedVersion: 2\n  defaultReferences: []')
