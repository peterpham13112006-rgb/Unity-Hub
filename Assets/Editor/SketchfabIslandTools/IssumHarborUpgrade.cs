using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IslandLife;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static FloatingIslandDefense.EditorTools.CoastalLand;
using Object=UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    internal static class IssumHarborUpgrade
    {
        private const string Root = "Issum Harbor District";
        internal const string Menu = "Tools/Island Life/Harbor/";
        private static readonly Vector3 Farm = new Vector3(-35.80f,5.84f,-12.40f);

        [MenuItem(Menu + "1 - Install Harbor District")]
        private static void Install()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=CoastalPhase.ScenePath || scene.isDirty || SceneManager.sceneCount!=1)
                throw new InvalidOperationException("Open the saved IslandLifeCoastal scene.");
            if(GameObject.Find(Root)!=null) return;
            string stamp=DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            string reports=SketchfabIslandFiles.FullPath("SketchfabReports/IssumHarbor");
            Directory.CreateDirectory(reports);
            File.Copy(SketchfabIslandFiles.FullPath(scene.path),Path.Combine(reports,"Coast.before-"+stamp+".unity.bak"));
            var protectedBefore=SketchfabIslandFiles.Snapshot(SketchfabIslandFiles.VerifySource());
            var path=SketchfabIslandFiles.OutputBase+"/IssumHarbor_"+stamp;
            try
            {
                SketchfabIslandFiles.EnsureAssetFolder(path);
                var notes=Object.FindObjectsByType<CoastalFieldNotes>().Single();
                var root=new GameObject(Root).transform;
                var district=root.gameObject.AddComponent<HarborLife>();
                district.atmosphere=Object.FindObjectsByType<CoastalAtmosphere>().Single();
                var oak=Surface(path+"/Oak.mat",new Color(.45f,.26f,.125f));
                var trim=Surface(path+"/Trim.mat",new Color(.235f,.138f,.092f));
                var linen=Surface(path+"/Canvas.mat",new Color(.91f,.79f,.58f));
                var rust=Surface(path+"/Red.mat",new Color(.63f,.20f,.13f));
                var teal=Surface(path+"/Teal.mat",new Color(.13f,.42f,.41f));
                var brass=Surface(path+"/Brass.mat",new Color(.93f,.61f,.20f));
                var leaf=Surface(path+"/Leaf.mat",new Color(.32f,.52f,.21f));
                var bloom=Surface(path+"/Flowers.mat",new Color(.85f,.48f,.50f));
                Vector3 harbor=notes.landingPoints[0].position;
                var deck=notes.transform.GetComponentsInChildren<BoxCollider>().Where(c=>c.name=="Sàn bến gỗ")
                    .OrderBy(c=>(c.bounds.center-harbor).sqrMagnitude).First();
                Vector3 seaward=Vector3.ProjectOnPlane(deck.bounds.center-harbor,Vector3.up).normalized;
                Vector3 shoreward=-seaward;
                Vector3 lateral=Vector3.Cross(Vector3.up,seaward);
                var afloat=new Transform[3];
                for(int i=0;i<3;i++)
                {
                    var point=deck.bounds.center+seaward*(1.5f+i*3.4f)+lateral*(i==1?-2.15f:2.1f+i*.47f);
                    point.y=SeaLevel+.12f;
                    afloat[i]=Node(root,new[]{"Thuyền buồm","Thuyền đánh cá","Thuyền hàng"}[i],point);
                    afloat[i].rotation=Quaternion.LookRotation(seaward);
                    Boat(afloat[i],path,i,oak,trim,linen,i==0?rust:teal);
                }
                district.boats=afloat;
                district.shippingLane=seaward*12f;
                var lamps=new List<Light>();
                for(int i=0;i<4;i++)
                {
                    Vector3 p=deck.transform.TransformPoint(new Vector3(i%2==0?-.46f:.46f,.56f,-.36f+i*.22f));
                    Lantern(root,p,trim,brass,lamps);
                }
                // Leave the checked route and delivery point open by sitting both rows off its center.
                int stalls=0;
                for(int i=0;i<5;i++)
                {
                    var p=harbor+shoreward*(4f+i*1.85f)+lateral*(i%2==0?2.8f:-3.1f);
                    if(!Floor(p,out var floor)) continue;
                    var booth=Node(root,i<2?"Kho và quầy hàng cảng":"Quầy chợ ven biển",floor);
                    booth.rotation=Quaternion.LookRotation(new Vector3(harbor.x-floor.x,0,harbor.z-floor.z));
                    Stall(booth,oak,trim,linen,i%2==0?rust:teal,brass);
                    Lantern(root,floor+lateral*.94f,trim,brass,lamps);
                    stalls++;
                }
                int fencePosts=0;
                for(int i=0;i<13;i++)
                {
                    Vector3 p=Farm+new Vector3(-.8f+i*.42f,0,-1.35f);
                    if(!Floor(p,out var ground)) continue;
                    Box(root,"Cọc rào nông trại",ground+Vector3.up*.19f,new Vector3(.085f,.43f,.085f),trim);
                    if(i!=5 && i!=6 && i<12)
                        Box(root,"Thanh rào",ground+new Vector3(.21f,.26f,0),new Vector3(.44f,.065f,.054f),oak);
                    fencePosts++;
                }
                var rng=new System.Random(121);
                for(int i=0;i<84;i++)
                {
                    Vector3 p=harbor+shoreward*(3+i*.21f)+lateral*((i%2==0?1:-1)*(6.8f+(float)rng.NextDouble()*3.6f));
                    if(!Floor(p,out var ground)) continue;
                    var plant=Node(root,"Cụm cỏ ven lối",ground);
                    for(int blade=0;blade<3;blade++)
                    {
                        var piece=Box(plant,"Lá",new Vector3(blade*.056f,.09f,0),new Vector3(.036f,.16f+blade*.024f,.019f),leaf);
                        piece.localRotation=Quaternion.Euler(0,blade*32,blade*18-16);
                    }
                    if(i%4==0)
                        Shape(plant,"Hoa",PrimitiveType.Sphere,new Vector3(.045f,.22f,0),new Vector3(.085f,.045f,.079f),bloom);
                }
                district.lamps=lamps.ToArray();
                if(stalls<3||fencePosts<8||SketchfabIslandFiles.Changed(protectedBefore).Length>0)
                    throw new InvalidOperationException("Harbor site or protected asset validation failed.");
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene)) throw new IOException("Harbor save failed.");
                File.WriteAllText(Path.Combine(reports,"Install.txt"),$"{scene.path}\n{path}\n{stalls} stalls, {fencePosts} fence posts, {lamps.Count} lights, {afloat.Length} boats");
                Debug.Log("Issum harbor saved.");
            }
            catch
            {
                EditorSceneManager.OpenScene(scene.path,OpenSceneMode.Single);
                throw;
            }
        }

        private static bool Floor(Vector3 p,out Vector3 ground)
        {
            ground=default;
            if(!Physics.Raycast(new Vector3(p.x,21f,p.z),Vector3.down,out var hit,16f,
                   Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) || hit.point.y<SeaLevel+.22f ||
                   hit.point.y>seaHeightLimit || hit.normal.y<.77f) return false;
            ground=hit.point;
            return true;
        }
        private const float seaHeightLimit=8.8f;

        private static Transform Box(Transform parent,string name,Vector3 p,Vector3 size,Material m) =>
            Shape(parent,name,PrimitiveType.Cube,p,size,m);

        private static void Lantern(Transform root,Vector3 p,Material dark,Material brass,List<Light> lamps)
        {
            Box(root,"Trụ đèn",p+Vector3.up*.46f,new Vector3(.08f,.92f,.08f),dark);
            Box(root,"Đèn bến",p+Vector3.up*.92f,new Vector3(.145f,.19f,.145f),brass);
            Box(root,"Chụp đèn",p+Vector3.up*1.035f,new Vector3(.20f,.047f,.20f),dark);
            var l=Node(root,"Ánh đèn",p+Vector3.up*.93f).gameObject.AddComponent<Light>();
            l.type=LightType.Point;l.range=3.2f;l.intensity=1.45f;l.color=new Color(1f,.63f,.25f);
            l.enabled=false; lamps.Add(l);
        }

        private static void Stall(Transform p,Material oak,Material trim,Material linen,Material color,Material goods)
        {
            foreach(int x in new[]{-1,1}) foreach(int z in new[]{-1,1})
                Box(p,"Cột quầy",new Vector3(x*.63f,.49f,z*.38f),new Vector3(.072f,.98f,.07f),trim);
            Box(p,"Quầy gỗ",new Vector3(0,.36f,.22f),new Vector3(1.33f,.10f,.41f),oak);
            for(int i=0;i<8;i++)
                Box(p,"Mái vải",new Vector3((i-3.5f)*.177f,1.01f,.01f),new Vector3(.174f,.04f,1.12f),i%2==0?linen:color)
                    .localRotation=Quaternion.Euler(-11,0,0);
            for(int i=0;i<5;i++)
            {
                Box(p,"Thùng hàng",new Vector3(i*.22f-.46f,.13f,-.30f),new Vector3(.20f,.26f,.26f),i%2==0?oak:trim);
                Shape(p,"Hàng bày",PrimitiveType.Sphere,new Vector3(i*.19f-.37f,.47f,.27f),new Vector3(.135f,.125f,.137f),goods);
            }
        }

        private static void Boat(Transform root,string path,int kind,Material oak,Material trim,Material linen,Material accent)
        {
            float width=kind==1?.56f:kind==0?.88f:1.08f;
            float length=kind==1?2.65f:kind==0?4.15f:5.10f;
            // Rings define a tapered bow and stern with a raised rail and a deck.
            var vertices=new List<Vector3>();
            var triangles=new List<int>();
            var rings=new[]{.14f,.66f,1f,.89f,.12f};
            for(int i=0;i<rings.Length;i++)
            {
                float z=(i-2)*length*.25f;
                float w=width*rings[i];
                float lift=(i==0||i==4)?.19f:0f;
                vertices.AddRange(new[]{new Vector3(-w,.37f+lift,z),new Vector3(-w*.69f,-.18f+lift,z),
                    new Vector3(w*.69f,-.18f+lift,z),new Vector3(w,.37f+lift,z)});
            }
            for(int i=0;i<4;i++) for(int j=0;j<4;j++)
            {
                int a=i*4+j,b=i*4+(j+1)%4;
                triangles.AddRange(new[]{a,b,a+4,b,b+4,a+4,b,a,a+4,b+4,b,a+4});
            }
            var hull=new Mesh{name=root.name+" Hull"};
            hull.SetVertices(vertices); hull.SetTriangles(triangles,0);hull.RecalculateNormals();
            AssetDatabase.CreateAsset(hull,path+"/Hull"+kind+".asset");
            var body=Node(root,"Thân tàu");
            body.gameObject.AddComponent<MeshFilter>().sharedMesh=hull;
            body.gameObject.AddComponent<MeshRenderer>().sharedMaterial=oak;
            for(int j=0;j<2;j++)
                Box(root,"Viền gỗ",new Vector3((j==0?-1:1)*width*.87f,.40f,0),new Vector3(.07f,.11f,length*.55f),trim);
            Box(root,"Khoang hàng",new Vector3(0,.40f,-length*.17f),new Vector3(width,.31f,length*.24f),trim);
            if(kind==1)
            {
                Box(root,"Ghế ngang",new Vector3(0,.43f,length*.15f),new Vector3(width*1.5f,.076f,.23f),oak);
                return;
            }
            float h=kind==0?3.2f:3.5f;
            Box(root,"Cột buồm",Vector3.up*(h*.5f+.3f),new Vector3(.095f,h,.095f),trim);
            Box(root,"Xà ngang",Vector3.up*(h-.16f),new Vector3(width*1.89f,.067f,.075f),trim);
            for(int i=0;i<7;i++)
            {
                float x=(i-3)*width*.247f;
                float curve=1f-Mathf.Abs(i-3)/3f;
                var panel=Box(root,"Tấm buồm",new Vector3(x,h*.66f,.10f+curve*.31f),
                    new Vector3(width*.25f,h*.44f-curve*.18f,.038f),i==0||i==6?accent:linen);
                panel.localRotation=Quaternion.Euler(3, -(i-3)*9f,0);
            }
        }
    }
}
