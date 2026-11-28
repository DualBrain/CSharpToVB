r"""Writes the 'vb: ' rows of a colour dictionary from a CSV made by the Color Dump extension.

    python UpdateVbColors.py dark  %TEMP%\colors_40_40_40.csv
    python UpdateVbColors.py light %TEMP%\colors_249_249_249.csv

Both the Assets/*.csv file and the ClassificationSupport/Csv_*.vb file of that theme are updated.
"""
import os, re, csv, sys
theme, dump = sys.argv[1].lower(), sys.argv[2]
assert theme in ('dark', 'light'), 'the first argument is dark or light'
os.chdir(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'CSharpToVB'))
Theme = theme.capitalize()
src = {}
for r in csv.DictReader(open(dump)):
    if r['r']: src[r['name']] = (int(r['r']), int(r['g']), int(r['b']))
names = ['default','identifier','text','punctuation','preprocessor text','event name','label name','field name','property name',
 'namespace name','constant name','enum member name','static symbol','operator','operator - overloaded','method name','extension method name',
 'local name','parameter name','class name','struct name','interface name','enum name','delegate name','module name','type parameter name',
 'number','string','string - verbatim','string - escape character','comment','xml doc comment - text','keyword','keyword - control']
m = {'default': 'text'}
vals = {}
for n in names:
    k = m.get(n, n)
    if k in src: vals[n] = src[k]
    else: print('missing', n)
BG = (30, 30, 30) if theme == 'dark' else (255, 255, 255)
def load(p):
    b = open(p, 'rb').read(); return b.decode('utf-8-sig').replace('\r\n', '\n'), b.startswith(b'\xef\xbb\xbf')
def save(p, s, bom):
    open(p, 'wb').write((b'\xef\xbb\xbf' if bom else b'') + s.replace('\n', '\r\n').encode('utf-8'))
p = 'Assets/%sModeColorDictionary.csv' % Theme; s, b = load(p)
for k, v in vals.items():
    row = 'vb: %s,%d,%d,%d,%d,%d,%d' % ((k,) + v + BG)
    mm = re.search(r'^vb: %s,.*$' % re.escape(k), s, re.M)
    s = s.replace(mm.group(0), row) if mm else s.rstrip('\n') + '\n' + row + '\n'
save(p, s, b)
p = 'ClassificationSupport/Csv_%sModeColorDictionary.vb' % Theme; s, b = load(p)
for k, v in vals.items():
    row = '        {"vb: %s", New ColorDescriptor(Color.FromArgb(%d, %d, %d), Color.FromArgb(%d, %d, %d))},\n' % ((k,) + v + BG)
    mm = re.search(r'        \{"vb: %s",.*\n' % re.escape(k), s)
    if mm: s = s.replace(mm.group(0), row)
    else:
        a = re.search(r'        \{Keyword_Declaration,.*\n', s); s = s.replace(a.group(0), a.group(0) + row, 1)
save(p, s, b)
print(len(vals), 'rows')
