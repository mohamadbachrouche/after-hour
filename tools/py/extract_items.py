# Extracts ITEMS + UPGRADES tables from the web game into Assets/_Project/Config/items.json
import re, json, sys
src = open(sys.argv[1], encoding='utf-8').read().split('\n')
items = []
for line in src[1864:1947]:
    m = re.search(r"\{ id: '(\w+)', *(?: icon: '[\w]+',)? r: (\d), name: '([^']*)',(?: elem: '(\w+)',)? desc: '([^']*)', stats: \{([^}]*)\}, price: (\d+), apply: \(s?\) => \{(.*)\} \},", line)
    if not m: continue
    iid, r, name, elem, desc, stats, price, body = m.groups()
    st = []
    for kv in re.finditer(r"(\w+): (-?\d+(?:\.\d+)?)", stats): st.append({"stat": kv.group(1), "value": float(kv.group(2))})
    fx = []
    for f in re.finditer(r"s\.(\w+) (=|\+=) ([\w.]+);", body):
        k, op, v = f.groups()
        val = 1.0 if v == 'true' else float(v)
        fx.append({"flag": k, "op": "add" if op == '+=' else "set", "value": val})
    items.append({"id": iid, "rarity": int(r), "nameDe": name, "element": elem or "", "descDe": desc, "price": int(price), "stats": st, "effects": fx})
print(len(items), "items", file=sys.stderr)
json.dump({"items": items}, open(sys.argv[2], 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
