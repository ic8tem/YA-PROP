#!/usr/bin/env python3
# frasi del codice che mancano nei file delle lingue, e voci dei file che il codice non usa piu'
import re, sys, glob, os
R = sys.argv[1]; core = [d for d in os.listdir(R + '/src') if d.endswith('.Core')][0]
lit = re.compile(r'\$?"((?:[^"\\\n]|\\.)*)"')
used = {}
for p in glob.glob(R + '/src/**/*.cs', recursive=True):
    s = open(p, encoding='utf-8').read()
    s = re.sub(r'^\s*//.*$', '', s, flags=re.M)
    for m in lit.finditer(s):
        t = m.group(1)
        try: t = t.replace('\\\\', '\x00').replace('\\"', '"').replace('\\n', '\n').replace('\\r', '\r').replace('\\t', '\t').replace('\x00', '\\')
        except Exception: pass
        used.setdefault(t, set()).add(os.path.relpath(p, R + '/src'))
keys = [l.rstrip('\n').replace('\\n', '\n') for l in open(f'{R}/src/{core}/Lang/chiavi.txt', encoding='utf-8') if l.strip() and not l.startswith('#')]
print('--- voci non usate dal codice')
for k in keys:
    if k not in used: print('  -', k.replace('\n', '\\n')[:170])
print('--- frasi senza traduzione (da guardare)')
for t in sorted(used):
    if t in keys or len(t) < 4 or not re.search(r'[a-zà-ù]{3}', t): continue
    if not (' ' in t or re.search(r'[àèéìòù]', t)): continue
    print('  +', t.replace('\n', '\\n')[:200], '   ', ','.join(sorted(used[t]))[:60])
