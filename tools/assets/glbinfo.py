import json,struct,sys
for p in sys.argv[1:]:
    b=open(p,'rb').read()
    l=struct.unpack('<I',b[12:16])[0]; j=json.loads(b[20:20+l])
    anims=[a.get('name') for a in j.get('animations',[])]
    meshes=len(j.get('meshes',[])); skins=len(j.get('skins',[])); mats=[m.get('name') for m in j.get('materials',[])]
    print(p, f"{len(b)//1024}KB meshes={meshes} skins={skins} mats={mats[:8]}\n   anims={anims}")
