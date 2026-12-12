from pathlib import Path
import struct, zlib, math, json
base=Path.cwd()
def arrays(path):
    data=path.read_bytes(); version=struct.unpack_from('<I',data,23)[0]; wide=version>=7500; endfmt='<QQQ' if wide else '<III'; head=25 if wide else 13; result=[]
    def props(pos,count):
        out=[]
        for _ in range(count):
            code=chr(data[pos]);pos+=1
            if code in 'fdilbc':
                count,encoding,length=struct.unpack_from('<III',data,pos);pos+=12;blob=data[pos:pos+length];pos+=length
                if encoding:blob=zlib.decompress(blob)
                fmt={'f':'f','d':'d','i':'i','l':'q','b':'?','c':'b'}[code]
                out.append(struct.unpack('<'+str(count)+fmt,blob))
            elif code in 'SR':
                length=struct.unpack_from('<I',data,pos)[0];pos+=4;out.append(data[pos:pos+length]);pos+=length
            else:
                fmt={'Y':'h','C':'?','I':'i','F':'f','D':'d','L':'q'}[code];out.append(struct.unpack_from('<'+fmt,data,pos)[0]);pos+=struct.calcsize(fmt)
        return out,pos
    def nodes(pos,end):
        while pos+head<=end:
            e,n,pl=struct.unpack_from(endfmt,data,pos);nl=data[pos+head-1]
            if not e:break
            name=data[pos+head:pos+head+nl].decode('utf8','replace');vals,child=props(pos+head+nl,n)
            if name=='Vertices' and vals:result.append(vals[0])
            if child<e-head:nodes(child,e-head)
            pos=e
    nodes(27,len(data));return result
report=[]
for index in range(1,6):
    arrays_=arrays(base/f'Assets/Art/Environment/Rocks/Rock_{index}.fbx')
    points=[tuple(a[k:k+3]) for a in arrays_ for k in range(0,len(a),3)]
    lo=[min(p[i] for p in points) for i in range(3)]; hi=[max(p[i] for p in points) for i in range(3)]
    fitted=[tuple((p[i]-(lo[i]+hi[i])*.5)/(hi[i]-lo[i]) for i in range(3)) for p in points]
    maxunit=max(math.sqrt(sum(v*v for v in p)) for p in fitted)
    # Existing FBXs may swapY/Z through the import axis conversion; test all axis permutations.
    from itertools import permutations
    ratios=[]
    for ext in [(x,y,.27) for x in [.18,.26,.34,.42] for y in [.17,.25,.32]]:
        ratios.append(max(math.sqrt(sum((p[axis]*2*ext[i])**2 for i,axis in enumerate(order))) / max(ext) for order in permutations(range(3)) for p in fitted))
    report.append({'variant':index,'uniqueSourceVertices':len(points),'unitBoxFittedMaxRadius':maxunit,'unitSphereRadius':.5,'possibleNativeSphereOverflowRatio':max(ratios),'minimumRatioAcrossReviewedExtents':min(ratios)})
text=json.dumps(report,indent=2);(base/'SketchfabReports/SceneryInventory/RockEnvelopeAudit.json').write_text(text,encoding='utf8');print(text)
