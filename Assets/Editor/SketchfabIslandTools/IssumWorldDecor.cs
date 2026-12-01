using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    internal sealed class IssumWorldDecor
    {
        private readonly Dictionary<string, Material> palette = new Dictionary<string, Material>();
        private readonly string folder;
        private static readonly Color Timber = new Color(.28f, .16f, .095f);
        private static readonly Color PaleWood = new Color(.49f, .31f, .18f);
        private static readonly Color Plaster = new Color(.69f, .61f, .46f);
        private static readonly Color Stone = new Color(.32f, .33f, .31f);
        private static readonly Color Iron = new Color(.19f, .22f, .23f);
        private static readonly Color Linen = new Color(.87f, .79f, .61f);

        public IssumWorldDecor(string folder) { this.folder = folder; }

        public IssumRoomEntrance Room(IssumDoor door, CharacterController player, Transform parent, Vector3 exterior, int index, int style)
        {
            var room = new GameObject(door.name + " • Interior").transform;
            room.SetParent(parent, false);
            room.SetPositionAndRotation(new Vector3(160f + index % 6 * 4.6f, 18f, 160f + index / 6 * 4.6f),
                Quaternion.LookRotation(-door.outward));
            var portal = door.gameObject.AddComponent<IssumRoomEntrance>();
            portal.door = door;
            portal.room = room;
            portal.player = player;
            portal.islandReturn = new GameObject("Outside threshold").transform;
            portal.islandReturn.SetParent(door.transform);
            portal.islandReturn.position = exterior;
            portal.entry = Marker(room, "Room entry", new Vector3(0, .015f, .54f));
            portal.exit = Marker(room, "Room exit", new Vector3(0, .015f, .13f));
            portal.roomStyle = new[] { "Nhà thợ thủ công", "Nhà thương nhân", "Nhà nông" }[style];
            Color accent = new[] { new Color(.23f, .43f, .40f), new Color(.55f, .19f, .16f), new Color(.37f, .43f, .21f) }[style];
            Shape(room, "Floor", new Vector3(0, -.041f, .83f), new Vector3(1.76f, .082f, 1.78f), "Timber", Timber, true);
            for (int i = 0; i < 8; i++)
                Shape(room, "Floor plank", new Vector3(-.735f + i * .21f, -.005f, .83f),
                    new Vector3(.204f, .016f, 1.67f), i % 2 == 0 ? "Boards" : "Dark boards",
                    i % 2 == 0 ? PaleWood * .86f : PaleWood * .75f);
            Shape(room, "Left wall", new Vector3(-.88f, .42f, .83f), new Vector3(.09f, .84f, 1.75f), "Plaster", Plaster, true);
            Shape(room, "Right wall", new Vector3(.88f, .42f, .83f), new Vector3(.09f, .84f, 1.75f), "Plaster", Plaster, true);
            Shape(room, "Rear wall", new Vector3(0, .42f, 1.69f), new Vector3(1.8f, .84f, .085f), "Plaster", Plaster, true);
            Shape(room, "Front wall L", new Vector3(-.57f, .42f, 0), new Vector3(.67f, .84f, .085f), "Plaster", Plaster, true);
            Shape(room, "Front wall R", new Vector3(.57f, .42f, 0), new Vector3(.67f, .84f, .085f), "Plaster", Plaster, true);
            Shape(room, "Lintel", new Vector3(0, .746f, 0), new Vector3(.47f, .19f, .085f), "Timber", Timber, true);
            Shape(room, "Exit backing", new Vector3(0, .33f, -.065f), new Vector3(.49f, .66f, .035f), "Boards", PaleWood * .86f);
            Shape(room, "Exit latch", new Vector3(.14f, .34f, -.032f), new Vector3(.058f, .035f, .025f), "Iron", Iron);
            Shape(room, "Ceiling", new Vector3(0, .858f, .83f), new Vector3(1.82f, .065f, 1.77f), "Timber", Timber, true);
            for (int i = 0; i < 4; i++)
            {
                float z = .25f + i * .39f;
                Shape(room, "Ceiling beam", new Vector3(0, .803f, z), new Vector3(1.8f, .07f, .053f), "Timber", Timber);
                Shape(room, "Wall stud", new Vector3(-.825f, .43f, z), new Vector3(.057f, .8f, .055f), "Timber", Timber);
                Shape(room, "Wall stud", new Vector3(.825f, .43f, z), new Vector3(.057f, .8f, .055f), "Timber", Timber);
            }
            Shape(room, "Woven rug", new Vector3(0, .008f, .87f), new Vector3(.59f, .012f, .73f), "Cloth " + style, accent);
            Shape(room, "Rug border", new Vector3(0, .013f, 1.19f), new Vector3(.58f, .009f, .035f), "Linen", Linen);
            Shape(room, "Rug border", new Vector3(0, .013f, .55f), new Vector3(.58f, .009f, .035f), "Linen", Linen);
            Vector3 bed = new Vector3(-.58f, 0, 1.14f);
            Shape(room, "Bed frame", bed + Vector3.up * .067f, new Vector3(.35f, .134f, .62f), "Timber", Timber, true);
            Shape(room, "Mattress", bed + Vector3.up * .135f, new Vector3(.327f, .046f, .585f), "Linen", Linen);
            Shape(room, "Blanket", bed + new Vector3(0,.165f,-.075f), new Vector3(.337f,.021f,.401f), "Cloth " + style, accent);
            Shape(room, "Pillow", bed + new Vector3(0,.168f,.215f), new Vector3(.21f,.033f,.106f), "Linen", Linen);
            Shape(room, "Headboard", bed + new Vector3(0,.132f,.312f), new Vector3(.367f,.264f,.038f), "Timber", Timber);
            var table = new Vector3(.56f, 0f, style == 1 ? .82f : 1.10f);
            Shape(room, "Tabletop", table + Vector3.up * .255f, new Vector3(.32f, .045f, .35f), "Boards", PaleWood * .86f, true);
            for (int side = -1; side <= 1; side += 2)
                for (int end = -1; end <= 1; end += 2)
                    Shape(room, "Table leg", table + new Vector3(side * .127f, .12f, end * .135f), new Vector3(.044f, .24f, .046f), "Timber", Timber, true);
            Shape(room, "Stool", table + new Vector3(0, .08f, -.29f), new Vector3(.16f,.16f,.15f), "Dark boards", PaleWood * .75f, true);
            Shape(room, "Candle", table + new Vector3(.061f, .30f, .073f), new Vector3(.026f,.051f,.026f), "Linen", Linen);
            Shape(room, "Candle flame", table + new Vector3(.061f, .335f, .073f), new Vector3(.014f,.029f,.016f), "Flame", new Color(1f, .59f, .20f), false, true);
            Shape(room, "Bowl", table + new Vector3(-.057f, .284f,-.047f), new Vector3(.085f,.028f,.068f), "Iron", Iron);
            Shape(room, "Chest", new Vector3(-.58f,.081f,.49f), new Vector3(.27f,.16f,.195f), "Dark boards", PaleWood * .75f, true);
            Shape(room, "Chest lock", new Vector3(-.58f,.105f,.386f), new Vector3(.04f,.045f,.018f), "Iron", Iron);
            if (style == 0)
            {
                Shape(room, "Hearth stone", new Vector3(.45f,.23f,1.56f), new Vector3(.49f,.46f,.235f), "Stone", Stone, true);
                Shape(room, "Firebox", new Vector3(.45f,.13f,1.425f), new Vector3(.26f,.18f,.025f), "Iron", Iron);
                Shape(room, "Embers", new Vector3(.45f,.083f,1.407f), new Vector3(.16f,.027f,.023f), "Flame", new Color(1f,.59f,.20f), false, true);
            }
            else
            {
                for (int shelf = 0; shelf < 3; shelf++)
                    Shape(room, "Shelf", new Vector3(.51f,.16f + shelf*.18f,1.55f), new Vector3(.48f,.04f,.22f), "Timber", Timber, true);
                for (int item = 0; item < 4; item++)
                    Shape(room, style == 1 ? "Trading goods" : "Grain basket",
                        new Vector3(.37f + item*.09f,.224f + item%2*.18f,1.55f), new Vector3(.065f,.09f,.079f),
                        item%2 == 0 ? "Linen" : "Cloth " + style, item%2 == 0 ? Linen : accent);
            }
            var lamp = new GameObject("Warm interior light");
            lamp.transform.SetParent(room, false);
            lamp.transform.localPosition = new Vector3(.18f,.71f,.97f);
            var light = lamp.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 2.05f;
            light.intensity = 2.2f;
            light.color = new Color(1f,.76f,.50f);
            light.shadows = LightShadows.None;
            room.gameObject.SetActive(false);
            return portal;
        }

        public IssumCloudDrift Clouds(Bounds town, Transform parent)
        {
            var cloud = new GameObject("Low-poly clouds");
            cloud.transform.SetParent(parent, false);
            var drift = cloud.AddComponent<IssumCloudDrift>();
            var nodes = new List<Transform>();
            var random = new System.Random(91573);
            for (int index = 0; index < 13; index++)
            {
                var group = new GameObject("Cloud " + (index + 1)).transform;
                group.SetParent(cloud.transform, false);
                float angle = index * 2.399963f;
                float spread = 32f + index % 4 * 4.1f;
                group.position = new Vector3(town.center.x + Mathf.Cos(angle)*spread,
                    town.max.y + 1.1f + index%5 * 1.38f, town.center.z + Mathf.Sin(angle)*spread);
                nodes.Add(group);
                for (int lobe = 0; lobe < 5; lobe++)
                {
                    float size = 1.1f + (float)random.NextDouble() * 1.9f;
                    Shape(group, "Cloud lobe", new Vector3((lobe-2)*1.05f,
                        (float)random.NextDouble() * .65f, (float)random.NextDouble() - .5f),
                        new Vector3(size*1.8f,size*.52f,size*1.22f), lobe%3 == 0 ? "Cloud shade" : "Cloud ivory",
                        lobe%3 == 0 ? new Color(.59f,.70f,.79f) : new Color(.83f,.89f,.91f), false, false, true);
                }
            }
            drift.clusters = nodes.ToArray();
            return drift;
        }

        private static Transform Marker(Transform root, string name, Vector3 position)
        {
            var marker = new GameObject(name).transform;
            marker.SetParent(root, false);
            marker.localPosition = position;
            return marker;
        }

        private GameObject Shape(Transform parent, string name, Vector3 center, Vector3 size, string material, Color color,
            bool collide = false, bool glow = false, bool cloud = false)
        {
            var item = GameObject.CreatePrimitive(cloud ? PrimitiveType.Sphere : PrimitiveType.Cube);
            item.name = name;
            item.transform.SetParent(parent, false);
            item.transform.localPosition = center;
            item.transform.localScale = size;
            if (!collide) Object.DestroyImmediate(item.GetComponent<Collider>());
            var renderer = item.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = MaterialFor(material, color, glow || cloud);
            if (cloud)
            {
                item.GetComponent<MeshFilter>().sharedMesh = CloudGeometry();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            return item;
        }

        private Mesh cloudGeometry;
        private Mesh CloudGeometry()
        {
            if (cloudGeometry != null) return cloudGeometry;
            const int sides = 8, rings = 4;
            var positions = new List<Vector3>();
            var triangles = new List<int>();
            for (int ring = 0; ring < rings; ring++)
                for (int side = 0; side < sides; side++)
                {
                    float phi = Mathf.PI * (ring+.22f)/(rings-.56f);
                    float theta = 2*Mathf.PI*side/sides;
                    positions.Add(new Vector3(Mathf.Cos(theta)*Mathf.Sin(phi), Mathf.Cos(phi),
                        Mathf.Sin(theta)*Mathf.Sin(phi))*.5f);
                }
            for (int ring = 0; ring < rings - 1; ring++)
                for (int side = 0; side < sides; side++)
                {
                    int a = ring*sides+side, b = ring*sides+(side+1)%sides;
                    triangles.AddRange(new[] { a,b,a+sides,b,b+sides,a+sides });
                }
            for (int i = 1; i < sides - 1; i++)
            {
                triangles.AddRange(new[] { 0,i+1,i });
                triangles.AddRange(new[] { 24,24+i,25+i });
            }
            var flat = new List<Vector3>();
            foreach (int index in triangles) flat.Add(positions[index]);
            var mesh = new Mesh { name = "Faceted cloud lobe" };
            mesh.SetVertices(flat);
            for (int i = 0; i < triangles.Count; i++) triangles[i] = i;
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            AssetDatabase.CreateAsset(mesh, folder + "/CloudLobe.asset");
            return cloudGeometry = mesh;
        }

        private Material MaterialFor(string key, Color color, bool unlit)
        {
            if (palette.TryGetValue(key, out Material material)) return material;
            material = new Material(Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit")) { name = key };
            material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .16f);
            AssetDatabase.CreateAsset(material, folder + "/Material_" + key.Replace(' ', '_') + ".mat");
            palette.Add(key, material);
            return material;
        }
    }
}

