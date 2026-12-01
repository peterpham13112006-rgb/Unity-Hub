using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    internal sealed class CoastalLand
    {
        internal const float SeaLevel = 5.05f;
        internal static readonly string[] Names = { "Issum • Đảo chính", "Đảo Rừng", "Đảo Mỏ", "Đảo Đồng Cỏ", "Đảo Bí Ẩn" };
        internal static readonly string[] Uses = { "Nông trại", "Thảo mộc", "Quặng sắt", "Hạt giống", "Mảnh bia cổ" };
        private static readonly Color[] Palette = {
            new Color(.48f,.40f,.27f), new Color(.78f,.65f,.43f), new Color(.48f,.55f,.28f),
            new Color(.37f,.47f,.23f), new Color(.31f,.39f,.21f), new Color(.47f,.45f,.38f)
        };
        internal sealed class Island
        {
            public Transform root;
            public MeshCollider ground;
            public Mesh walkable;
            public Vector3 center;
            public Vector3 landing;
            public Vector3 site;
            public Bounds bounds;
        }

        private readonly string folder;
        private readonly Material[] materials;
        internal static readonly Vector3[] Centers = {
            new Vector3(7,0,-3), new Vector3(-75,0,54), new Vector3(77,0,59), new Vector3(-71,0,-60), new Vector3(68,0,-73)
        };
        private static readonly Vector2[] Radii = {
            new Vector2(53,42), new Vector2(25,17), new Vector2(20,20), new Vector2(21,15), new Vector2(17,20)
        };

        internal CoastalLand(string path)
        {
            folder = path;
            materials = Palette.Select((c,i)=>Surface(path+"/Ground_"+i+".mat",c)).ToArray();
        }

        internal Island Create(Transform world, int index, MeshCollider[] originalGround, Vector3 townAnchor)
        {
            Vector3 center = Centers[index];
            Vector2 radius = Radii[index];
            int size = index == 0 ? 151 : 81;
            var vertices = new Vector3[size * size];
            var uv = new Vector2[vertices.Length];
            var layers = Enumerable.Range(0,Palette.Length).Select(_=>new List<int>()).ToArray();
            var walk = new List<int>();
            float stepX = radius.x * 2.28f / (size-1), stepZ = radius.y * 2.28f / (size-1);
            for (int z=0; z<size; z++)
                for (int x=0; x<size; x++)
                {
                    var p = center + new Vector3((x-(size-1)*.5f)*stepX,0,(z-(size-1)*.5f)*stepZ);
                    p.y = Height(p,index,originalGround,townAnchor);
                    vertices[z*size+x] = p;
                    uv[z*size+x] = new Vector2(p.x,p.z)*.24f;
                }
            for (int z=0; z<size-1; z++)
                for (int x=0; x<size-1; x++)
                {
                    int a=z*size+x,b=a+1,c=a+size,d=c+1;
                    AddFace(a,c,b); AddFace(b,c,d);
                }

            void AddFace(int a,int b,int c)
            {
                var point=(vertices[a]+vertices[b]+vertices[c])/3f;
                float n=Mathf.PerlinNoise(point.x*.17f+30,point.z*.16f+29);
                float slope=Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]).normalized.y;
                float min = Mathf.Min(vertices[a].y,Mathf.Min(vertices[b].y,vertices[c].y));
                float path=Mathf.Abs(point.z - townAnchor.z - Mathf.Sin((point.x-townAnchor.x)*.18f)*1.2f);
                bool trail = index==0 && point.x < townAnchor.x+.5f && path < .88f && point.y > SeaLevel+.48f;
                int band=point.y < SeaLevel+.26f ? 0 : point.y < SeaLevel+.78f ? 1 : trail ? 1 :
                    slope<.78f || index==2 && point.y>SeaLevel+2.4f && n>.52f ? 5 : n<.32f ? 4 : n>.64f ? 2 : 3;
                layers[band].Add(a); layers[band].Add(b); layers[band].Add(c);
                if(min > SeaLevel+.24f && slope >= .71f)
                { walk.Add(a);walk.Add(b);walk.Add(c); }
            }

            var renderMesh=new Mesh {name="Coastline " + index};
            renderMesh.vertices=vertices; renderMesh.uv=uv; renderMesh.subMeshCount=layers.Length;
            for(int i=0;i<layers.Length;i++) renderMesh.SetTriangles(layers[i],i);
            renderMesh.RecalculateNormals(); renderMesh.RecalculateBounds();
            AssetDatabase.CreateAsset(renderMesh,folder+"/Coast_"+index+".asset");
            var nav=new Mesh {name="Dry walkable land " + index};
            nav.vertices=vertices;
            nav.SetTriangles(walk,0);
            AssetDatabase.CreateAsset(nav,folder+"/DryLand_"+index+".asset");
            var item=Node(world,Names[index]);
            item.gameObject.AddComponent<MeshFilter>().sharedMesh=renderMesh;
            item.gameObject.AddComponent<MeshRenderer>().sharedMaterials=materials;
            var collision=item.gameObject.AddComponent<MeshCollider>();
            collision.sharedMesh=renderMesh;
            Physics.SyncTransforms();
            var result = new Island {root=item,ground=collision,walkable=nav,bounds=renderMesh.bounds,center=center};
            float dx=index==0 ? -radius.x*.78f : radius.x*.65f;
            Vector3 landing=center+new Vector3(dx,0,index==0?townAnchor.z-center.z:0);
            result.landing=Ground(result,landing);
            result.site=Ground(result,index==0 ? center+new Vector3(-40,0,-7):center+new Vector3(-4,0,2));
            return result;
        }

        internal static Vector3 Ground(Island island, Vector3 p)
        {
            var ray=new Ray(new Vector3(p.x,50,p.z),Vector3.down);
            if (!island.ground.Raycast(ray,out var hit,60f)) throw new InvalidOperationException("Terrain ray missed at "+p);
            return hit.point;
        }

        private static float Height(Vector3 p, int index, MeshCollider[] ground, Vector3 anchor)
        {
            Vector2 radius=Radii[index];
            Vector3 delta=p-Centers[index];
            float x=delta.x/radius.x,z=delta.z/radius.y;
            float angle=Mathf.Atan2(z,x);
            float r=Mathf.Sqrt(x*x+z*z) + .053f*Mathf.Sin(angle*5+.7f*index) + .035f*Mathf.Cos(angle*9);
            float noise=Mathf.PerlinNoise(p.x*.11f+27,p.z*.11f+31)-.5f;
            float profile=SeaLevel + (index==0 ? 4.3f : 3.2f + index*.23f) *
                Mathf.SmoothStep(0,1,Mathf.InverseLerp(1f,.40f,r)) + noise*.85f - 2.35f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.91f,1.15f,r));
            if(index!=0) return profile;
            // Keep the floor of the new land just below occupied, measured parts of Issum. Feather out around the rocky town.
            float westernBlend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(anchor.x-23,anchor.x-6,p.x));
            float terrace=SeaLevel+1.6f + westernBlend*(anchor.y-SeaLevel-1.6f);
            bool approach=p.x<anchor.x+.4f && Mathf.Abs(p.z-anchor.z)<4f && p.x>anchor.x-33;
            float lowTown=profile;
            if (Mathf.Abs(delta.x)<34 && Mathf.Abs(delta.z)<26)
            {
                lowTown = Mathf.Min(profile, Mathf.Lerp(SeaLevel+.96f,SeaLevel+6f,Mathf.InverseLerp(-9f,16f,p.x)));
                var ray=new Ray(new Vector3(p.x,36,p.z),Vector3.down);
                float highest=float.NegativeInfinity;
                foreach(var collider in ground)
                    if(collider.bounds.min.x<=p.x && collider.bounds.max.x>=p.x &&
                       collider.bounds.min.z<=p.z && collider.bounds.max.z>=p.z &&
                       collider.Raycast(ray,out var hit,43f)) highest=Mathf.Max(highest,hit.point.y);
                if(!float.IsNegativeInfinity(highest))
                    return Mathf.Min(highest-.045f,approach?Mathf.Max(lowTown,terrace-.07f):lowTown);
            }
            float trailWeight=approach ? Mathf.SmoothStep(0,1,1-Mathf.Abs(p.z-anchor.z)/4f) : 0;
            return Mathf.Lerp(lowTown,terrace-.045f,trailWeight);
        }

        internal static Material Surface(string path, Color color)
        {
            var material=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor",color);
            material.SetFloat("_Smoothness",.12f);
            AssetDatabase.CreateAsset(material,path);
            return material;
        }

        internal static Transform Node(Transform parent,string name,Vector3 position=default)
        {
            var item=new GameObject(name).transform;
            item.SetParent(parent,false);
            item.localPosition=position;
            return item;
        }

        internal static Transform Shape(Transform parent,string name,PrimitiveType primitive,Vector3 position,Vector3 size,
            Material material,bool collide=false)
        {
            var item=GameObject.CreatePrimitive(primitive);
            item.name=name;
            item.transform.SetParent(parent,false);
            item.transform.localPosition=position;
            item.transform.localScale=size;
            item.GetComponent<MeshRenderer>().sharedMaterial=material;
            if(!collide) Object.DestroyImmediate(item.GetComponent<Collider>());
            return item.transform;
        }
    }
}
