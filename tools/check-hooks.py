#!/usr/bin/env python3
r"""Checks every Harmony hook of the mod against the game's code before a build (claude/hook-audit-2026-12-21.md).

usage: check-hooks.py            (paths from the environment, see below)
  WF_HEADERS   the decompile's method list: one line per class declaration and per method header
               ("... // android 0x... · pc 0x..."), made with grep over reference\game-code (private, never in the repo)
  WF_METHODS   reference\methods-all.tsv (Android file offset, length, class, signature; private)
  WF_PC        the PC GameAssembly.dll (private)
  WF_SRC       the mod's source folder (default: ../WarpforgeRevival beside this script)

Fails (exit 1) on the kinds of hook that crash the game:
  - a game method that takes a Nullable / ValueTuple / KeyValuePair by value (0.15.45: RankedDeckSelector.ChangeDeck;
    the mod's SafePatch refuses these at start-up too, by the struct's real size);
  - Android: a method shorter than 16 bytes, or whose first 16 bytes cross a 4 KB page, hooked outside Windows-only code.
Reports, without failing: hooks whose method no PC code calls directly (called only through Unity / a delegate / a
virtual call, or folded into its callers so the hook never runs - to be judged by hand and by the tester builds' hook
watch), methods sharing one PC address, tiny PC methods, one method hooked from several places, compiler-made names,
and hooks on methods that are not in the decompile.
Needs: pip install pefile.
"""
import re,glob,os,sys,json,collections,bisect,struct
HERE=os.path.dirname(os.path.abspath(__file__))
SRC=os.environ.get('WF_SRC',os.path.join(HERE,'..','WarpforgeRevival'))
HEADERS=os.environ.get('WF_HEADERS'); METHODS=os.environ.get('WF_METHODS'); PC=os.environ.get('WF_PC')
if not (HEADERS and METHODS and PC): sys.exit(__doc__)
ANDROID_DELTA=0x4000      # methods-all.tsv holds file offsets; the decompile's "android 0x" values are 0x4000 higher
out=[]
for f in sorted(glob.glob(os.path.join(SRC,'*.cs'))):
    src=open(f,encoding='utf-8').read()
    lines=src.split('\n')
    for i,l in enumerate(lines):
        s=l.strip()
        if s.startswith('//') : continue
        m=re.search(r'\[HarmonyPatch\(typeof\(([^)]+)\)\s*,\s*(?:nameof\(([^)]+)\)|"([^"]+)")(.*)\]',s)
        if m:
            t=m.group(1).split('.')[-1] if '<' not in m.group(1) else m.group(1)
            meth=(m.group(2) or m.group(3)).split('.')[-1]
            rest=m.group(4)
            kind='getter' if 'MethodType.Getter' in rest else 'setter' if 'MethodType.Setter' in rest else 'ctor' if 'Constructor' in rest else ''
            # find class name & pre/postfix within next 60 lines until next HarmonyPatch
            cls='';parts=set();cond=''
            for j in range(i+1,min(i+120,len(lines))):
                if '[HarmonyPatch' in lines[j] and j>i+1 and cls: break
                mm=re.search(r'class (\w+)',lines[j])
                if mm and not cls: cls=mm.group(1)
                for p in ('Prefix','Postfix','Finalizer','Transpiler'):
                    if re.search(r'\b'+p+r'\(',lines[j]): parts.add(p)
            # #if context
            depth=[]
            for j in range(0,i):
                t2=lines[j].strip()
                if t2.startswith('#if'): depth.append(t2[3:].split('//')[0].strip())
                elif t2.startswith('#else') and depth: depth[-1]='!('+depth[-1]+')'
                elif t2.startswith('#endif') and depth: depth.pop()
            out.append(dict(file=os.path.basename(f),line=i+1,type=t,method=meth,kind=kind,cls=cls,parts=sorted(parts),cond=' && '.join(depth),args=rest.strip(' ,')))
        for m in re.finditer(r'AccessTools\.(Method|PropertyGetter|PropertySetter|Constructor)\(typeof\(([^)]+)\)\s*,?\s*(?:nameof\(([^)]+)\)|"([^"]+)")?',s):
            if 'yield return' in s or 'harmony' in s.lower() or 'Patch(' in s or 'TargetMethod' in ''.join(lines[max(0,i-6):i+1]):
                out.append(dict(file=os.path.basename(f),line=i+1,type=m.group(2).split('.')[-1],method=(m.group(3) or m.group(4) or '.ctor').split('.')[-1],kind='getter' if m.group(1)=='PropertyGetter' else '',cls='(manual)',parts=[],cond='',args='manual'))

hooks=out
meth=collections.defaultdict(list); pcs=collections.defaultdict(list); cur={}
for l in open(HEADERS,encoding='utf-8',errors='replace'):
    m=re.match(r'(\./[^:]+):(\d+):\s?(.*)',l)
    if not m: continue
    f,body_=m.group(1),m.group(3)
    a=re.search(r'// android 0x([0-9A-Fa-f]+) · pc 0x([0-9A-Fa-f]+)',body_)
    if not a:
        c=re.search(r'\b(?:class|struct|interface)\s+([A-Za-z_0-9<>`]+)',body_)
        if c: cur[f]=c.group(1)
        continue
    sig=body_.split('//')[0].strip()
    n=re.search(r'([A-Za-z_0-9<>.`]+)\s*\(',sig)
    if not n: continue
    e=dict(cls=cur.get(f,''),name=n.group(1).split('.')[-1],sig=sig,andr=int(a.group(1),16),pc=int(a.group(2),16))
    meth[(e['cls'],e['name'])].append(e); pcs[e['pc']].append(e)
asize={}
for l in open(METHODS):
    p=l.rstrip('\n').split('\t')
    try: asize[int(p[0],16)+ANDROID_DELTA]=int(p[1])
    except ValueError: pass
import pefile
pe=pefile.PE(PC,fast_load=True)
want=set(pcs); calls=collections.Counter()
for s in pe.sections:
    if not s.Characteristics & 0x20000000: continue
    d=s.get_data(); va=s.VirtualAddress
    for op in (b'\xe8',b'\xe9'):
        i=d.find(op)
        while i!=-1 and i+5<=len(d):
            t=va+i+5+struct.unpack_from('<i',d,i+1)[0]
            if t in want: calls[t]+=1
            i=d.find(op,i+1)
pcsorted=sorted(pcs)
fatal=[]; notes=collections.defaultdict(list); unresolved=[]
for h in hooks:
    name=('get_' if h['kind']=='getter' else 'set_' if h['kind']=='setter' else '')+h['method']
    where=f"{h['file']}:{h['line']} {h['type']}.{name}"
    cands=meth.get((h['type'],name)) or []
    if not cands: unresolved.append(where); continue
    winonly='!' in h['cond'] and 'ANDROID' in h['cond']
    for c in cands:
        if re.search(r'[(,]\s*(Nullable|ValueTuple|KeyValuePair)<',c['sig']): fatal.append(where+' takes a small generic struct by value: '+c['sig'])
        sz=asize.get(c['andr'])
        if not winonly and ((sz is not None and sz<16) or (c['andr']&0xFFF)>0xFF0):
            fatal.append(f"{where} cannot be hooked on Android (length {sz}, page offset 0x{c['andr']&0xFFF:X})")
        i=bisect.bisect_right(pcsorted,c['pc']); pcsize=pcsorted[i]-c['pc'] if i<len(pcsorted) else None
        if calls.get(c['pc'],0)==0: notes['no direct call on PC'].append(f"{where} (pc 0x{c['pc']:X})")
        if pcsize is not None and pcsize<=16: notes['tiny on PC'].append(f"{where} ({pcsize} bytes with padding)")
        shared=sorted({x['cls']+'.'+x['name'] for x in pcs[c['pc']] if (x['cls'],x['name'])!=(c['cls'],c['name'])})
        if shared: notes['PC address shared'].append(f"{where} with {', '.join(shared[:4])}")
    if re.search(r'b__|d__|MoveNext',h['method']): notes['compiler-made name'].append(where)
count=collections.Counter((h['type'],h['method'],h['kind']) for h in hooks)
for k,v in sorted(count.items()):
    if v>1: notes['hooked from several places'].append(f"{k[0]}.{k[1]} x{v}: "+', '.join(sorted({h['file'] for h in hooks if (h['type'],h['method'],h['kind'])==k})))
print(f"{len(hooks)} hook sites on {len(count)} game methods; {len(unresolved)} not in the decompile")
for k in sorted(notes): print(f"-- {k}: {len(notes[k])}"); [print('   '+x) for x in notes[k]] if '-v' in sys.argv or len(notes[k])<=12 else None
if unresolved and '-v' in sys.argv: print('-- not in the decompile:'); [print('   '+x) for x in unresolved]
if fatal:
    print('FAILED:'); [print('   '+x) for x in fatal]; sys.exit(1)
print('OK: no hook of a kind that crashes the game')
