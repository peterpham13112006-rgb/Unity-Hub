using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using IslandLife;
using IslandSurvival.Player;
using Object = UnityEngine.Object;

public static partial class ArchipelagoExpansionPass
{
    static void AddWorkers(FirstDay day)
    {
        if (record == null || record.districts == null || record.districts.Length != 6)
            throw new InvalidOperationException("Build six district surfaces before adding workers.");
        if (root.Find("Cư dân nghề mới • không đổi NPC gốc") != null)
            throw new InvalidOperationException("District workers already installed.");
        var layer = Node(root, "Cư dân nghề mới • không đổi NPC gốc");
        string[][] occupations = {
            new[] { "Thợ sửa tàu và dụng cụ", "Phân loại hàng thương cảng" },
            new[] { "Thợ xưởng cưa", "Soạn kiện gỗ kiểm lâm" },
            new[] { "Thợ vận hành lò rèn", "Kiểm kê quặng và dụng cụ" },
            new[] { "Chăm luống nhà kính", "Chuẩn bị ngũ cốc trong kho" },
            new[] { "Khảo cứu dấu tích", "Bảo dưỡng trạm quan sát" },
            new[] { "Thợ gốm phố nghề", "Chuẩn bị hàng trà" }
        };
        int[] styles = { 1, 0, 1, 0, 1, 4, 2, 0, 4, 1, 1, 0 };
        int made = 0;
        for (int i = 0; i < record.districts.Length; i++)
        {
            var district = record.districts[i];
            if (district.stations == null || district.stations.Length < 5)
                throw new InvalidOperationException("Three accessible work positions missing in " + district.name);
            var workPoints = district.stations.Skip(2).Take(3).ToArray();
            for (int j = 0; j < 2; j++)
            {
                int seed = i * 2 + j;
                string path = "Assets/IslandLifeFinal/SMGSlum/Prefabs/Citizen" + (seed % 14 + 1).ToString("D2") + ".prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) throw new InvalidOperationException("Missing supplied Citizen prefab: " + path);
                var desired = workPoints[j].position + new Vector3(j == 0 ? .14f : -.14f, 0, 0);
                if (!NavMesh.SamplePosition(desired, out var floor, .35f, filter) ||
                    Mathf.Abs(floor.position.y - desired.y) > .25f)
                    throw new InvalidOperationException("Worker spawn off district NavMesh: " + district.name);
                var person = Node(layer, "Thợ khu mới • " + i + " • " + j);
                person.position = floor.position;
                person.rotation = Quaternion.Euler(0, 30 + seed * 47, 0);
                var agent = person.gameObject.AddComponent<NavMeshAgent>();
                agent.enabled = false;
                agent.agentTypeID = agentType;
                agent.radius = .065f;
                agent.height = .46f;
                agent.speed = .24f + .015f * j;
                agent.acceleration = .75f;
                agent.angularSpeed = 170;
                agent.stoppingDistance = .065f;
                agent.baseOffset = 0;
                var visual = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, person)).transform;
                // Keep the imported correction on the prefab child, normalize by visible bounds only.
                var bounds = Box(visual.gameObject);
                visual.localScale *= .46f / Mathf.Max(.001f, bounds.size.y);
                bounds = Box(visual.gameObject);
                visual.position += person.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                var avatar = visual.GetComponentInChildren<IslandBlenderAvatar>();
                if (avatar == null || avatar.animator == null)
                    throw new InvalidOperationException("Citizen has no native locomotion rig: " + path);
                avatar.agent = agent;
                avatar.player = null;
                avatar.animator.applyRootMotion = false;
                foreach (var lod in visual.GetComponentsInChildren<LODGroup>())
                {
                    var levels = lod.GetLODs();
                    if (levels.Length > 0) levels[0].screenRelativeTransitionHeight = .05f;
                    lod.SetLODs(levels);
                    EditorUtility.SetDirty(lod);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(lod);
                }
                var worker = person.gameObject.AddComponent<IslandDistrictWorker>();
                worker.identity = "district-" + i + "-worker-" + j;
                worker.displayName = new[] { "Hải", "Lâm", "Tùng", "Quế", "Khang", "Thạch", "Mộc", "An", "Minh", "Vân", "Hà", "Trúc" }[seed];
                worker.occupation = occupations[i][j];
                worker.districtIndex = i;
                worker.seed = seed;
                worker.workStyle = styles[seed];
                worker.agent = agent;
                worker.avatar = avatar;
                worker.viewer = day != null && day.notes != null ? day.notes.player : null;
                worker.stations = workPoints;
                EditorUtility.SetDirty(worker);
                EditorUtility.SetDirty(avatar);
                EditorUtility.SetDirty(visual);
                PrefabUtility.RecordPrefabInstancePropertyModifications(avatar);
                PrefabUtility.RecordPrefabInstancePropertyModifications(visual);
                agent.enabled = true;
                EditorUtility.SetDirty(agent);
                made++;
            }
        }
        lines.Add("New district workers=" + made + "; distinct Citizen sources=12; original NPCs and Slum crews unchanged");
    }
}
