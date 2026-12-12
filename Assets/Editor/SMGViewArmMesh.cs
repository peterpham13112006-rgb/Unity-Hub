using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using IslandSurvival.Player;
using Object=UnityEngine.Object;

public static partial class SMGSlumPass
{
 static void SlimViewArms(){Guard();string path=Art+"/Models/SMG4Arms.fbx";var importer=(ModelImporter)AssetImporter.GetAtPath(path);importer.isReadable=true;importer.SaveAndReimport();var source=AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<SkinnedMeshRenderer>();var original=source.sharedMesh;var mesh=Object.Instantiate(original);mesh.name="SMG4 • tay góc nhìn thứ nhất";var positions=original.bindposes.Select(m=>(Vector3)m.inverse.GetColumn(3)).ToArray();var lookup=source.bones.Select((b,i)=>(b.name,i)).ToDictionary(x=>x.name,x=>x.i);var vertices=original.vertices;var weights=original.boneWeights;
  Vector3 Thin(int bone,Vector3 v){string name=source.bones[bone].name;string end=null;float width=1;if(name.StartsWith("UpperArm_")){end=name.Replace("UpperArm_","Forearm_");width=.48f;}else if(name.StartsWith("Forearm_")){end=name.Replace("Forearm_","Hand_");width=.42f;}else if(name.StartsWith("Hand_")){string finger=name.EndsWith("_L")?"ValveBiped.Bip01_R_Finger2":"ValveBiped.Bip01_L_Finger2";if(lookup.ContainsKey(finger))end=finger;width=.50f;}else if(name.Contains("Finger")){var next=source.bones[bone].Cast<Transform>().FirstOrDefault(t=>lookup.ContainsKey(t.name));if(next!=null)end=next.name;width=.55f;}else return v;Vector3 a=positions[bone],b=end!=null&&lookup.TryGetValue(end,out int j)?positions[j]:a+(a-positions[lookup.ContainsKey(source.bones[bone].parent.name)?lookup[source.bones[bone].parent.name]:bone])*.7f;Vector3 axis=b-a;if(axis.sqrMagnitude<.0000001f)return v;Vector3 center=a+axis*Mathf.Clamp01(Vector3.Dot(v-a,axis)/axis.sqrMagnitude);return center+(v-center)*width;}
  for(int i=0;i<vertices.Length;i++){var w=weights[i];var v=vertices[i];vertices[i]=Thin(w.boneIndex0,v)*w.weight0+Thin(w.boneIndex1,v)*w.weight1+Thin(w.boneIndex2,v)*w.weight2+Thin(w.boneIndex3,v)*w.weight3;}mesh.vertices=vertices;mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();mesh=SaveMesh(mesh,"SMG4FirstPersonSlim");var arms=Object.FindObjectsByType<IslandFirstPersonArms>(FindObjectsInactive.Include,FindObjectsSortMode.None).Single(a=>a.name.StartsWith("Tay SMG4"));foreach(var skin in arms.GetComponentsInChildren<SkinnedMeshRenderer>(true)){skin.sharedMesh=mesh;EditorUtility.SetDirty(skin);PrefabUtility.RecordPrefabInstancePropertyModifications(skin);}Save();File.WriteAllText(Report+"/ViewArmMesh.txt","Source skinned mesh, UV and bones retained; forearm/cuff/palm thickness reduced for first-person camera; gameplay character mesh unchanged.");
 }
}

