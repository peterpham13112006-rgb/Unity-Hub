from pathlib import Path
import re,json,hashlib
base=Path(__file__).resolve().parents[2]
backup=Path((base/'SketchfabReports/SettlementRevision/BackupPath.txt').read_text(encoding='utf-8-sig').strip())
old=(backup/'Assets/Scenes/IslandLifeFinal.unity').read_text(encoding='utf-8-sig')
new=(base/'Assets/Scenes/IslandLifeFinal.unity').read_text(encoding='utf-8-sig')
def guid(path):return re.search(r'^guid: (\w+)',(base/path).read_text(),re.M).group(1)
def blocks(text,token):
 return {re.search(r'&(-?\d+)',p).group(1):p.strip() for p in text.split('\n--- ') if token in p and re.search(r'&(-?\d+)',p)}
npc=guid('Assets/Scripts/Environment/IssumResident.cs.meta')
door=guid('Assets/Scripts/Interaction/IssumDoor.cs.meta')
japan=guid('Assets/Scripts/Environment/JapaneseIslandRevision.cs.meta')
ja=list(blocks(old,japan).values())[0]
section=ja.split('  newIslandDoors:\n')[1].split('\n  ',1)[0] if '  newIslandDoors:\n' in ja else ''
# YAML list rows have the same indentation as the field; use the next named field boundary.
section=re.search(r'  newIslandDoors:\n(.*?)(?=\n  [A-Za-z_]|\Z)',ja,re.S).group(1)
allowed=set(re.findall(r'fileID: (-?\d+)',section))
a,b=blocks(old,door),blocks(new,door)
stable_fields=lambda s:re.sub(r'(?m)^  (?:outward|threshold):.*\n?','',s)
report={
 'original_npc_100_unchanged':blocks(old,npc)==blocks(new,npc),
 'old_door_ids_preserved':set(a)<=set(b),
 'old_door_count':len(a),'all_serialized_doors':len(b),
 'japanese_repositioned_doors':len(allowed),
 'non_japanese_doors_unchanged':all(a[k]==b.get(k) for k in a if k not in allowed),
 'japanese_native_door_refs_preserved':all(stable_fields(a[k])==stable_fields(b.get(k,'')) for k in allowed),
}
nav=base/'Assets/Experiments/FloatingIslandDefense/IslandLifeCoast_20261114_162325_710/CoastalNavigation.asset'
report['mainland_nav_sha256']=hashlib.sha256(nav.read_bytes()).hexdigest().upper()
report['mainland_nav_unchanged']=report['mainland_nav_sha256']=='BED402238B1800EDEEA573D74568FCB6EA52548BC0D5A55C1C1046C40C906494'
report['passed']=all(report[k] for k in ['original_npc_100_unchanged','old_door_ids_preserved','non_japanese_doors_unchanged','japanese_native_door_refs_preserved','mainland_nav_unchanged']) and len(allowed)==54
(base/'SketchfabReports/SettlementRevision/Preservation.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(report,ensure_ascii=False,indent=2))
if not report['passed']:raise SystemExit(1)
