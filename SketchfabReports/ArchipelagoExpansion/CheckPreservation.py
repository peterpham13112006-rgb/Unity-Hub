import pathlib,re,hashlib,json
base=pathlib.Path(__file__).resolve().parents[2]
backup=pathlib.Path((base/'SketchfabReports/ArchipelagoExpansion/BackupPath.txt').read_text(encoding='utf-8-sig').strip())
old=(backup/'IslandLifeFinal.unity').read_text(encoding='utf-8-sig')
new=(base/'Assets/Scenes/IslandLifeFinal.unity').read_text(encoding='utf-8-sig')
def blocks(text,guid):
 return {re.search(r'&(-?\d+)',p).group(1):p.strip() for p in text.split('\n--- ') if guid in p and re.search(r'&(-?\d+)',p)}
report={}
for name,rel in [('NPC','Assets/Scripts/Environment/IssumResident.cs.meta'),('Doors','Assets/Scripts/Interaction/IssumDoor.cs.meta')]:
 guid=re.search(r'^guid: (\w+)',(base/rel).read_text(),re.M).group(1)
 a,b=blocks(old,guid),blocks(new,guid)
 report[name]={'before':len(a),'after':len(b),'same_serialized_components':a==b}
nav=base/'Assets/Experiments/FloatingIslandDefense/IslandLifeCoast_20261114_162325_710/CoastalNavigation.asset'
report['mainland_nav_sha256']=hashlib.sha256(nav.read_bytes()).hexdigest().upper()
report['mainland_nav_unchanged']=report['mainland_nav_sha256']=='BED402238B1800EDEEA573D74568FCB6EA52548BC0D5A55C1C1046C40C906494'
report['passed']=all(report[n]['same_serialized_components'] for n in ['NPC','Doors']) and report['mainland_nav_unchanged']
(base/'SketchfabReports/ArchipelagoExpansion/Preservation.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(report,ensure_ascii=False,indent=2))
if not report['passed']:raise SystemExit(1)

