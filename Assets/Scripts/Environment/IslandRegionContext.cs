using System;
using System.Collections.Generic;
using UnityEngine;

namespace IslandLife
{
    // Use real ground beneath the actor, not overlapping radii around distant work bases.
    public static class IslandRegionContext
    {
        struct Ground { public MeshCollider collider; public int region; }
        static Ground[] ground;
        static CoastalFieldNotes notes;
        static IslandArchipelagoExpansion expansion;
        static readonly string[] names={"Issum","Đảo Rừng","Đảo Mỏ","Đảo Đồng Cỏ","Đảo Bí Ẩn","Bến Đông"};
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){ground=null;notes=null;expansion=null;}
        public static string RegionName(int index)=>index>=0&&index<names.Length?names[index]:"Vùng biển";
        static void Cache()
        {
            if(ground!=null)
            {
                // A full scene reload destroys the cached Unity objects without necessarily reloading assemblies.
                foreach(var entry in ground)if(entry.collider!=null)return;
                ground=null;notes=null;expansion=null;
            }
            if(notes==null)notes=UnityEngine.Object.FindAnyObjectByType<CoastalFieldNotes>();
            expansion=UnityEngine.Object.FindAnyObjectByType<IslandArchipelagoExpansion>();
            var list=new List<Ground>();var registered=new HashSet<MeshCollider>();
            if(expansion!=null)for(int i=0;i<expansion.districts.Length;i++)
            {
                var c=expansion.districts[i].terrain;
                if(c==null)continue;registered.Add(c);list.Add(new Ground{collider=c,region=i});
                var parent=c.transform.parent;
                if(parent!=null)foreach(var connector in parent.GetComponentsInChildren<MeshCollider>())
                    if(connector.name=="Đường nối liên tục • có collider thật"&&registered.Add(connector))
                        list.Add(new Ground{collider=connector,region=i});
            }
            foreach(var c in UnityEngine.Object.FindObjectsByType<MeshCollider>())
            {
                if(registered.Contains(c)||c.sharedMesh==null)continue;string mesh=c.sharedMesh.name;int region=-1;
                for(int i=0;i<5;i++)if(mesh=="Coast_"+i||c.name==new[]{"Issum • Đảo chính","Đảo Rừng","Đảo Mỏ","Đảo Đồng Cỏ","Đảo Bí Ẩn"}[i])region=i;
                if(mesh=="BenDongCoast")region=5;
                if(mesh.StartsWith("mff_island_",StringComparison.Ordinal)||mesh.StartsWith("HighGround-",StringComparison.Ordinal)||mesh.StartsWith("Coastline ",StringComparison.Ordinal))region=0;
                if(region>=0)list.Add(new Ground{collider=c,region=region});
            }
            ground=list.ToArray();
        }
        public static int Resolve(CoastalFieldNotes source)
        {if(source!=null)notes=source;return source!=null&&source.player!=null?RegionFor(source.player.position):-1;}
        public static bool IsGroundSurface(Collider collider)
        {
            Cache();foreach(var entry in ground)if(entry.collider==collider)return true;return false;
        }
        public static bool IsAnnex(Vector3 position,int region)
        {
            Cache();if(expansion==null||region<0||region>=expansion.districts.Length)return false;var c=expansion.districts[region].terrain;
            return c!=null&&c.enabled&&c.Raycast(new Ray(new Vector3(position.x,70,position.z),Vector3.down),out var hit,95)&&hit.point.y>5.3f;
        }
        public static int RegionFor(Vector3 position)
        {
            Cache();if(notes!=null&&notes.landingPoints!=null)for(int i=0;i<notes.landingPoints.Length;i++){var p=notes.landingPoints[i];if(p!=null&&Mathf.Abs(position.y-p.position.y)<3&&Vector3.ProjectOnPlane(position-p.position,Vector3.up).sqrMagnitude<9)return i;}
            int best=-1;float gap=float.MaxValue;
            foreach(var entry in ground)
            {
                var c=entry.collider;if(c==null||!c.enabled||!c.gameObject.activeInHierarchy||!c.bounds.Contains(new Vector3(position.x,c.bounds.center.y,position.z)))continue;
                if(!c.Raycast(new Ray(new Vector3(position.x,70,position.z),Vector3.down),out var hit,95)||hit.point.y<5.25f||hit.point.y>position.y+.32f)continue;
                float distance=position.y-hit.point.y;if(distance<gap-.0001f){gap=distance;best=entry.region;}
            }
            // Timber connectors have their own colliders over water; their owner remains explicit.
            if(best<0&&expansion!=null)for(int i=0;i<expansion.districts.Length;i++){var d=expansion.districts[i];var axis=Vector3.ProjectOnPlane(d.center-d.originalLanding,Vector3.up);float t=Mathf.Clamp01(Vector3.Dot(Vector3.ProjectOnPlane(position-d.originalLanding,Vector3.up),axis)/Mathf.Max(.01f,axis.sqrMagnitude));var closest=d.originalLanding+axis*t;if(Vector3.ProjectOnPlane(position-closest,Vector3.up).sqrMagnitude<2.25f&&Mathf.Abs(position.y-Mathf.Lerp(d.originalLanding.y,6.38f,t))<2)return i;}
            return best;
        }
    }
}
