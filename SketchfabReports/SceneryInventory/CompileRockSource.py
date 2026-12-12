from pathlib import Path
import re, subprocess, json
base=Path.cwd(); folder=base/'SketchfabReports/SceneryInventory/Compile'
folder.mkdir(parents=True,exist_ok=True)
lines=(base/'Library/Bee/artifacts/1900b0aE.dag/Assembly-CSharp-Editor.rsp').read_text(encoding='utf-8-sig').splitlines()
args=[]
for line in lines:
    if line.startswith(('-out:','-refout:','-pdb:','-generatedfilesout:')) or re.match(r'^".*\.cs"$',line): continue
    args.append(line)
args += ['"Assets/Editor/IslandCoastalRockRefinement.cs"','-out:"SketchfabReports/SceneryInventory/Compile/CoastalRockRefinement.dll"']
rsp=folder/'CoastalRockRefinement.rsp'; rsp.write_text('\n'.join(args),encoding='utf-8')
runner=[r'D:\SQL\UNT2\6000.6.7f1\Editor\Data\DotNetSdk\dotnet.exe',r'D:\SQL\UNT2\6000.6.7f1\Editor\Data\DotNetSdk\sdk\8.0.318\Roslyn\bincore\csc.dll']
r=subprocess.run(runner+['@'+str(rsp)],cwd=base,encoding='utf-8',errors='replace',stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
(folder/'Compile.log').write_text(r.stdout,encoding='utf-8')
print(json.dumps({'exitCode':r.returncode,'errors':[s for s in r.stdout.splitlines() if ': error ' in s or 'error CS' in s]}))
