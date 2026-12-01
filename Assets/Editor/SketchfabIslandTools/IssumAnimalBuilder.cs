using System;
using System.Collections.Generic;
using System.Linq;
using FloatingIslandDefense.Residents;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    internal static class IssumAnimalBuilder
    {
        [Serializable] internal sealed class Entry
        {
            public string mesh, species, status;
            public bool installed;
        }

        internal static void Build(GameObject map, Transform parent, IssumResidentSimulation support,
            string folder, List<Entry> report, bool missingOnly = false)
        {
            var triangles = NavMesh.CalculateTriangulation();
            var points = new List<Vector3>();
            var filter = new NavMeshQueryFilter { agentTypeID = support.residents[0].agent.agentTypeID, areaMask = NavMesh.AllAreas };
            for (int i = 0; i < triangles.indices.Length; i += 3)
            {
                var a = triangles.vertices[triangles.indices[i]];
                var b = triangles.vertices[triangles.indices[i + 1]];
                var c = triangles.vertices[triangles.indices[i + 2]];
                var mid = (a + b + c) / 3;
                points.Add(mid);
                points.Add(Vector3.Lerp(mid, a, .68f));
                points.Add(Vector3.Lerp(mid, b, .68f));
                points.Add(Vector3.Lerp(mid, c, .68f));
            }
            var existing = parent.GetComponentsInChildren<IssumAnimal>().ToDictionary(a => a.sourceMesh);
            var occupied = support.residents.Select(a => a.transform.position).Concat(existing.Values.Select(a=>a.spawn)).ToList();
            var blockers = map.GetComponentsInChildren<BoxCollider>().Where(c => c.enabled).ToHashSet();
            var overlap = new Collider[20];
            foreach (var source in map.GetComponentsInChildren<MeshFilter>())
            {
                string name = source.sharedMesh?.name;
                if (string.IsNullOrEmpty(name)) continue;
                string species = name.StartsWith("Sheep-") ? "Sheep" : name.StartsWith("Bull-") ? "Bull" :
                    name.StartsWith("Deer-") ? "Deer" : name == "Plane_0" ? "Bear" : null;
                if (species == null) continue;
                var row = new Entry { mesh = name, species = species };
                report.Add(row);
                if (existing.ContainsKey(name))
                {
                    row.installed=true;
                    row.status="Previously verified and retained";
                    continue;
                }
                if (missingOnly && species != "Sheep")
                {
                    row.status = "Previously withheld; needs the geometry or route recorded in the initial report";
                    continue;
                }
                if (species == "Bear" || name.StartsWith("Deer-ver3") || name.StartsWith("Bull-ver2"))
                {
                    row.status = "Baked asymmetric or low pose needs anatomical weights; preserved as authored";
                    continue;
                }
                var original = source.GetComponent<MeshRenderer>();
                if (original == null || !original.enabled) { row.status = "Missing visible renderer"; continue; }
                Vector3 anchor = original.bounds.center - Vector3.up * original.bounds.extents.y;
                Vector3? spawn = points.Where(p => (p - anchor).sqrMagnitude < 1.45f * 1.45f &&
                    Mathf.Abs(p.y - anchor.y) < .46f && occupied.All(o => (o - p).sqrMagnitude > .19f * .19f))
                    .OrderBy(p => (p - anchor).sqrMagnitude).Where(p => support.HasGround(p,.43f) && Clear(p, blockers, overlap))
                    .Select(p => (Vector3?)p).FirstOrDefault();
                if (spawn == null) { row.status = "No supported nearby spawn"; continue; }
                var walk = new List<Vector3> { spawn.Value };
                foreach (Vector3 sample in points.Where(p => Vector3.Distance(spawn.Value, p) > .37f &&
                    Vector3.Distance(spawn.Value,p) < 1.65f && Mathf.Abs(p.y-spawn.Value.y) < .45f)
                    .OrderBy(p => Mathf.Abs(Vector3.Distance(spawn.Value,p) - .78f)))
                {
                    if (walk.Any(p => (p-sample).sqrMagnitude < .32f*.32f) || !Clear(sample, blockers, overlap)) continue;
                    if (!walk.All(p => Path(p,sample,filter,support) && Path(sample,p,filter,support))) continue;
                    walk.Add(sample);
                    if (walk.Count >= 4) break;
                }
                if (walk.Count < 3) { row.status = "No pair of supported grazing routes"; continue; }

                var actor = new GameObject(name);
                actor.transform.SetParent(parent, false);
                actor.transform.position = spawn.Value;
                if (!Rig(source, original, actor, species, folder, missingOnly, out var legs, out var head, out float length))
                {
                    Object.DestroyImmediate(actor);
                    row.status = "Four separate foot regions or neutral bind pose could not be verified";
                    continue;
                }
                var agent = actor.AddComponent<NavMeshAgent>();
                agent.agentTypeID = filter.agentTypeID;
                agent.height = Mathf.Max(.22f, original.bounds.size.y);
                agent.baseOffset = 0f;
                agent.radius = species == "Sheep" ? .065f : .085f;
                agent.speed = species == "Sheep" ? .25f : .32f;
                agent.acceleration = 1.1f;
                agent.angularSpeed = 240f;
                agent.stoppingDistance = .045f;
                agent.avoidancePriority = 70 + report.Count % 24;
                agent.autoTraverseOffMeshLink = false;
                var animal = actor.AddComponent<IssumAnimal>();
                animal.species = species;
                animal.sourceMesh = name;
                animal.original = original;
                animal.agent = agent;
                animal.legs = legs;
                animal.head = head;
                animal.support = support;
                animal.grazingPoints = walk.Skip(1).Concat(walk.Take(1)).ToArray();
                animal.spawn = spawn.Value;
                animal.stride = Mathf.Clamp(length * .53f, .08f, .30f);
                occupied.Add(spawn.Value);
                original.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(original);
                row.installed = true;
                row.status = "Native mesh with validated four-foot bind and supported grazing paths";
            }
        }

        private static bool Path(Vector3 from, Vector3 to, NavMeshQueryFilter filter, IssumResidentSimulation support)
        {
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(from, to, filter, path) || path.status != NavMeshPathStatus.PathComplete) return false;
            var corners = path.corners;
            for (int i=1;i<corners.Length;i++)
            {
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(corners[i-1],corners[i])/.085f));
                for (int j=0;j<=steps;j++)
                    if (!support.HasGround(Vector3.Lerp(corners[i-1], corners[i],j/(float)steps),.46f)) return false;
            }
            return true;
        }

        private static bool Clear(Vector3 p, HashSet<BoxCollider> blockers, Collider[] buffer)
        {
            int hits = Physics.OverlapSphereNonAlloc(p + Vector3.up*.13f,.105f,buffer,~0,QueryTriggerInteraction.Ignore);
            for (int i=0;i<hits;i++) if (buffer[i] is BoxCollider box && blockers.Contains(box)) return false;
            return hits < buffer.Length;
        }

        private static bool Rig(MeshFilter source, MeshRenderer original, GameObject actor, string species, string folder,
            bool normalizeSourceUp, out Transform[] legs, out Transform head, out float length)
        {
            legs = null;
            head = null;
            length = 0;
            var mesh = source.sharedMesh;
            if (!mesh.isReadable || mesh.subMeshCount != 1) return false;
            var vector = species == "Bull" ? Vector3.right : Vector3.forward;
            // In this import glTF's original X changes sign; original Y is not flipped.
            if (species != "Bull") vector = -Vector3.up;
            Vector3 forward = Vector3.ProjectOnPlane(source.transform.TransformVector(vector), Vector3.up);
            if (forward.sqrMagnitude < .00001f) return false;
            actor.transform.rotation = Quaternion.LookRotation(forward);
            Matrix4x4 sourceWorld = source.transform.localToWorldMatrix;
            if (normalizeSourceUp)
            {
                Vector3 nativeUp = sourceWorld.MultiplyVector(Vector3.forward).normalized;
                Vector3 nativeForward = sourceWorld.MultiplyVector(vector).normalized;
                sourceWorld = Matrix4x4.Rotate(Quaternion.Inverse(Quaternion.LookRotation(nativeForward,nativeUp))) * sourceWorld;
            }
            var matrix = normalizeSourceUp ? sourceWorld : Matrix4x4.Rotate(Quaternion.Inverse(actor.transform.rotation)) * sourceWorld;
            var verts = mesh.vertices.Select(v => matrix.MultiplyPoint3x4(v)).ToArray();
            var height = verts.Max(v => v.y) - verts.Min(v => v.y);
            if (height < .11f || height > .95f) return false;
            float minY = verts.Min(v=>v.y);
            var sole = verts.Where(p => p.y < minY + height*.17f).Distinct().ToArray();
            if (sole.Length < 16) return false;
            float midX=(sole.Min(p=>p.x)+sole.Max(p=>p.x))*.5f, midZ=(sole.Min(p=>p.z)+sole.Max(p=>p.z))*.5f;
            Vector3 offset = new Vector3(midX, minY, midZ);
            for (int i=0;i<verts.Length;i++) verts[i]-=offset;
            for (int i=0;i<sole.Length;i++) sole[i]-=offset;
            var set = new List<Vector3>[] { new List<Vector3>(), new List<Vector3>(), new List<Vector3>(), new List<Vector3>() };
            foreach (var p in sole) set[Region(p)].Add(p);
            if (set.Any(s=>s.Count<3)) return false;
            var anchors=set.Select(s=>new Vector3(s.Average(v=>v.x),height*.44f,s.Average(v=>v.z))).ToArray();
            length=anchors.Max(p=>p.z)-anchors.Min(p=>p.z);
            if (length < .08f || anchors.Max(p=>p.x)-anchors.Min(p=>p.x)<.047f) return false;
            var bones=new List<Transform> { Bone(actor.transform,"Torso",Vector3.zero) };
            for (int i=0;i<4;i++) bones.Add(Bone(actor.transform,"Leg "+(i+1),anchors[i]));
            float neck = anchors.Max(v=>v.z)+length*.16f;
            head=Bone(actor.transform,"Head",new Vector3(0,height*.52f,neck));
            bones.Add(head);
            legs=bones.Skip(1).Take(4).ToArray();
            var weights=new BoneWeight[verts.Length];
            for (int i=0;i<verts.Length;i++)
            {
                var v=verts[i];
                float leg=1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.29f,.51f,v.y/height));
                int index=1+Region(v);
                if (v.z>neck && v.y>height*.30f)
                {
                    leg=Mathf.SmoothStep(0,1,Mathf.InverseLerp(neck,neck+length*.2f,v.z));
                    index=5;
                }
                weights[i]=new BoneWeight { boneIndex0=index,boneIndex1=0,weight0=leg,weight1=1f-leg };
            }
            var copy=Object.Instantiate(mesh);
            copy.name=mesh.name+"_AnimalRig";
            copy.vertices=verts;
            var normalMatrix=matrix.inverse.transpose;
            copy.normals=mesh.normals.Select(n=>normalMatrix.MultiplyVector(n).normalized).ToArray();
            var tangents=mesh.tangents;
            if(tangents.Length==verts.Length) copy.tangents=tangents.Select(t =>
            {
                var d=matrix.MultiplyVector(new Vector3(t.x,t.y,t.z)).normalized;
                return new Vector4(d.x,d.y,d.z,t.w*Mathf.Sign(matrix.determinant));
            }).ToArray();
            if(matrix.determinant<0)
            {
                int[] indices=copy.GetTriangles(0);
                for(int i=0;i<indices.Length;i+=3) (indices[i],indices[i+1])=(indices[i+1],indices[i]);
                copy.SetTriangles(indices,0);
            }
            copy.boneWeights=weights;
            copy.bindposes=bones.Select(b=>b.worldToLocalMatrix*actor.transform.localToWorldMatrix).ToArray();
            copy.RecalculateBounds();
            var renderer=actor.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh=copy;
            renderer.sharedMaterials=original.sharedMaterials;
            renderer.rootBone=actor.transform;
            renderer.bones=bones.ToArray();
            Bounds bounds=copy.bounds;
            bounds.Expand(.12f);
            renderer.localBounds=bounds;
            var bake=new Mesh();
            try
            {
                renderer.BakeMesh(bake);
                if (bake.vertexCount!=verts.Length || bake.vertices.Where((v,i)=>(v-verts[i]).sqrMagnitude>1e-6f).Any())
                    return false;
                for (int i=0;i<legs.Length;i++)
                    legs[i].localRotation=Quaternion.Euler(i%2==0 ? 22f : -22f,0,0);
                renderer.BakeMesh(bake);
                var moved=new bool[4];
                var posed=bake.vertices;
                for(int i=0;i<verts.Length;i++)
                    if(verts[i].y<height*.15f && (verts[i]-posed[i]).sqrMagnitude>.00009f) moved[Region(verts[i])]=true;
                if(moved.Any(v=>!v)) return false;
                AssetDatabase.CreateAsset(copy,folder+"/"+copy.name+".asset");
                return true;
            }
            finally
            {
                foreach(var leg in legs) leg.localRotation=Quaternion.identity;
                Object.DestroyImmediate(bake);
                if(!AssetDatabase.Contains(copy)) Object.DestroyImmediate(copy);
            }
        }

        private static int Region(Vector3 p) => (p.x < 0 ? 0 : 2) + (p.z < 0 ? 0 : 1);

        private static Transform Bone(Transform root,string name,Vector3 p)
        {
            var item=new GameObject(name).transform;
            item.SetParent(root,false);
            item.localPosition=p;
            return item;
        }
    }
}

