using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace IslandSurvival.Environment
{
    // Builds only when the player starts this island scene. No editor startup hooks,
    // scene rebuilds or asset reimports are needed to populate the existing island.
    [DisallowMultipleComponent]
    public sealed class JungleAtmosphere : MonoBehaviour
    {
        [Header("Forest Density")]
        [Range(80, 600)] public int extraTrees = 320;
        [Range(1, 8)] public int understoryPerTree = 5;
        public float detailViewDistance = 90f;
        public int layoutSeed = 7381;
        public float pathHalfWidth = 2.6f;

        private readonly Vector3 _jungleCenter = new Vector3(-75f, 0f, -25f);
        private readonly Vector3 _poolCenter = new Vector3(43f, 0f, 178f);
        private readonly Vector3[] _path =
        {
            new Vector3(-18,0,-248), new Vector3(-48,0,-174), new Vector3(-84,0,-106),
            new Vector3(-64,0,-35), new Vector3(-38,0,42), new Vector3(6,0,113),
            new Vector3(40,0,169), new Vector3(45,0,188)
        };
        private readonly List<Transform> _treeTemplates = new List<Transform>();
        private readonly List<Transform> _bushTemplates = new List<Transform>();
        private readonly List<Transform> _rockTemplates = new List<Transform>();
        private readonly List<GameObject> _details = new List<GameObject>();
        private readonly List<Vector3> _treePositions = new List<Vector3>();
        private readonly List<WindPart> _wind = new List<WindPart>();
        private readonly List<Material> _ownedMaterials = new List<Material>();
        private readonly List<Mesh> _ownedMeshes = new List<Mesh>();
        private readonly Dictionary<Material, Material> _mossVariants = new Dictionary<Material, Material>();
        private readonly Collider[] _obstacles = new Collider[24];
        private Material[] _greens;
        private Material _leafLitter, _vineMaterial, _mistMaterial;
        private Mesh _fernMesh, _leafMesh;
        private Terrain _terrain;
        private Transform _player;
        private System.Random _random;
        private ParticleSystem _fallingLeaves, _motes, _waterfallMist;
        private Texture2D _mistTexture;
        private float _nextVisibility;

        private sealed class Cell
        {
            public GameObject root;
            public readonly List<Vector3> trees = new List<Vector3>();
            public readonly List<Mesh> meshes = new List<Mesh>();
        }
        private readonly Dictionary<Vector2Int, Cell> _cells = new Dictionary<Vector2Int, Cell>();
        private Transform _generationRoot;
        private Cell _generationCell;
        private Mesh[] _plantVarieties;
        private Material[] _nativeMaterials;
        private const float CellSize = 18f;

        private struct WindPart
        {
            public Transform transform;
            public Quaternion rest;
            public float amplitude, phase;
        }

        public static void EnsureForCurrentScene()
        {
            if (FindAnyObjectByType<JungleAtmosphere>() != null) return;
            var biome = GameObject.Find("Biome_2_TropicalJungle");
            if (biome == null) return;
            new GameObject("Jungle_Atmosphere").AddComponent<JungleAtmosphere>();
        }

        private IEnumerator Start()
        {
            _terrain = Terrain.activeTerrain;
            if (_terrain == null) _terrain = FindAnyObjectByType<Terrain>();
            if (_terrain == null || _terrain.terrainData == null) yield break;
            var player = GameObject.FindWithTag("Player");
            if (player == null) yield break;
            _player = player.transform;
            _random = new System.Random(layoutSeed);
            CollectTemplates();
            MakeMaterials();
            _fernMesh = MakeFern(); _leafMesh = MakeLeaf();
            _ownedMeshes.Add(_fernMesh); _ownedMeshes.Add(_leafMesh);
            _plantVarieties = new[] { TropicalPlantMeshes.Banana(), TropicalPlantMeshes.Bamboo(), TropicalPlantMeshes.TreeFern(), TropicalPlantMeshes.Kapok() };
            _ownedMeshes.AddRange(_plantVarieties);
            _nativeMaterials = new[] { Lit("TropicalBark",new Color(.3f,.21f,.12f)), _greens[1], _greens[0] };
            MakeAmbientEffects();
            while (_player != null)
            {
                TrimCells();
                int cx = Mathf.FloorToInt(_player.position.x / CellSize), cz = Mathf.FloorToInt(_player.position.z / CellSize);
                var wanted = new List<Vector2Int>();
                float radius = Mathf.Clamp(detailViewDistance * .72f,48f,72f);
                int range = Mathf.CeilToInt(radius / CellSize);
                for(int z=cz-range;z<=cz+range;z++)
                    for(int x=cx-range;x<=cx+range;x++)
                    {
                        var key=new Vector2Int(x,z);
                        if(!_cells.ContainsKey(key) && Vector2.Distance(new Vector2((x+.5f)*CellSize,(z+.5f)*CellSize),new Vector2(_player.position.x,_player.position.z))<radius) wanted.Add(key);
                    }
                wanted.Sort((a,b)=>CellDistance(a).CompareTo(CellDistance(b)));
                foreach(var key in wanted)
                {
                    if(_treePositions.Count >= Mathf.Clamp(extraTrees,80,600)) break;
                    var cell=new Cell {root=new GameObject("ForestCell_"+key.x+"_"+key.y)};
                    cell.root.transform.SetParent(transform,false);_cells.Add(key,cell);
                    _generationRoot=cell.root.transform;_generationCell=cell;
                    _random=new System.Random(unchecked(layoutSeed ^ key.x*73856093 ^ key.y*19349663));
                    for(int i=0;i<5;i++)
                    {
                        Vector3 point=new Vector3(key.x*CellSize+Range(1,CellSize-1),0,key.y*CellSize+Range(1,CellSize-1));
                        if(!Ground(ref point) || IsClearing(point,.5f) || Crowded(point)) continue;
                        GameObject tree;
                        if(_treeTemplates.Count==0 || Next()<.18f)
                        {
                            tree=NativePlant(3,point,Range(.9f,1.5f));
                            tree.name="KapokCanopy";
                            var trunk=tree.AddComponent<CapsuleCollider>();trunk.height=6f;trunk.center=Vector3.up*3f;trunk.radius=.42f;
                        }
                        else
                        {
                            var source=_treeTemplates[_random.Next(_treeTemplates.Count)];
                            var renderers=source.GetComponentsInChildren<Renderer>();
                            if(renderers.Length==0) continue;
                            Bounds bounds=renderers[0].bounds;foreach(var r in renderers) bounds.Encapsulate(r.bounds);
                            bool palm=source.name.ToLowerInvariant().Contains("palm");
                            float wantedHeight=palm ? Range(7f,12f) : Range(11f,19f);
                            tree=CloneVisual(source,"JungleCanopy",point,wantedHeight/Mathf.Max(.5f,bounds.size.y),Next()*360f);
                            if(tree==null) continue;
                            AddTrunkCollider(tree,source);
                        }
                        cell.trees.Add(point);_treePositions.Add(point);_details.Add(tree);RegisterWind(tree,.3f);
                        DecorateTree(point);
                        if(i%3==0) AddVines(tree);
                        Vector3 nativePoint=point+new Vector3(Range(-4,4),0,Range(-4,4));
                        if(Ground(ref nativePoint) && !IsClearing(nativePoint,0))
                        {
                            var plant=NativePlant(_random.Next(3),nativePoint,Range(.75f,1.2f));_details.Add(plant);RegisterWind(plant,1.4f);
                        }
                        if(i%2==0) yield return null;
                    }
                    _generationRoot=null;_generationCell=null;
                    yield return null;
                }
                yield return new WaitForSeconds(.6f);
            }
        }

        private float CellDistance(Vector2Int key)
        {
            return Vector2.SqrMagnitude(new Vector2((key.x+.5f)*CellSize-_player.position.x,(key.y+.5f)*CellSize-_player.position.z));
        }

        private void TrimCells()
        {
            var remove=new List<Vector2Int>();
            float distance=Mathf.Max(90f,detailViewDistance+12f);
            foreach(var pair in _cells) if(CellDistance(pair.Key)>distance*distance) remove.Add(pair.Key);
            foreach(var key in remove)
            {
                var cell=_cells[key];
                if(cell.root!=null) Destroy(cell.root);
                foreach(var mesh in cell.meshes) { if(mesh!=null) Destroy(mesh);_ownedMeshes.Remove(mesh); }
                _cells.Remove(key);
            }
            _treePositions.Clear();foreach(var cell in _cells.Values) _treePositions.AddRange(cell.trees);
            _details.RemoveAll(item=>item==null);_wind.RemoveAll(item=>item.transform==null);
        }

        private GameObject NativePlant(int variety,Vector3 position,float scale)
        {
            var plant=MeshObject(variety==0 ? "BroadLeafBanana" : variety==1 ? "BambooGrove" : variety==2 ? "TreeFern" : "KapokCanopy",_plantVarieties[variety],_nativeMaterials[0],position,scale);
            plant.GetComponent<MeshRenderer>().sharedMaterials=_nativeMaterials;
            plant.transform.rotation=Quaternion.Euler(0,Next()*360,0);return plant;
        }

        private void CollectTemplates()
        {
            var biomes = new[] { "Biome_1_StartingBeach", "Biome_2_TropicalJungle", "Biome_3_MountainAndWaterfall", "Biome_4_FreshwaterLake" };
            var names = new HashSet<string>();
            foreach (var name in biomes)
            {
                var biome = GameObject.Find(name);
                if (biome == null) continue;
                foreach (Transform child in biome.transform)
                {
                    string label = child.name.ToLowerInvariant();
                    if (label.StartsWith("missing_") || !names.Add(label) || child.GetComponentInChildren<MeshFilter>() == null) continue;
                    if ((label.Contains("tree") || label.Contains("palm")) && !label.Contains("dead")) _treeTemplates.Add(child);
                    else if (label.Contains("bush")) _bushTemplates.Add(child);
                    else if (label.Contains("rock_") || label.Contains("rock ")) _rockTemplates.Add(child);
                }
            }
        }

        private GameObject CloneVisual(Transform source, string label, Vector3 position, float scale, float yaw)
        {
            var filters = source.GetComponentsInChildren<MeshFilter>();
            if (filters.Length == 0) return null;
            var root = new GameObject(label);
            root.transform.SetParent(_generationRoot != null ? _generationRoot : transform, false);
            foreach (var filter in filters)
            {
                var original = filter.GetComponent<MeshRenderer>();
                if (filter.sharedMesh == null || original == null || !original.enabled) continue;
                var part = new GameObject(filter.name);
                part.transform.SetParent(root.transform, false);
                part.transform.localPosition = source.InverseTransformPoint(filter.transform.position);
                part.transform.localRotation = Quaternion.Inverse(source.rotation) * filter.transform.rotation;
                Vector3 a = filter.transform.lossyScale, b = source.lossyScale;
                part.transform.localScale = new Vector3(a.x / Mathf.Max(.001f, Mathf.Abs(b.x)), a.y / Mathf.Max(.001f, Mathf.Abs(b.y)), a.z / Mathf.Max(.001f, Mathf.Abs(b.z)));
                part.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var renderer = part.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = IslandSurvival.Camera.CanopyVisibility.UnfadedMaterials(original);
                renderer.shadowCastingMode = original.shadowCastingMode;
                renderer.receiveShadows = true;
            }
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            root.transform.localScale = source.localScale * scale;
            return root;
        }

        private void AddTrunkCollider(GameObject tree, Transform template)
        {
            var renderer = template.GetComponentInChildren<Renderer>();
            if (renderer == null) return;
            float height = Mathf.Clamp(renderer.bounds.size.y / Mathf.Max(.01f, template.lossyScale.y) * .65f, 1f, 5f);
            var collider = tree.AddComponent<CapsuleCollider>();
            collider.height = height; collider.radius = .23f; collider.center = Vector3.up * height * .5f;
        }

        private void DecorateTree(Vector3 center)
        {
            for (int i = 0; i < understoryPerTree; i++)
            {
                float angle = Next() * Mathf.PI * 2f;
                Vector3 p = center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * Range(1.2f, 4.7f);
                if (!Ground(ref p) || IsClearing(p, -.5f)) continue;
                GameObject plant;
                if (i % 3 == 0 && _bushTemplates.Count > 0)
                    plant = CloneVisual(_bushTemplates[_random.Next(_bushTemplates.Count)], "JungleUnderstory", p, Range(.45f, .85f), Next() * 360f);
                else
                {
                    plant = MeshObject("JungleFern", _fernMesh, _greens[_random.Next(_greens.Length)], p, Range(.7f, 1.5f));
                    plant.transform.rotation = Quaternion.Euler(0, Next() * 360f, 0);
                }
                if (plant == null) continue;
                _details.Add(plant); RegisterWind(plant, 2.2f);
            }
            if (Next() < .28f && _rockTemplates.Count > 0)
            {
                Vector3 p = center + new Vector3(Range(-3f, 3f), 0, Range(-3f, 3f));
                if (Ground(ref p) && !IsClearing(p, 0))
                {
                    var rock = CloneVisual(_rockTemplates[_random.Next(_rockTemplates.Count)], "MossyJungleStone", p, Range(.35f, .75f), Next() * 360f);
                    if (rock != null)
                    {
                        foreach (var r in rock.GetComponentsInChildren<MeshRenderer>())
                        {
                            var materials = r.sharedMaterials;
                            for (int i = 0; i < materials.Length; i++) materials[i] = MossMaterial(materials[i]);
                            r.sharedMaterials = materials;
                        }
                        _details.Add(rock);
                    }
                }
            }
            var litter=new IslandMeshBuilder();
            bool any=false;
            for(int i=0;i<9;i++)
            {
                Vector3 p=center+new Vector3(Range(-4f,4f),0,Range(-4f,4f));
                if(!Ground(ref p) || IsClearing(p,-1.3f)) continue;
                float angle=Next()*Mathf.PI*2f;Vector3 tip=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*Range(.2f,.4f);
                litter.Leaf(p-center+Vector3.up*.025f,p-center+tip+Vector3.up*.025f,.07f,0);any=true;
            }
            if(any)
            {
                var mesh=litter.Build("ForestLeafLitterCluster");_ownedMeshes.Add(mesh);
                if(_generationCell!=null) _generationCell.meshes.Add(mesh);
                var leaves=MeshObject("ForestLeafLitter",mesh,_leafLitter,center,1f);_details.Add(leaves);
            }
        }

        private void AddVines(GameObject tree)
        {
            var renderers = tree.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            float height = Mathf.Clamp(bounds.size.y / Mathf.Max(.01f, tree.transform.lossyScale.y), 2f, 10f);
            for (int v = 0; v < 2; v++)
            {
                var vine = new GameObject("HangingJungleVine");
                vine.transform.SetParent(tree.transform, false);
                var line = vine.AddComponent<LineRenderer>();
                line.sharedMaterial = _vineMaterial; line.widthMultiplier = .035f;
                line.positionCount = 13; line.useWorldSpace = false;
                line.shadowCastingMode = ShadowCastingMode.Off;
                for (int i = 0; i < 13; i++)
                {
                    float t = i / 12f;
                    float phase = t * 4f + v * Mathf.PI;
                    line.SetPosition(i, new Vector3(Mathf.Sin(phase) * (.3f + t * .35f), height * (.85f - .65f * t), Mathf.Cos(phase) * .45f));
                }
            }
        }

        private bool Ground(ref Vector3 p)
        {
            Vector3 local = p - _terrain.transform.position;
            Vector3 size = _terrain.terrainData.size;
            if (local.x < 0 || local.z < 0 || local.x >= size.x || local.z >= size.z) return false;
            p.y = _terrain.SampleHeight(p) + _terrain.transform.position.y;
            if (IslandWaterEnvironment.Instance != null && IslandWaterEnvironment.Instance.SampleWater(p,out float water,out _) && p.y < water + .05f) return false;
            return p.y > 16.1f && p.y < 49f && _terrain.terrainData.GetInterpolatedNormal(local.x / size.x, local.z / size.z).y > .70f;
        }

        private bool IsClearing(Vector3 p, float margin)
        {
            Vector2 point = new Vector2(p.x, p.z);
            if (Vector2.Distance(point, new Vector2(-64, -35)) < 13f + margin) return true;
            if (Vector2.Distance(point, new Vector2(43, 178)) < 11f + margin) return true;
            for (int i = 1; i < _path.Length; i++)
            {
                Vector2 a = new Vector2(_path[i - 1].x, _path[i - 1].z), b = new Vector2(_path[i].x, _path[i].z);
                Vector2 delta = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(point - a, delta) / delta.sqrMagnitude);
                if (Vector2.Distance(point, a + delta * t) < Mathf.Max(.7f, pathHalfWidth + margin)) return true;
            }
            return false;
        }

        private bool Crowded(Vector3 p)
        {
            foreach (var previous in _treePositions) if ((previous - p).sqrMagnitude < 15f) return true;
            int count = Physics.OverlapSphereNonAlloc(p + Vector3.up, .85f, _obstacles, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!(_obstacles[i] is TerrainCollider) && !_obstacles[i].transform.IsChildOf(transform)) return true;
            return false;
        }

        private void RegisterWind(GameObject root, float amplitude)
        {
            IslandSurvival.Camera.CanopyVisibility.RegisterVegetation(root.transform);
            bool found = false;
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                string name = renderer.name.ToLowerInvariant();
                if (name.Contains("leaf") || name.Contains("leaves") || name.Contains("frond"))
                {
                    _wind.Add(new WindPart { transform = renderer.transform, rest = renderer.transform.localRotation, amplitude = amplitude, phase = Next() * 6.28f });
                    found = true;
                }
            }
            if (!found)
            {
                if (root.GetComponent<MeshRenderer>() != null)
                    _wind.Add(new WindPart { transform = root.transform, rest = root.transform.localRotation, amplitude = amplitude, phase = Next() * 6.28f });
                foreach (Transform child in root.transform)
                    if (child.GetComponent<MeshRenderer>() != null)
                        _wind.Add(new WindPart { transform = child, rest = child.localRotation, amplitude = amplitude, phase = Next() * 6.28f });
            }
        }

        private void MakeMaterials()
        {
            _greens = new[] { Lit("FernOlive", new Color(.27f,.43f,.12f)), Lit("FernLush", new Color(.18f,.36f,.12f)), Lit("FernLight", new Color(.38f,.51f,.19f)), Lit("MossStone", new Color(.32f,.40f,.25f)) };
            _leafLitter = Lit("WarmForestLeaves", new Color(.55f,.36f,.13f));
            _vineMaterial = Lit("ForestVines", new Color(.19f,.27f,.10f));
            _mistMaterial = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            _mistMaterial.SetFloat("_Surface", 1);
            _mistMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            _mistMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            _mistMaterial.SetFloat("_ZWrite", 0);
            _mistMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _mistMaterial.renderQueue = 3000;
            _mistTexture = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            _mistTexture.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float radius = new Vector2((x - 15.5f) / 15.5f, (y - 15.5f) / 15.5f).magnitude;
                    _mistTexture.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1f - radius), 2f)));
                }
            _mistTexture.Apply(false, true);
            _mistMaterial.SetTexture("_BaseMap", _mistTexture);
            _ownedMaterials.Add(_mistMaterial);
        }

        private Material MossMaterial(Material source)
        {
            if (source == null) return _greens[3];
            if (_mossVariants.TryGetValue(source, out var existing)) return existing;
            // Retain the original stone texture instead of replacing the whole rock
            // with flat green paint.
            var material = new Material(source) { name = "Moss_" + source.name, enableInstancing = true };
            material.color = Color.Lerp(source.color, new Color(.35f, .45f, .25f), .6f);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .05f);
            _ownedMaterials.Add(material); _mossVariants.Add(source, material);
            return material;
        }

        private Material Lit(string name, Color color)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, color = color, enableInstancing = true };
            material.SetFloat("_Smoothness", .05f); material.SetFloat("_Metallic", 0); material.SetFloat("_Cull", 0);
            _ownedMaterials.Add(material); return material;
        }

        private GameObject MeshObject(string name, Mesh mesh, Material material, Vector3 position, float scale)
        {
            var go = new GameObject(name); go.transform.SetParent(_generationRoot != null ? _generationRoot : transform, false);
            go.transform.position = position; go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        private Mesh MakeLeaf()
        {
            var mesh = new Mesh { name = "JungleLeaf" };
            mesh.vertices = new[] { Vector3.zero, new Vector3(-.22f,.03f,.4f), new Vector3(0,.1f,.48f), new Vector3(.22f,.03f,.4f), new Vector3(0,0,1) };
            mesh.triangles = new[] {0,1,2,0,2,3,1,4,2,2,4,3};
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }

        private Mesh MakeFern()
        {
            var vertices = new List<Vector3>(); var triangles = new List<int>();
            for (int frond = 0; frond < 7; frond++)
            {
                float angle = frond * Mathf.PI * 2f / 7f;
                Vector3 outward = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                Vector3 side = Vector3.Cross(Vector3.up,outward);
                for (int n = 1; n <= 7; n++)
                {
                    float t = n / 8f;
                    Vector3 start = outward * (t * .85f) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * .38f + .10f);
                    float length = Mathf.Sin(t * Mathf.PI) * .27f + .035f;
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        Vector3 tip = start + side * sign * length + outward * .10f;
                        Vector3 middle = (start + tip) * .5f;
                        int index = vertices.Count;
                        vertices.Add(start); vertices.Add(middle - outward * .045f); vertices.Add(middle + Vector3.up * .035f); vertices.Add(middle + outward * .045f); vertices.Add(tip);
                        foreach (int value in new[] {0,1,2,0,2,3,1,4,2,2,4,3}) triangles.Add(index + value);
                    }
                }
            }
            var mesh = new Mesh { name = "LayeredJungleFern" }; mesh.SetVertices(vertices); mesh.SetTriangles(triangles,0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }

        private void MakeAmbientEffects()
        {
            _fallingLeaves = Particles("WindblownLeaves", new Vector3(28,7,28), 2.5f, .15f, new Color(.66f,.55f,.22f,.6f));
            var falling = _fallingLeaves.main; falling.startLifetime = new ParticleSystem.MinMaxCurve(6f,10f); falling.gravityModifier = .012f;
            var rotation = _fallingLeaves.rotationOverLifetime; rotation.enabled = true; rotation.separateAxes = true;
            rotation.x = new ParticleSystem.MinMaxCurve(-.4f,.4f);
            rotation.y = new ParticleSystem.MinMaxCurve(-1f,1f);
            rotation.z = new ParticleSystem.MinMaxCurve(-.3f,.3f);
            var fallingRenderer = _fallingLeaves.GetComponent<ParticleSystemRenderer>();
            fallingRenderer.renderMode = ParticleSystemRenderMode.Mesh; fallingRenderer.mesh = _leafMesh; fallingRenderer.sharedMaterial = _leafLitter;
            _motes = Particles("ForestLightMotes", new Vector3(24,4,24), 2f, .025f, new Color(1f,.86f,.5f,.22f));
            _waterfallMist = Particles("WaterfallDriftingMist", new Vector3(7,1,5), 3.5f, 1.4f, new Color(.8f,.94f,1f,.08f));
            _waterfallMist.transform.position = new Vector3(45f,19.3f,181f);
        }

        private ParticleSystem Particles(string name, Vector3 box, float rate, float size, Color color)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.playOnAwake = false; main.maxParticles = 90;
            main.startLifetime = 7f; main.startSpeed = .09f; main.startSize = size; main.startColor = color; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = box;
            var emission = ps.emission; emission.rateOverTime = rate;
            var colors = ps.colorOverLifetime; colors.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white,0), new GradientColorKey(Color.white,1) }, new[] { new GradientAlphaKey(0,0), new GradientAlphaKey(1,.2f), new GradientAlphaKey(1,.7f), new GradientAlphaKey(0,1) });
            colors.color = gradient;
            var velocity = ps.velocityOverLifetime; velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = .16f; velocity.y = name.Contains("Leaves") ? -.3f : .05f; velocity.z = .06f;
            var renderer = ps.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = _mistMaterial; renderer.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play(); return ps;
        }

        private void Update()
        {
            if (_player == null) return;
            float time = Time.time;
            float windScale = WeatherSystem.Instance != null && WeatherSystem.Instance.IsRaining ? 1.8f : 1f;
            foreach (var part in _wind)
            {
                if (part.transform == null || !part.transform.gameObject.activeInHierarchy) continue;
                float wave = Mathf.Sin(time * .85f + part.phase) + Mathf.Sin(time * 1.7f + part.phase) * .25f;
                part.transform.localRotation = part.rest * Quaternion.Euler(wave * part.amplitude * windScale,0,wave * part.amplitude * .5f * windScale);
            }
            if (time >= _nextVisibility)
            {
                _nextVisibility = time + .5f;
                float limit = detailViewDistance * detailViewDistance;
                foreach (var detail in _details)
                {
                    if (detail == null) continue;
                    float range = detail.name.Contains("Canopy") ? limit : Mathf.Min(limit,45f*45f);
                    bool visible = (detail.transform.position - _player.position).sqrMagnitude < range;
                    if (detail.activeSelf != visible) detail.SetActive(visible);
                }
            }
            float poolDistance = Vector2.Distance(new Vector2(_player.position.x,_player.position.z),new Vector2(_poolCenter.x,_poolCenter.z));
            bool inForest = _player.position.y > 16.1f && _cells.Count > 0;
            if (_fallingLeaves != null)
            {
                _fallingLeaves.transform.position = _player.position + Vector3.up * 5f;
                _motes.transform.position = _player.position + Vector3.up * 2f;
                var leaves = _fallingLeaves.emission; leaves.enabled = inForest;
                var motes = _motes.emission; motes.enabled = inForest;
                float night=DayNightCycle.Instance != null ? DayNightCycle.Instance.NightFactor : 0f;
                motes.rateOverTime=Mathf.Lerp(2f,5f,night);
                var moteMain=_motes.main;
                moteMain.startColor=Color.Lerp(new Color(1f,.86f,.5f,.22f),new Color(1.7f,2f,.45f,.6f),night);
                var mist = _waterfallMist.emission; mist.enabled = poolDistance < 65f;
            }
        }

        private float Next() => (float)_random.NextDouble();
        private float Range(float low, float high) => Mathf.Lerp(low, high, Next());

        private void OnDestroy()
        {
            foreach (var material in _ownedMaterials) if (material != null) Destroy(material);
            foreach (var mesh in _ownedMeshes) if (mesh != null) Destroy(mesh);
            if (_mistTexture != null) Destroy(_mistTexture);
        }
    }
}
