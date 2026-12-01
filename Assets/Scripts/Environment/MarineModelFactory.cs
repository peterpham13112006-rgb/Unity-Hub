using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace IslandSurvival.Environment
{
    public enum MarineSpecies { ReefFish, Shark, Dolphin, Turtle, Ray, Jellyfish }

    public sealed class MarineVisual
    {
        public GameObject root;
        public Transform tail, leftFin, rightFin;
        public LineRenderer[] tentacles;
        public MarineSpecies species;
        public float phase;
    }

    public sealed class MarineModelFactory
    {
        private sealed class Shape { public Mesh body, tail, left, right; public Vector3 tailPosition; }
        private readonly Dictionary<MarineSpecies, Shape> _shapes = new Dictionary<MarineSpecies, Shape>();
        private readonly Dictionary<int, Material[]> _palettes = new Dictionary<int, Material[]>();
        private readonly Dictionary<int, Mesh> _reefMeshes = new Dictionary<int, Mesh>();
        private readonly List<Mesh> _meshes = new List<Mesh>();
        private readonly List<Material> _materials = new List<Material>();
        private readonly Dictionary<Material, Color> _emissions = new Dictionary<Material, Color>();
        private float _night;
        private Mesh _shoreMushroom;

        public Material Material(string name, Color color, float glow = .3f)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, color = color, enableInstancing = true };
            material.SetFloat("_Smoothness",.13f); material.SetFloat("_Metallic",0); material.SetFloat("_Cull",0);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor",color*glow*(.025f+_night));
            _emissions.Add(material,color*glow); _materials.Add(material); return material;
        }

        public Material[] Palette(int key)
        {
            if (_palettes.TryGetValue(key,out var result)) return result;
            Color color;
            switch (key)
            {
                case 0: color = new Color(.12f,.65f,.83f); break;
                case 1: color = new Color(.96f,.55f,.12f); break;
                case 2: color = new Color(.87f,.82f,.22f); break;
                case 3: color = new Color(.15f,.25f,.34f); break;
                case 4: color = new Color(.32f,.54f,.63f); break;
                case 5: color = new Color(.28f,.42f,.17f); break;
                case 6: color = new Color(.28f,.42f,.49f); break;
                case 7: color = new Color(.22f,.8f,.94f); break;
                case 8: color = new Color(.15f,.77f,.69f); break;
                case 9: color = new Color(.68f,.28f,.77f); break;
                case 10: color = new Color(.92f,.43f,.55f); break;
                default: color = new Color(.73f,.76f,.2f); break;
            }
            float glow = key >= 7 ? 2.2f : .25f;
            result = new[] { Material("SeaColor_"+key,color,glow), Material("SeaBelly_"+key,Color.Lerp(color,new Color(.86f,.94f,.83f),.7f),glow*.4f), Material("SeaEyes_"+key,new Color(.008f,.025f,.035f),0) };
            if (key == 7)
            {
                for (int i=0;i<2;i++)
                {
                    var material=result[i]; var tint=material.color; tint.a=.65f; material.color=tint;
                    material.SetFloat("_Surface",1); material.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
                    material.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha); material.SetFloat("_ZWrite",0);
                    material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); material.SetOverrideTag("RenderType","Transparent");
                    material.renderQueue=3000; material.SetShaderPassEnabled("ShadowCaster",false);
                }
            }
            _palettes.Add(key,result); return result;
        }

        private Mesh Save(IslandMeshBuilder builder,string name)
        {
            var mesh = builder.Build(name); _meshes.Add(mesh); return mesh;
        }

        public MarineVisual Creature(MarineSpecies species,Transform parent,int variant)
        {
            if (!_shapes.TryGetValue(species,out var shape)) { shape = BuildShape(species); _shapes.Add(species,shape); }
            int palette = species == MarineSpecies.ReefFish ? variant%3 : (int)species+2;
            var materials = Palette(palette);
            var root = new GameObject(species.ToString()); root.transform.SetParent(parent,false);
            MeshObject("Body",shape.body,materials,root.transform,Vector3.zero);
            var visual = new MarineVisual { root = root, species = species, phase = variant*1.713f };
            if (shape.tail != null) visual.tail = MeshObject("Tail",shape.tail,materials,root.transform,shape.tailPosition).transform;
            if (shape.left != null) visual.leftFin = MeshObject("LeftFlipper",shape.left,materials,root.transform,new Vector3(-.12f,0,.1f)).transform;
            if (shape.right != null) visual.rightFin = MeshObject("RightFlipper",shape.right,materials,root.transform,new Vector3(.12f,0,.1f)).transform;
            if (species == MarineSpecies.Jellyfish)
            {
                visual.tentacles = new LineRenderer[8];
                for (int i=0;i<8;i++)
                {
                    var line = new GameObject("JellyTentacle").AddComponent<LineRenderer>();
                    line.transform.SetParent(root.transform,false); line.useWorldSpace = false; line.positionCount = 7;
                    line.sharedMaterial = materials[0]; line.widthMultiplier = .012f; line.shadowCastingMode = ShadowCastingMode.Off;
                    visual.tentacles[i] = line;
                }
            }
            return visual;
        }

        public GameObject MeshObject(string name,Mesh mesh,Material[] materials,Transform parent,Vector3 position)
        {
            var go = new GameObject(name); go.transform.SetParent(parent,false); go.transform.localPosition = position;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>(); renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off; return go;
        }

        private Shape BuildShape(MarineSpecies species)
        {
            var body = new IslandMeshBuilder(); var tail = new IslandMeshBuilder();
            var left = new IslandMeshBuilder(); var right = new IslandMeshBuilder();
            var shape = new Shape();
            if (species == MarineSpecies.ReefFish)
            {
                body.FishBody(1f,.16f,.24f);
                body.Fin(new Vector3(0,.12f,-.2f),new Vector3(0,.13f,.2f),new Vector3(0,.4f,-.12f),0);
                body.Fin(new Vector3(-.1f,0,.15f),new Vector3(-.1f,-.06f,-.1f),new Vector3(-.32f,-.06f,-.15f),1);
                body.Fin(new Vector3(.1f,0,.15f),new Vector3(.32f,-.06f,-.15f),new Vector3(.1f,-.06f,-.1f),1);
                Eyes(body,.09f,.035f,.36f,.028f);
                tail.Fin(Vector3.zero,new Vector3(0,.23f,-.28f),new Vector3(0,-.23f,-.28f),0);
                shape.tailPosition = Vector3.back*.48f;
            }
            else if (species == MarineSpecies.Shark || species == MarineSpecies.Dolphin)
            {
                bool shark = species == MarineSpecies.Shark;
                float length = shark ? 3.8f : 3.2f;
                body.FishBody(length,shark ? .52f : .39f,shark ? .43f : .35f);
                body.Fin(new Vector3(0,.26f,-.5f),new Vector3(0,.28f,.35f),new Vector3(0,shark ? 1f : .75f,-.12f),0,.035f);
                body.Fin(new Vector3(-.25f,-.1f,.4f),new Vector3(-.3f,-.12f,-.45f),new Vector3(-1.05f,-.24f,-.55f),0,.025f);
                body.Fin(new Vector3(.25f,-.1f,.4f),new Vector3(1.05f,-.24f,-.55f),new Vector3(.3f,-.12f,-.45f),0,.025f);
                Eyes(body,shark ? .24f : .20f,.07f,shark ? 1.3f : 1.1f,.035f);
                if (shark)
                {
                    tail.Fin(Vector3.zero,new Vector3(0,.7f,-.65f),new Vector3(0,.12f,-.35f),0,.035f);
                    tail.Fin(Vector3.zero,new Vector3(0,-.46f,-.5f),new Vector3(0,.05f,-.3f),0,.025f);
                    for (int i=0;i<3;i++)
                        for (int sign=-1;sign<=1;sign+=2)
                            body.Tube(new Vector3(sign*.37f,.10f,.6f+i*.13f),new Vector3(sign*.36f,-.16f,.55f+i*.13f),.012f,.012f,2,5);
                }
                else
                {
                    body.Tube(new Vector3(0,-.07f,1.18f),new Vector3(0,-.07f,1.88f),.13f,.035f,0,10);
                    tail.Fin(Vector3.zero,new Vector3(-.72f,.02f,-.43f),new Vector3(-.25f,0,-.55f),0,.025f);
                    tail.Fin(Vector3.zero,new Vector3(.25f,0,-.55f),new Vector3(.72f,.02f,-.43f),0,.025f);
                }
                shape.tailPosition = Vector3.back*(length*.49f);
            }
            else if (species == MarineSpecies.Turtle)
            {
                body.Ellipsoid(Vector3.zero,new Vector3(.52f,.24f,.68f),0,1);
                body.Ellipsoid(new Vector3(0,0,.77f),new Vector3(.16f,.12f,.24f),1);
                Eyes(body,.12f,.065f,.91f,.027f);
                body.Fin(new Vector3(-.3f,0,-.3f),new Vector3(-.64f,-.02f,-.72f),new Vector3(-.25f,0,-.63f),1);
                body.Fin(new Vector3(.3f,0,-.3f),new Vector3(.25f,0,-.63f),new Vector3(.64f,-.02f,-.72f),1);
                left.Fin(Vector3.zero,new Vector3(-.75f,-.04f,.35f),new Vector3(-.45f,0,-.48f),1,.025f);
                right.Fin(Vector3.zero,new Vector3(.45f,0,-.48f),new Vector3(.75f,-.04f,.35f),1,.025f);
            }
            else if (species == MarineSpecies.Ray)
            {
                body.Ellipsoid(Vector3.zero,new Vector3(.28f,.09f,.55f),0,1);
                body.Tube(new Vector3(0,0,-.45f),new Vector3(0,-.04f,-2f),.035f,.004f,0);
                Eyes(body,.13f,.085f,.3f,.025f);
                left.Fin(new Vector3(0,0,.5f),new Vector3(-1.3f,0,-.1f),new Vector3(0,-.02f,-.7f),0,.02f);
                right.Fin(new Vector3(0,0,.5f),new Vector3(0,-.02f,-.7f),new Vector3(1.3f,0,-.1f),0,.02f);
            }
            else body.Ellipsoid(new Vector3(0,.1f,0),new Vector3(.42f,.23f,.42f),0,1);
            shape.body = Save(body,species+"Body");
            if (species == MarineSpecies.ReefFish || species == MarineSpecies.Shark || species == MarineSpecies.Dolphin) shape.tail = Save(tail,species+"Tail");
            if (species == MarineSpecies.Turtle || species == MarineSpecies.Ray) { shape.left = Save(left,species+"LeftFin"); shape.right = Save(right,species+"RightFin"); }
            return shape;
        }

        private static void Eyes(IslandMeshBuilder mesh,float x,float y,float z,float size)
        {
            mesh.Ellipsoid(new Vector3(-x,y,z),Vector3.one*size,2,-1,5,8);
            mesh.Ellipsoid(new Vector3(x,y,z),Vector3.one*size,2,-1,5,8);
        }

        public Mesh Reef(int variant)
        {
            variant %= 5;
            if (_reefMeshes.TryGetValue(variant,out var mesh)) return mesh;
            var builder = new IslandMeshBuilder();
            if (variant == 0)
            {
                for (int i=0;i<7;i++)
                {
                    float angle = i*Mathf.PI*2/7f;
                    Vector3 origin = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*.25f;
                    Vector3 tip = origin + new Vector3(Mathf.Cos(angle)*.12f,.5f+Mathf.Sin(i*1.9f)*.22f,Mathf.Sin(angle)*.12f);
                    builder.Tube(origin,tip,.065f,.035f,0);
                    builder.Ellipsoid(tip,new Vector3(.065f,.08f,.065f),1,-1,5,8);
                    Vector3 fork = tip+new Vector3(Mathf.Cos(angle)*.18f,.16f,Mathf.Sin(angle)*.18f);
                    builder.Tube(Vector3.Lerp(origin,tip,.6f),fork,.04f,.02f,0);
                }
            }
            else if (variant == 1)
            {
                builder.Tube(Vector3.zero,Vector3.up*.65f,.055f,.018f,0);
                for (int side=-1;side<=1;side+=2)
                    for (int i=0;i<5;i++)
                    {
                        Vector3 start=Vector3.up*(.10f+i*.10f);
                        Vector3 tip=new Vector3(side*(.38f-i*.045f),.30f+i*.10f,Mathf.Sin(i)*.04f);
                        builder.Tube(start,tip,.025f,.012f,0,6);
                        builder.Tube(Vector3.Lerp(start,tip,.6f),tip+Vector3.up*.16f,.016f,.006f,1,5);
                    }
            }
            else if (variant == 2)
            {
                for (int i=0;i<5;i++)
                {
                    float a=i*Mathf.PI*2/5f;
                    Vector3 point=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    builder.Fin(Vector3.up*.06f,point*.38f,Quaternion.Euler(0,30,0)*point*.14f,0,.03f);
                }
            }
            else if (variant == 3)
            {
                builder.Ellipsoid(new Vector3(0,.13f,0),new Vector3(.23f,.16f,.23f),2);
                for(int i=0;i<24;i++)
                {
                    float a=i*2.39996f;float y=.2f+(i%5)*.15f;
                    Vector3 direction=new Vector3(Mathf.Cos(a),y,Mathf.Sin(a)).normalized;
                    builder.Tube(new Vector3(0,.12f,0)+direction*.18f,new Vector3(0,.12f,0)+direction*.38f,.018f,0,2,5);
                }
            }
            else
            {
                for(int i=0;i<7;i++)
                {
                    float a=i*Mathf.PI*2/7f;
                    builder.Leaf(new Vector3(Mathf.Cos(a)*.06f,0,Mathf.Sin(a)*.06f),new Vector3(Mathf.Cos(a)*.25f,.65f+(i%3)*.18f,Mathf.Sin(a)*.25f),.10f,0);
                }
            }
            mesh=Save(builder,"ReefVariety_"+variant);_reefMeshes.Add(variant,mesh);return mesh;
        }

        public Mesh ShoreMushroom()
        {
            if (_shoreMushroom != null) return _shoreMushroom;
            var builder=new IslandMeshBuilder();
            for(int i=0;i<3;i++)
            {
                Vector3 p=new Vector3((i-1)*.22f,0,Mathf.Sin(i*2f)*.15f);
                float height=.25f+i*.10f;
                builder.Tube(p,p+Vector3.up*height,.035f,.025f,1,7);
                builder.Ellipsoid(p+Vector3.up*height,new Vector3(.18f,.085f,.18f),0,1,6,12);
            }
            _shoreMushroom=Save(builder,"CoastalGlowMushroomCluster");return _shoreMushroom;
        }

        public void Animate(MarineVisual visual,float time,float speed)
        {
            float phase=time*speed+visual.phase;
            if (visual.tail != null)
                visual.tail.localRotation=visual.species==MarineSpecies.Dolphin ? Quaternion.Euler(Mathf.Sin(phase)*18,0,0) : Quaternion.Euler(0,Mathf.Sin(phase)*23,0);
            if (visual.leftFin != null) visual.leftFin.localRotation=Quaternion.Euler(0,0,Mathf.Sin(phase)*15);
            if (visual.rightFin != null) visual.rightFin.localRotation=Quaternion.Euler(0,0,-Mathf.Sin(phase)*15);
            if (visual.tentacles != null)
            {
                var body=visual.root.transform.GetChild(0);
                body.localScale=new Vector3(1+Mathf.Sin(phase)*.08f,1-Mathf.Sin(phase)*.12f,1+Mathf.Sin(phase)*.08f);
                for(int i=0;i<visual.tentacles.Length;i++)
                    for(int j=0;j<7;j++)
                    {
                        float a=i*Mathf.PI*2/8f;float t=j/6f;
                        visual.tentacles[i].SetPosition(j,new Vector3(Mathf.Cos(a)*.28f+Mathf.Sin(phase+t*4+i)*t*.12f,-.04f-t*.9f,Mathf.Sin(a)*.28f+Mathf.Cos(phase+t*4)*t*.1f));
                    }
            }
        }

        public void SetNight(float night)
        {
            _night=Mathf.Clamp01(night);
            foreach(var pair in _emissions) if(pair.Key!=null) pair.Key.SetColor("_EmissionColor",pair.Value*(.025f+_night));
        }
        public void Dispose()
        {
            foreach(var mesh in _meshes) if(mesh!=null) Object.Destroy(mesh);
            foreach(var material in _materials) if(material!=null) Object.Destroy(material);
        }
    }
}
