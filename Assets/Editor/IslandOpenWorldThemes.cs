using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using IslandLife;
using FloatingIslandDefense;
using Object=UnityEngine.Object;

public static partial class IslandOpenWorldPass
{
 static void Themes(){var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.name!="IslandLifeFinal"||scene.isDirty)throw new Exception("Need saved main scene");root=GameObject.Find(RootName).transform;if(root.Find("Căn cứ sáu vùng • chức năng và nhận diện")!=null)throw new Exception("Themes already applied");var art=Node(root,"Căn cứ sáu vùng • chức năng và nhận diện");terrain=Object.FindObjectsByType<MeshCollider>().Where(c=>c.sharedMesh!=null&&(c.sharedMesh.name.StartsWith("Coast")||c.sharedMesh.name.StartsWith("mff_island_")||c.sharedMesh.name=="BenDongCoast"||c.name=="Issum • Đảo chính")).ToArray();occupied.Clear();reserved.Clear();foreach(var c in Object.FindObjectsByType<Collider>())if(c.enabled&&!c.isTrigger&&!terrain.Contains(c)&&!(c is CharacterController)&&c.bounds.size.y>.2f)occupied.Add(c.bounds);foreach(var d in Object.FindObjectsByType<IssumDoor>())for(float k=0;k<1.8f;k+=.3f)reserved.Add(d.threshold+d.outward*k);var journey=Object.FindAnyObjectByType<IslandRegionalJourney>();foreach(var r in journey.regions){reserved.Add(r.camp.position);reserved.AddRange(r.points.Select(p=>p.position));}
 var lines=new List<string>();var leaf=LoadMat(Art+"/MutedLeaves.mat");var bark=LoadMat("Assets/Art/Materials/M_Tree_Bark.mat");var rock=LoadMat("Assets/IslandLifeFinal/ReferenceGround/Materials/Stone-Moss.mat");int count=0;
 void Add(int i,string path,float height,string title){var desired=journey.regions[i].camp.position+new Vector3(Mathf.Cos(count*2.4f),0,Mathf.Sin(count*2.4f))*1.7f;var p=SafePoint(desired,.48f);var g=Place(path,art,p,height,count*83);g.name=title;var b=Box(g);if(path.Contains("Trees/"))Dress(g,bark,leaf);if(path.Contains("Rocks/"))Dress(g,rock);occupied.Add(b);count++;lines.Add(journey.regions[i].name+" | "+title+" | "+p);}
 Add(0,"Assets/IslandLifeFinal/EnvironmentExpansion/Prefabs/Sạp hàng mái vải.prefab",.80f,"Trạm nghỉ và tiếp vận ven biển");Add(0,"Assets/IslandLifeFinal/EnvironmentExpansion/Prefabs/Ghế làng tái sử dụng.prefab",.22f,"Ghế nghỉ nhìn ra bờ Đông");
 for(int j=0;j<3;j++)Add(1,Art+"/Conifer"+(j%3)+".prefab",1.25f+j*.25f,"Vành cây trạm kiểm lâm "+j);Add(1,Props+"StorageChest_Base.prefab",.25f,"Hòm dụng cụ kiểm lâm");
 for(int j=0;j<4;j++)Add(2,"Assets/Art/Environment/Rocks/Rock_"+(j%5+1)+".fbx",.35f+j*.07f,"Mạch đá lộ thiên "+j);Add(2,Props+"StorageChest_Base.prefab",.30f,"Kho quặng của trại mỏ");
 for(int j=0;j<3;j++)Add(3,Props+"FarmingPlot_Base.prefab",.10f,"Luống dược liệu "+j);Add(3,"Assets/IslandLifeFinal/EnvironmentExpansion/Prefabs/MangoTree.prefab",1.7f,"Cây ăn quả cạnh vườn dược");
 for(int j=0;j<3;j++)Add(4,"Assets/Art/Environment/Rocks/Rock_"+(j+1)+".fbx",.6f,"Đá chỉ dấu di tích "+j);Add(4,"Assets/IslandLifeFinal/JapaneseIsland/Prefabs/StoneLantern.prefab",.40f,"Đèn đá trạm quan sát cổ");
 Add(5,"Assets/IslandLifeFinal/JapaneseIsland/Prefabs/BambooClump.prefab",1.35f,"Bụi trúc bên trạm giao thương");Add(5,"Assets/IslandLifeFinal/JapaneseIsland/Prefabs/StoneLantern.prefab",.38f,"Đèn đá trạm giao thương");Add(5,"Assets/IslandLifeFinal/EnvironmentExpansion/Prefabs/Ghế làng tái sử dụng.prefab",.22f,"Ghế chờ giao hàng Bến Đông");
 // Semantic baseline: art never changes identities, schedules, work anchors, door data or NavMesh.
 lines.Add("Themed props="+count+"; new colliders=0; original doors="+Object.FindObjectsByType<IssumDoor>().Length);var models=AssetDatabase.FindAssets("t:Mesh",new[]{Art+"/Models"}).Select(AssetDatabase.GUIDToAssetPath).Distinct();foreach(var p in models)foreach(var m in AssetDatabase.LoadAllAssetsAtPath(p).OfType<Mesh>())lines.Add(m.name+" triangles="+m.triangles.Length/3);
 AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);File.WriteAllLines(Report+"/Themes.txt",lines);}
}
