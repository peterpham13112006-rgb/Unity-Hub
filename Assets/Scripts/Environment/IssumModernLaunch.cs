using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace IslandLife
{
    // An original, decorative launch. No physics, inventory or quest state.
    internal sealed class IssumModernLaunch
    {
        internal const string DisplayName = "Ca no Issum - Modern Launch";
        internal readonly Transform Root;
        internal readonly Vector3 MooredPosition;
        internal readonly Quaternion MooredRotation;
        private readonly Mesh mesh;
        private readonly Material[] materials;

        private IssumModernLaunch(Transform root, Mesh model, Material[] palette)
        {
            Root = root;
            MooredPosition = root.localPosition;
            MooredRotation = root.localRotation;
            mesh = model;
            materials = palette;
        }

        internal static IssumModernLaunch Create(Transform harbor, Transform sailboat, Transform fishingBoat)
        {
            if (sailboat == null || fishingBoat == null ||
                sailboat.parent != harbor || fishingBoat.parent != harbor) return null;

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return null;
            var cross = fishingBoat.localRotation * Vector3.right;
            float side = Vector3.Dot(fishingBoat.localPosition - sailboat.localPosition, cross) < 0f ? -1f : 1f;
            var root = new GameObject(DisplayName).transform;
            root.SetParent(harbor, false);
            root.localPosition = fishingBoat.localPosition + cross * (side * 5.6f);
            root.localRotation = fishingBoat.localRotation * Quaternion.Euler(0f, side * 7f, 0f);

            var palette = new[]
            {
                Finish(shader, "Ivory gelcoat", new Color(.89f,.91f,.89f), .45f),
                Finish(shader, "Petrol blue hull", new Color(.045f,.28f,.35f), .57f, .18f),
                Finish(shader, "Graphite rubber", new Color(.09f,.113f,.134f), .24f),
                Finish(shader, "Smoked windscreen", new Color(.105f,.23f,.29f), .87f, .12f),
                Finish(shader, "Satin aluminium", new Color(.57f,.61f,.64f), .60f, .46f),
                Finish(shader, "Ochre marine upholstery", new Color(.68f,.31f,.10f), .35f),
                Finish(shader, "Port marker", new Color(.72f,.045f,.035f), .55f),
                Finish(shader, "Starboard marker", new Color(.04f,.61f,.33f), .55f)
            };

            var geometry = new Geometry(palette.Length);
            geometry.BuildHull();
            geometry.BuildFittings();
            var mesh = geometry.ToMesh();
            root.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = palette;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            return new IssumModernLaunch(root, mesh, palette);
        }

        internal void Rock(float t)
        {
            float pulse = t * 1.47f + .83f;
            float shortWave = Mathf.Sin(pulse), swell = Mathf.Sin(t * .57f + .6f);
            Root.localPosition = MooredPosition + Vector3.up * (.035f * shortWave + .018f * swell);
            Root.localRotation = MooredRotation *
                Quaternion.Euler(1.5f * Mathf.Cos(pulse * .8f), .65f * swell, 2.45f * Mathf.Sin(pulse * .76f + 1f));
        }

        internal void Release()
        {
            if (Root != null) Object.Destroy(Root.gameObject);
            Object.Destroy(mesh);
            foreach (var material in materials) Object.Destroy(material);
        }

        private static Material Finish(Shader shader, string name, Color tint, float gloss, float metal = 0f)
        {
            var material = new Material(shader) { name = name, color = tint };
            material.SetFloat("_Smoothness",gloss);
            material.SetFloat("_Metallic",metal);
            return material;
        }

        private sealed class Geometry
        {
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<int>[] triangles;
            internal Geometry(int materialCount)
            {
                triangles = new List<int>[materialCount];
                for (int i = 0; i < materialCount; i++) triangles[i] = new List<int>();
            }

            private static Vector3 V(float x,float y,float z) => new Vector3(x,y,z);

            private void Quad(int mat, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
            {
                int i = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                var list = triangles[mat];
                if (Vector3.Dot(Vector3.Cross(b-a,c-a),outward) >= 0f)
                { list.Add(i); list.Add(i+1); list.Add(i+2); list.Add(i); list.Add(i+2); list.Add(i+3); }
                else
                { list.Add(i); list.Add(i+2); list.Add(i+1); list.Add(i); list.Add(i+3); list.Add(i+2); }
            }

            internal void BuildHull()
            {
                float[] z = { -2.35f, -1.93f, -.95f, .35f, 1.30f, 1.92f, 2.44f };
                float[] w = { .73f, .91f, 1.04f, 1.035f, .83f, .53f, .042f };
                float[] y = { .40f, .42f, .42f, .43f, .50f, .61f, .77f };
                float[] strip = { -.03f,.05f,.32f,.38f };
                for (int i=0;i<z.Length-1;i++)
                {
                    for (int side=-1;side<=1;side+=2)
                    {
                        Vector3 Edge(int j,int band) => V(side * w[j] * (band==0 ? .78f : 1f),y[j]-strip[3]+strip[band],z[j]);
                        var outward = V(side,0f,0f);
                        Quad(1,Edge(i,0),Edge(i+1,0),Edge(i+1,1),Edge(i,1),outward);
                        Quad(0,Edge(i,1),Edge(i+1,1),Edge(i+1,2),Edge(i,2),outward);
                        Quad(2,Edge(i,2),Edge(i+1,2),Edge(i+1,3),Edge(i,3),outward);
                        Quad(1,Edge(i,0),Edge(i+1,0),V(0f,y[i+1]-.66f,z[i+1]),V(0f,y[i]-.66f,z[i]),V(side,-1f,0f));
                    }
                    Quad(0,V(-w[i],y[i],z[i]),V(w[i],y[i],z[i]),V(w[i+1],y[i+1],z[i+1]),V(-w[i+1],y[i+1],z[i+1]),Vector3.up);
                }
                Quad(1,V(-w[0]*.78f,.01f,z[0]),V(w[0]*.78f,.01f,z[0]),V(w[0],y[0],z[0]),V(-w[0],y[0],z[0]),Vector3.back);
                Quad(0,V(-w[6]*.78f,.36f,z[6]),V(w[6]*.78f,.36f,z[6]),V(w[6],y[6],z[6]),V(-w[6],y[6],z[6]),Vector3.forward);
            }

            internal void BuildFittings()
            {
                Box(2,V(0,.434f,-.88f),V(1.38f,.065f,2.20f));
                Box(0,V(0,.71f,.53f),V(1.29f,.45f,.67f));
                Box(2,V(0,.96f,.50f),V(1.34f,.07f,.74f));
                var a=V(-.64f,1.00f,.81f); var b=V(.64f,1.00f,.81f);
                var c=V(.55f,1.43f,.42f); var d=V(-.55f,1.43f,.42f);
                Quad(3,a,b,c,d,Vector3.forward);
                Quad(3,a,d,V(-.52f,1.19f,-.02f),V(-.64f,1.00f,-.12f),Vector3.left);
                Quad(3,b,c,V(.52f,1.19f,-.02f),V(.64f,1.00f,-.12f),Vector3.right);
                Bar(4,a,d,.039f); Bar(4,b,c,.039f); Bar(4,d,c,.042f);
                Box(2,V(0,1.66f,-.31f),V(1.53f,.10f,1.43f));
                Box(0,V(0,1.728f,-.31f),V(1.45f,.045f,1.35f));
                for (int side=-1;side<=1;side+=2)
                {
                    Bar(4,V(side*.68f,.50f,-1.08f),V(side*.65f,1.64f,-.85f),.042f);
                    Bar(4,V(side*.62f,1.41f,.41f),V(side*.64f,1.64f,.29f),.039f);
                    Box(5,V(side*.39f,.60f,-.26f),V(.43f,.16f,.46f));
                    Box(5,V(side*.39f,.80f,-.50f),V(.43f,.45f,.13f));
                    Box(2,V(side*.40f,.39f,-2.51f),V(.31f,.65f,.38f));
                    Box(4,V(side*.40f,.65f,-2.52f),V(.295f,.13f,.38f));
                    Box(2,V(side*.40f,.045f,-2.53f),V(.20f,.34f,.17f));
                    Box(side < 0 ? 6 : 7,V(side*.56f,1.77f,.12f),V(.115f,.075f,.16f));
                    Bar(4,V(side*.83f,.46f, .82f),V(side*.73f,.71f,1.23f),.032f);
                    Bar(4,V(side*.73f,.71f,1.23f),V(side*.36f,.86f,1.93f),.032f);
                }
                Box(5,V(0,.61f,-1.64f),V(1.38f,.16f,.41f));
                Box(5,V(0,.78f,-1.87f),V(1.38f,.36f,.14f));
                Box(4,V(0,.73f,1.85f),V(.33f,.043f,.25f));
                Bar(4,V(.35f,1.74f,-.55f),V(.35f,2.21f,-.62f),.026f);
                Box(0,V(.35f,2.05f,-.60f),V(.15f,.085f,.105f));
            }

            private void Bar(int mat, Vector3 a, Vector3 b, float thickness)
            {
                Vector3 delta=b-a;
                BoxAt(mat,(a+b)*.5f,V(thickness,thickness,delta.magnitude),Quaternion.LookRotation(delta));
            }

            private void Box(int mat, Vector3 center, Vector3 size) => BoxAt(mat,center,size,Quaternion.identity);

            private void BoxAt(int mat, Vector3 center, Vector3 size, Quaternion q)
            {
                var h=size*.5f;
                Vector3 At(float x,float y,float z) => center + q * V(x*h.x,y*h.y,z*h.z);
                Quad(mat,At(-1,-1,-1),At(1,-1,-1),At(1,1,-1),At(-1,1,-1),q*Vector3.back);
                Quad(mat,At(-1,-1,1),At(1,-1,1),At(1,1,1),At(-1,1,1),q*Vector3.forward);
                Quad(mat,At(-1,-1,-1),At(-1,-1,1),At(-1,1,1),At(-1,1,-1),q*Vector3.left);
                Quad(mat,At(1,-1,-1),At(1,-1,1),At(1,1,1),At(1,1,-1),q*Vector3.right);
                Quad(mat,At(-1,1,-1),At(1,1,-1),At(1,1,1),At(-1,1,1),q*Vector3.up);
                Quad(mat,At(-1,-1,-1),At(1,-1,-1),At(1,-1,1),At(-1,-1,1),q*Vector3.down);
            }

            internal Mesh ToMesh()
            {
                var m=new Mesh { name="Issum modern launch - low-poly" };
                m.SetVertices(vertices);
                m.subMeshCount=triangles.Length;
                for(int i=0;i<triangles.Length;i++) m.SetTriangles(triangles[i],i,false);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }
    }

}
