using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IslandLife;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    public static class IslandLifeHouseDoorsTools
    {
        internal const string ScenePath = "Assets/Scenes/IslandLifeFinal.unity";
        internal const string Reports = "SketchfabReports/HouseDoors";
        internal const string Exterior = "Vỏ nhà và cửa";
        private const string RootName = "Issum • Cửa và phòng dân cư";
        private const string Output = "Assets/IslandLifeFinal/HouseDoors";

        private sealed class Model
        {
            public IssumDoor door;
            public MeshFilter shell;
        }

        public static void Survey()
        {
            EditorSceneManager.OpenScene(ScenePath);
            var input = Object.FindObjectsByType<IssumDoorInteraction>().Single();
            var doors = Object.FindObjectsByType<IssumDoor>();
            var models = Object.FindObjectsByType<MeshFilter>();
            var houses = KingdomHouses(models);
            var rows = new List<string>{
                $"Player height={input.capsule.height:F3} radius={input.capsule.radius:F3} step={input.capsule.stepOffset:F3} range={input.range:F3}",
                $"Doors={doors.Length} registered={input.doors.Count(d=>d!=null)} single={doors.Count(d=>d.second==null)}",
                $"Portals={doors.Count(d=>d.second==null && d.GetComponent<IssumRoomEntrance>()!=null)}",
                $"Kingdom exterior-only={houses.Length}" };
            rows.AddRange(houses.GroupBy(f=>f.sharedMesh.name).Select(g=>$"{g.Key}: {g.Count()}"));
            foreach(var f in models.Where(f=>f.sharedMesh!=null && f.name.StartsWith("House_",StringComparison.Ordinal) &&
                f.GetComponent<Renderer>() is {enabled:true}))
                rows.Add("Visible House_: "+f.name+" / "+f.sharedMesh.name+" / "+f.transform.position.ToString("F2"));
            foreach(var door in doors.Where(d=>d.second==null))
            {
                var portal=door.GetComponent<IssumRoomEntrance>();
                rows.Add($"{door.name}: room={portal!=null&&portal.room!=null} through={door.throughPassage} "+
                    $"registered={input.doors.Contains(door)} at {door.threshold:F2}");
            }
            Directory.CreateDirectory(Reports);
            File.WriteAllLines(Reports+"/Survey.txt",rows);
        }

        private static MeshFilter[] KingdomHouses(MeshFilter[] models) => models.Where(f=>f.name==Exterior &&
            f.sharedMesh!=null && f.transform.parent!=null && f.transform.parent.parent!=null &&
            f.transform.parent.parent.name=="Nhà quanh sân").OrderBy(f=>f.transform.parent.parent.parent.name,
                StringComparer.Ordinal).ThenBy(f=>f.transform.parent.name,StringComparer.Ordinal).ToArray();

        public static void Build()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Dừng Play và lưu Scene trước khi bổ sung cửa.");
            if(scene.path!=ScenePath)scene=EditorSceneManager.OpenScene(ScenePath);
            if(GameObject.Find(RootName)!=null)return;
            var input=Object.FindObjectsByType<IssumDoorInteraction>().Single();
            var day=Object.FindObjectsByType<FirstDay>().Single();
            var models=KingdomHouses(Object.FindObjectsByType<MeshFilter>());
            if(models.Length==0 || input.doors.Length==0)throw new InvalidDataException("Thiếu dữ liệu nhà hoặc người chơi.");
            var previous=input.doors.Count(d=>d!=null && d.second==null);
            var generation=Output+"/Pass-"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            SketchfabIslandFiles.EnsureAssetFolder(generation);
            var staging=new GameObject("Mẫu tạm cho cửa");
            try
            {
                var interiors=new GameObject(RootName).transform;
                var types=models.GroupBy(f=>f.sharedMesh.name).ToDictionary(g=>g.Key,
                    g=>MakeModel(g.First(),staging.transform,generation,input.capsule));
                var prefabs=MakeRooms(staging.transform,generation);
                var added=new List<IssumDoor>();
                var notes=new List<string>{"Assets: "+generation,$"Nhà có cửa trước khi cập nhật: {previous}."};
                var nav=new NavMeshQueryFilter{agentTypeID=day.coastalAgents[0].agentTypeID,areaMask=day.coastalAgents[0].areaMask};
                Physics.SyncTransforms();
                foreach(var visual in models)
                {
                    var home=visual.transform.parent;
                    var model=types[visual.sharedMesh.name];
                    var door=Object.Instantiate(model.door,home);
                    door.name="Cửa · "+home.name;
                    door.transform.SetLocalPositionAndRotation(model.door.transform.localPosition,model.door.transform.localRotation);
                    door.threshold=door.transform.position;
                    door.outward=Vector3.ProjectOnPlane(door.transform.forward,Vector3.up).normalized;
                    door.throughPassage=false;
                    door.originalBlockers=Array.Empty<BoxCollider>();
                    door.firstAngle=Mathf.Sign(door.firstAngle)*103f;
                    var shell=Object.Instantiate(model.shell,home);
                    shell.name="Vỏ nhà có ô cửa";
                    shell.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                    var renderer=visual.GetComponent<MeshRenderer>();
                    var replacement=shell.GetComponent<MeshRenderer>();
                    replacement.sharedMaterials=renderer.sharedMaterials;
                    GameObjectUtility.SetStaticEditorFlags(shell.gameObject,GameObjectUtility.GetStaticEditorFlags(visual.gameObject));
                    renderer.enabled=false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                    Physics.SyncTransforms();
                    var portal=door.gameObject.AddComponent<IssumRoomEntrance>();
                    portal.door=door;
                    portal.player=input.capsule;
                    portal.islandReturn=Node(door.transform,"Điểm trở ra cửa");
                    if(!FindApproach(door,input.capsule,nav,out var outside,out var floorNav))
                        throw new InvalidDataException($"Không tìm được mặt đứng trước {door.name} tại {door.threshold:F3}");
                    portal.islandReturn.SetPositionAndRotation(outside,Quaternion.LookRotation(door.outward));
                    portal.approachDistance=Mathf.Clamp(door.transform.InverseTransformPoint(outside).z+.038f,.24f,.84f);
                    AttachRoom(portal,interiors,prefabs,added.Count);
                    added.Add(door);
                    notes.Add($"{door.name}: {outside:F2} | cách nền NavMesh {floorNav:F2} m | {portal.roomStyle}.");
                }
                input.doors=input.doors.Concat(added).ToArray();
                EditorUtility.SetDirty(input);
                Object.DestroyImmediate(staging);
                notes.Insert(2,$"Thêm {added.Count} cửa, {types.Count} mẫu vỏ và {prefabs.Length} kiểu phòng. Tổng {previous+added.Count} nhà.");
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene))throw new IOException("Không lưu được Scene.");
                Directory.CreateDirectory(Reports);
                File.WriteAllLines(Reports+"/Layout.txt",notes);
            }
            catch
            {
                EditorSceneManager.OpenScene(ScenePath);
                AssetDatabase.DeleteAsset(generation);
                throw;
            }
        }

        private static Model MakeModel(MeshFilter example,Transform staging,string folder,CharacterController player)
        {
            var source=PrefabUtility.GetCorrespondingObjectFromSource(example.transform.parent.gameObject);
            if(source==null)throw new InvalidDataException("Không tìm thấy prefab nền "+example.transform.parent.name);
            var model=(GameObject)PrefabUtility.InstantiatePrefab(source,staging);
            var visual=model.transform.Find(Exterior);
            var art=Node(staging,"Mẫu "+example.sharedMesh.name);
            var audit=new List<IssumDoorBuilder.Audit>();
            var door=IssumDoorBuilder.Build(visual.gameObject,art,folder,player,audit,housesOnly:true,roomThreshold:true).Single();
            var shell=art.Find("Fixed original geometry "+example.sharedMesh.name).GetComponent<MeshFilter>();
            Object.DestroyImmediate(shell.GetComponent<MeshCollider>());
            Object.DestroyImmediate(model);
            return new Model{door=door,shell=shell};
        }

        private static GameObject[] MakeRooms(Transform staging,string folder)
        {
            var design=new IssumInteriorDesign(folder);
            var roomFolder=folder+"/Rooms";
            SketchfabIslandFiles.EnsureAssetFolder(roomFolder);
            var placeholder=Node(staging,"Nội thất mẫu").gameObject.AddComponent<IssumDoor>();
            placeholder.outward=Vector3.back;
            var socket=placeholder.gameObject.AddComponent<IssumRoomEntrance>();
            int[] addresses={0,1,2,3,4,5,6,8,10,12,15,18,22,25,27,28};
            var prefabs=new GameObject[addresses.Length];
            for(int i=0;i<prefabs.Length;i++)
            {
                int address=addresses[i];
                var layout=design.House(staging,placeholder,address,false,i%4!=0);
                design.Connect(socket,layout.room,.55f,.78f);
                layout.room.name=IssumInteriorDesign.HouseUses[address];
                layout.room.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                prefabs[i]=PrefabUtility.SaveAsPrefabAsset(layout.room.gameObject,roomFolder+$"/Room-{i+1:D2}.prefab");
                Object.DestroyImmediate(layout.room.gameObject);
            }
            return prefabs;
        }

        private static void AttachRoom(IssumRoomEntrance portal,Transform root,GameObject[] rooms,int index)
        {
            var prefab=rooms[(index*7)%rooms.Length];
            var room=(GameObject)PrefabUtility.InstantiatePrefab(prefab,root);
            room.name=portal.door.name+" • "+prefab.name;
            portal.room=room.transform;
            portal.room.SetPositionAndRotation(new Vector3(245+index%9*5.5f,18,246+index/9*5.5f),
                Quaternion.LookRotation(-portal.door.outward));
            portal.entry=portal.room.Find("Arrive");
            portal.exit=portal.room.Find("Walk out");
            portal.exitCover=new[]{portal.room.Find("Interior entrance shadow").GetComponent<Renderer>()};
            portal.roomStyle=prefab.name;
            if(portal.entry==null || portal.exit==null || room.activeSelf)
                throw new InvalidDataException("Mẫu phòng mất ngưỡng hoặc chưa tắt: "+prefab.name);
        }

        private static bool FindApproach(IssumDoor door,CharacterController player,NavMeshQueryFilter filter,out Vector3 outside,out float navGap)
        {
            outside=default;
            navGap=0f;
            float radius=player.radius;
            float height=player.height;
            foreach(float reach in new[]{.31f,.38f,.45f,.52f,.61f,.70f,.79f})
            foreach(float side in new[]{0f,-.055f,.055f,-.095f,.095f})
            {
                Vector3 p=door.threshold+door.outward*reach+door.transform.right*side;
                var hits=Physics.RaycastAll(p+Vector3.up*.40f,Vector3.down,.94f,~0,QueryTriggerInteraction.Ignore);
                foreach(var hit in hits.Where(h=>h.normal.y>.61f && Mathf.Abs(h.point.y-door.threshold.y)<.36f)
                    .OrderBy(h=>Mathf.Abs(h.point.y-door.threshold.y)))
                {
                    if(hit.collider.transform.IsChildOf(door.transform.parent))continue;
                    p.y=hit.point.y+.018f;
                    if(Physics.CheckCapsule(p+Vector3.up*(radius+.016f),p+Vector3.up*(height-radius),radius*.91f,~0,QueryTriggerInteraction.Ignore))
                        continue;
                    if(!NavMesh.SamplePosition(p+door.outward*.27f,out var nav,.90f,filter) || Mathf.Abs(nav.position.y-p.y)>.42f)
                        continue;
                    outside=p;
                    navGap=Vector3.Distance(nav.position,p);
                    return true;
                }
            }
            return false;
        }

        private static Transform Node(Transform parent,string name)
        {
            var item=new GameObject(name).transform;
            item.SetParent(parent,false);
            return item;
        }
    }
}
