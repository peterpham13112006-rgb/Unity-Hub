from pathlib import Path
import re,subprocess,json
base=Path.cwd();folder=base/'SketchfabReports/ArchipelagoExpansion/Compile'
source=base/'Library/Bee/artifacts/1900b0aE.dag'
runner=[r'D:\SQL\UNT2\6000.6.7f1\Editor\Data\DotNetSdk\dotnet.exe',r'D:\SQL\UNT2\6000.6.7f1\Editor\Data\DotNetSdk\sdk\8.0.318\Roslyn\bincore\csc.dll']
results=[]
for name in ['Assembly-CSharp','Assembly-CSharp-Editor']:
 lines=(source/(name+'.rsp')).read_text(encoding='utf-8-sig').splitlines();out=[];known=set()
 for line in lines:
  if line.startswith(('-out:','-refout:','-pdb:','-generatedfilesout:')):continue
  if re.match(r'^\".*\.cs\"$',line):known.add(line.strip('"').replace('\\','/'))
  if name.endswith('-Editor') and line.startswith('-r:') and 'Assembly-CSharp.ref.dll' in line:line='-r:"SketchfabReports/ArchipelagoExpansion/Compile/Assembly-CSharp.ref.dll"'
  out.append(line)
 candidates=(base/'Assets/Scripts').rglob('*.cs') if name=='Assembly-CSharp' else (base/'Assets/Editor').glob('Archipelago*.cs')
 added=[]
 for file in candidates:
  rel=file.relative_to(base).as_posix()
  if name=='Assembly-CSharp' and '/Editor/' in rel:continue
  if rel not in known:out.append('"'+rel+'"');added.append(rel)
 out += ['-out:"SketchfabReports/ArchipelagoExpansion/Compile/'+name+'.dll"','-refout:"SketchfabReports/ArchipelagoExpansion/Compile/'+name+'.ref.dll"']
 rsp=folder/(name+'.rsp');rsp.write_text('\n'.join(out),encoding='utf-8')
 result=subprocess.run(runner+['@'+str(rsp)],cwd=base,encoding='utf-8',errors='replace',stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
 (folder/(name+'.log')).write_text(result.stdout,encoding='utf-8')
 errors=[x for x in result.stdout.splitlines() if ': error ' in x or 'error CS' in x]
 data={'assembly':name,'exitCode':result.returncode,'addedSources':added,'errors':errors};results.append(data);print(json.dumps(data,ensure_ascii=False))
 if result.returncode:break
(folder/'Results.json').write_text(json.dumps(results,ensure_ascii=False,indent=2),encoding='utf-8')

