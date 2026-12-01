using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace IslandSurvival.Environment
{
    // Geometry shared by marine life and new tropical plant varieties.
    public sealed class IslandMeshBuilder
    {
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector2> _uv = new List<Vector2>();
        private readonly List<int>[] _triangles = { new List<int>(), new List<int>(), new List<int>() };
        private int Vertex(Vector3 point, Vector2 uv) { _vertices.Add(point); _uv.Add(uv); return _vertices.Count - 1; }
        private void Triangle(int a,int b,int c,int material) { var list = _triangles[Mathf.Clamp(material,0,2)]; list.Add(a); list.Add(b); list.Add(c); }

        public void Ellipsoid(Vector3 center, Vector3 scale, int material = 0, int underside = -1, int rings = 8, int segments = 14)
        {
            int start = _vertices.Count;
            for (int y = 0; y <= rings; y++)
            {
                float latitude = -Mathf.PI * .5f + Mathf.PI * y / rings;
                for (int x = 0; x < segments; x++)
                {
                    float angle = x * Mathf.PI * 2f / segments;
                    Vertex(center + Vector3.Scale(scale,new Vector3(Mathf.Cos(latitude)*Mathf.Cos(angle),Mathf.Sin(latitude),Mathf.Cos(latitude)*Mathf.Sin(angle))),new Vector2(x/(float)segments,y/(float)rings));
                }
            }
            for (int y = 0; y < rings; y++)
                for (int x = 0; x < segments; x++)
                {
                    int a = start + y*segments+x, b = start+y*segments+(x+1)%segments, d = a+segments, c = b+segments;
                    int slot = underside >= 0 && y < rings/2 ? underside : material;
                    Triangle(a,d,c,slot); Triangle(a,c,b,slot);
                }
        }

        public void Tube(Vector3 a,Vector3 b,float radiusA,float radiusB,int material = 0,int sides = 7)
        {
            Vector3 direction = (b-a).normalized;
            if (direction.sqrMagnitude < .01f) return;
            Vector3 u = Vector3.Cross(direction,Mathf.Abs(direction.z) < .9f ? Vector3.forward : Vector3.right).normalized;
            Vector3 v = Vector3.Cross(direction,u);
            int start = _vertices.Count;
            for (int ring = 0; ring < 2; ring++)
                for (int i = 0; i < sides; i++)
                {
                    float angle = i*Mathf.PI*2f/sides;
                    Vertex((ring == 0 ? a : b) + (u*Mathf.Cos(angle)+v*Mathf.Sin(angle))*(ring == 0 ? radiusA : radiusB),new Vector2(i/(float)sides,ring));
                }
            int bottom = Vertex(a,Vector2.zero), top = Vertex(b,Vector2.one);
            for (int i = 0; i < sides; i++)
            {
                int next = (i+1)%sides;
                Triangle(start+i,start+next,start+sides+next,material);
                Triangle(start+i,start+sides+next,start+sides+i,material);
                Triangle(bottom,start+next,start+i,material);
                Triangle(top,start+sides+i,start+sides+next,material);
            }
        }

        public void Fin(Vector3 a,Vector3 b,Vector3 tip,int material = 0,float thickness = .015f)
        {
            Vector3 n = Vector3.Cross(b-a,tip-a).normalized*thickness;
            int start = _vertices.Count;
            Vertex(a+n,Vector2.zero); Vertex(b+n,Vector2.right); Vertex(tip+n,Vector2.up);
            Vertex(a-n,Vector2.zero); Vertex(b-n,Vector2.right); Vertex(tip-n,Vector2.up);
            Triangle(start,start+1,start+2,material); Triangle(start+5,start+4,start+3,material);
            for (int i = 0; i < 3; i++)
            {
                int next = (i+1)%3;
                Triangle(start+i,start+i+3,start+next+3,material); Triangle(start+i,start+next+3,start+next,material);
            }
        }

        public void Leaf(Vector3 start,Vector3 tip,float width,int material = 1)
        {
            Vector3 along = (tip-start).normalized;
            Vector3 side = Vector3.Cross(Vector3.up,along).normalized;
            if (side.sqrMagnitude < .01f) side = Vector3.right;
            int index = _vertices.Count;
            Vertex(start,Vector2.zero);
            Vertex(Vector3.Lerp(start,tip,.45f)-side*width,new Vector2(0,.45f));
            Vertex(Vector3.Lerp(start,tip,.5f)+Vector3.up*width*.2f,new Vector2(.5f,.5f));
            Vertex(Vector3.Lerp(start,tip,.45f)+side*width,new Vector2(1,.45f));
            Vertex(tip,Vector2.up);
            Triangle(index,index+1,index+2,material); Triangle(index,index+2,index+3,material);
            Triangle(index+1,index+4,index+2,material); Triangle(index+2,index+4,index+3,material);
        }

        public void FishBody(float length,float width,float height,int material = 0)
        {
            const int rings = 9, segments = 14;
            int start = _vertices.Count;
            for (int z = 0; z <= rings; z++)
            {
                float t = z/(float)rings;
                float profile = Mathf.Pow(Mathf.Max(0f,Mathf.Sin(t*Mathf.PI)),.75f) * (.65f + .35f*t);
                for (int i = 0; i < segments; i++)
                {
                    float angle = i*Mathf.PI*2f/segments;
                    Vertex(new Vector3(Mathf.Cos(angle)*width*profile,Mathf.Sin(angle)*height*profile,(t-.5f)*length),new Vector2(t,i/(float)segments));
                }
            }
            for (int z = 0; z < rings; z++)
                for (int i = 0; i < segments; i++)
                {
                    int a=start+z*segments+i,b=start+z*segments+(i+1)%segments,c=b+segments,d=a+segments;
                    int slot = Mathf.Sin((i+.5f)*Mathf.PI*2f/segments) < -.2f ? 1 : material;
                    Triangle(a,b,c,slot); Triangle(a,c,d,slot);
                }
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            if (_vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(_vertices); mesh.SetUVs(0,_uv); mesh.subMeshCount = 3;
            for (int i=0;i<3;i++) mesh.SetTriangles(_triangles[i],i);
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }
    }
}
