using System.Collections.Generic;
using UnityEngine;

namespace IslandSurvival.Environment
{
    // A shared, bounded habitat query. Never equate an arbitrary low Y value
    // with water, and never place a fish using terrain height as its swim Y.
    public static class WildlifeHabitat
    {
        private struct Surface { public Renderer renderer; public Bounds bounds; public float height; public bool ocean; }
        private static readonly List<Surface> Surfaces = new List<Surface>();
        private static Terrain[] _terrains;
        private static WaterZone[] _zones;
        private static float _refreshAt = -1f;
        public static void Invalidate() { _refreshAt=-1f; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { Surfaces.Clear(); _terrains=null; _zones=null; Invalidate(); }
        private static void Refresh()
        {
            if (_terrains!=null && Time.realtimeSinceStartup<_refreshAt) return;
            _refreshAt=Time.realtimeSinceStartup+2f;
            _terrains=Terrain.activeTerrains;
            _zones=Object.FindObjectsByType<WaterZone>(FindObjectsSortMode.None);
            Surfaces.Clear();
            foreach (var name in new[] {"Tropical_Ocean_Water","Freshwater_Lake_Water"})
            {
                var go=GameObject.Find(name); if(go==null) continue;
                var renderer=go.GetComponent<Renderer>(); if(renderer==null) continue;
                Surfaces.Add(new Surface {renderer=renderer,bounds=renderer.bounds,height=go.transform.position.y,ocean=name.StartsWith("Tropical")});
            }
        }
        public static bool TerrainHeight(Vector3 position,out float height)
        {
            Refresh();
            foreach(var terrain in _terrains)
            {
                if(terrain==null || terrain.terrainData==null) continue;
                var local=position-terrain.transform.position;var size=terrain.terrainData.size;
                if(local.x<0 || local.z<0 || local.x>size.x || local.z>size.z) continue;
                height=terrain.SampleHeight(position)+terrain.transform.position.y;return true;
            }
            height=0;return false;
        }
        public static bool SurfaceAt(Vector3 position,out float level,out bool ocean)
        {
            Refresh(); level=float.NegativeInfinity;ocean=false;bool found=false;
            foreach(var surface in Surfaces)
            {
                if(surface.renderer==null || !surface.renderer.gameObject.activeInHierarchy) continue;
                var b=surface.bounds;
                if(position.x<b.min.x || position.x>b.max.x || position.z<b.min.z || position.z>b.max.z || surface.height<=level) continue;
                level=surface.height;ocean=surface.ocean;found=true;
            }
            foreach(var zone in _zones)
            {
                if(zone==null || !zone.isActiveAndEnabled || !zone.Contains(position) || zone.SurfaceHeight<=level) continue;
                level=zone.SurfaceHeight;ocean=zone.ocean;found=true;
            }
            return found;
        }
        public static bool WaterAt(Vector3 position,out float level,out float bed,out bool ocean)
        {
            bed=0;
            if(!SurfaceAt(position,out level,out ocean)) return false;
            if(!TerrainHeight(position,out bed)) bed=level-35f;
            return bed<level-.02f;
        }
        public static bool IsPlanarValid(SpeciesData species,Vector3 position,bool footprint=true)
        {
            if(species==null || !Finite(position)) return false;
            if(!PointValid(species,position)) return false;
            if(!footprint || species.habitat==Habitat.Air) return true;
            float radius=Mathf.Max(.05f,species.bodyRadius);
            for(int i=0;i<8;i++)
            {
                float angle=i*Mathf.PI*.25f;
                if(!PointValid(species,position+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*radius)) return false;
            }
            return true;
        }
        private static bool PointValid(SpeciesData species,Vector3 p)
        {
            bool hasTerrain=TerrainHeight(p,out float bed);
            bool hasSurface=SurfaceAt(p,out float level,out bool ocean);
            if(species.habitat==Habitat.Water)
                return hasSurface && (!species.oceanOnly || ocean) && (!hasTerrain || level-bed>=Mathf.Max(species.minimumDepth,species.halfHeight*2f+.15f));
            if(species.habitat==Habitat.Air) return hasTerrain || hasSurface;
            if(!hasTerrain || (hasSurface && bed<level+.12f)) return false;
            if(species.habitat==Habitat.Land) return true;
            if(!hasSurface || bed>level+species.shoreElevation) return false;
            for(int i=0;i<8;i++)
            {
                float a=i*Mathf.PI*.25f;
                if(WaterAt(p+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*species.shoreWidth,out _,out _,out _)) return true;
            }
            return false;
        }
        public static bool Project(SpeciesData species,Vector3 candidate,out Vector3 result,bool breach=false)
        {
            result=candidate;
            if(!IsPlanarValid(species,candidate)) return false;
            if(species.habitat==Habitat.Water)
            {
                if(!WaterAt(candidate,out float level,out float bed,out _)) return false;
                float bottom=bed+species.halfHeight+.08f;
                float top=level-species.halfHeight-.06f;
                result.y=breach && species.canBreach ? Mathf.Clamp(candidate.y,bottom,level+2f) : Mathf.Clamp(candidate.y,bottom,top);
            }
            else
            {
                bool grounded=TerrainHeight(candidate,out float bed);
                if(species.habitat==Habitat.Air)
                {
                    if(SurfaceAt(candidate,out float level,out _)) bed=Mathf.Max(bed,level);
                    result.y=Mathf.Max(candidate.y,bed+species.flightHeight);
                }
                else if(grounded) result.y=bed;
                else return false;
            }
            return true;
        }
        public static bool SegmentValid(SpeciesData species,Vector3 from,Vector3 to)
        {
            int steps=Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(new Vector2(from.x,from.z),new Vector2(to.x,to.z))/.35f),1,128);
            for(int i=1;i<=steps;i++) if(!IsPlanarValid(species,Vector3.Lerp(from,to,i/(float)steps))) return false;
            return true;
        }
        public static bool FindNearby(SpeciesData species,Vector3 origin,float radius,out Vector3 result)
        {
            if(Project(species,origin,out result)) return true;
            for(float distance=.5f;distance<=radius;distance+=Mathf.Max(.5f,distance*.35f))
                for(int i=0;i<20;i++)
                {
                    float angle=i*2.399963f;
                    var point=origin+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*distance;
                    if(species.habitat==Habitat.Water && SurfaceAt(point,out float water,out _)) point.y=water-species.swimDepth;
                    if(Project(species,point,out result)) return true;
                }
            result=origin;return false;
        }
        public static bool Finite(Vector3 p) => !float.IsNaN(p.x) && !float.IsNaN(p.y) && !float.IsNaN(p.z) && !float.IsInfinity(p.x) && !float.IsInfinity(p.y) && !float.IsInfinity(p.z);
    }
}
