using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    internal sealed class IssumInteriorDesign
    {
        internal sealed class Layout
        {
            public Transform room;
            public Transform stairsStart, stairsEnd;
            public float floorHeight;
        }

        private readonly string folder;
        private readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        private static readonly Color Oak = new Color(.36f,.22f,.129f);
        private static readonly Color Walnut = new Color(.19f,.105f,.067f);
        private static readonly Color Iron = new Color(.17f,.21f,.24f);
        private static readonly Color Brass = new Color(.67f,.43f,.19f);
        private static readonly Color Linen = new Color(.86f,.76f,.58f);
        private static readonly Color Stone = new Color(.39f,.41f,.42f);
        private static readonly Color Warm = new Color(1f,.75f,.46f);

        // The plan and furnishing set follow each address, independent of hierarchy order.
        internal static readonly string[] HouseUses = {
            "Xưởng mộc", "Tiệm sách", "Nhà thợ may", "Nhà làm vườn", "Bếp bánh", "Xưởng gốm",
            "Nhà thầy thuốc", "Nhà người gác cầu", "Nhà người vẽ bản đồ", "Nhà thợ săn",
            "Tiệm vải", "Nhà nhạc công", "Nhà thu thuế", "Nhà buôn gia vị", "Nhà buôn đèn",
            "Nhà đan giỏ", "Nhà nuôi ong", "Nhà người đưa thư", "Nhà ngư dân", "Xưởng đóng giày",
            "Nhà thảo dược", "Xưởng khắc đá", "Nhà ủ rượu", "Nhà thợ rèn", "Nhà làm đồng hồ",
            "Nhà người chăn cừu", "Quán trọ", "Nhà nấu súp", "Phòng họa sĩ", "Nhà người giữ kho"
        };
        private static readonly int[] Plan = { 0,1,2,3,4,5,1,6,7,6,2,7,7,5,1,3,5,7,6,0,3,0,5,4,0,2,4,4,7,6 };
        private static readonly Color[] Colors = {
            new Color(.29f,.47f,.37f), new Color(.69f,.29f,.22f), new Color(.25f,.37f,.58f),
            new Color(.61f,.44f,.21f), new Color(.42f,.26f,.49f), new Color(.26f,.48f,.49f),
            new Color(.61f,.33f,.21f), new Color(.40f,.49f,.24f)
        };

        internal IssumInteriorDesign(string folder) { this.folder = folder; }

        internal Layout House(Transform parent, IssumDoor door, int address, bool upstairs, bool compact)
        {
            var room = Node(parent, door.name + " • " + HouseUses[address]);
            room.SetPositionAndRotation(new Vector3(160 + address % 8 * 10, 18, 160 + address / 8 * 10),
                Quaternion.LookRotation(-door.outward));
            int style = Plan[address];
            float half = compact ? 1.02f : 1.36f;
            float depth = compact ? (upstairs ? 2.90f : 2.45f) : 3.35f;
            float storey = compact ? .95f : 1.04f;
            Color accent = Colors[(address + style * 2) % Colors.Length];
            Color plaster = Color.Lerp(new Color(.73f,.66f,.52f), accent, .14f + address % 4 * .035f);
            var layout = new Layout { room = room, floorHeight = upstairs ? storey : 0f };
            float height = storey * (upstairs ? 2 : 1);
            Box(room, "Ground floor", 0,-.055f,depth*.5f,half*2,.11f,depth+.015f,Oak,true);
            Boards(room, -half, half, 0, depth, 0);
            Walls(room, half, depth, height, plaster);
            Box(room, "Roof lining", 0,height+.035f,depth*.5f,half*2,.07f,depth,Walnut,true);
            for (int i = 1; i < 5; i++)
            {
                float z = depth*i/5;
                Box(room,"Ceiling joist",0,height-.027f,z,half*2,.06f,.066f,Walnut);
                foreach (int side in new[] {-1,1})
                {
                    Box(room,"Oak wall stud",side*(half-.04f),height*.5f,z,.055f,height,.058f,Walnut);
                    Box(room,"Wainscot cap",side*(half-.046f),.25f,depth*.5f,.045f,.04f,depth,Oak);
                }
            }
            float sideX = (compact ? .69f : .9f) * (upstairs || address % 2 == 0 ? -1 : 1);
            Rug(room, 0,0,1.1f + address%3*.18f, .66f, .9f + address%4*.11f, accent);
            Furnish(room, style, sideX, 0, .94f + address % 3 * .16f, accent);
            float backX = upstairs ? -half*.61f : sideX * -.84f;
            Furnish(room, (style + 1 + address % 5) % 8, backX, 0, depth-.43f, accent);
            Banner(room, upstairs ? -.32f : 0f, .57f, depth-.071f, accent, address);
            LightAt(room, 0,storey-.18f,1.02f, 2.4f, 2.0f, Warm);
            LightAt(room, -.15f,storey-.21f,depth-.49f, 1.85f, 1.5f, Color.Lerp(Warm,Color.white,address%5*.12f));

            if (upstairs)
            {
                float stairX = half-.36f;
                float inner = stairX-.25f;
                float end = depth-.73f;
                Stair(room, stairX, .77f, end, storey, .46f, layout);
                Deck(room, -half, inner, 0, end, storey);
                Deck(room, -half, half, end, depth, storey);
                Box(room,"Upper stair balustrade",inner-.024f,storey+.17f,(end+.77f)*.5f,.045f,.34f,end-.77f,Walnut,true);
                Deck(room, inner, half, 0,.77f,storey);
                Box(room,"Stairwell end rail",(inner+half)*.5f,storey+.17f,.745f,half-inner,.34f,.042f,Walnut,true);
                Bed(room, -half+.35f,storey,1.24f,accent);
                Furnish(room, (style+3)%8,-half+.39f,storey,depth-.45f,accent);
                Rug(room,-.17f,storey,1.47f,.59f,.79f,accent);
                Banner(room,-half*.42f,storey+.59f,depth-.071f,accent,address+2);
                LightAt(room,-.28f,height-.22f,depth*.51f,2.75f,2.3f,Warm);
            }
            else Bed(room, -sideX,0,depth*.56f,accent);
            room.gameObject.SetActive(false);
            return layout;
        }

        internal Layout Castle(Transform parent, IssumDoor[] gates)
        {
            var room = Node(parent, "Issum Castle • Great Hall");
            room.position = new Vector3(153,18,215);
            var layout = new Layout { room = room, floorHeight = 1.24f };
            const float width = 6f, depth = 7f, top = 2.8f;
            Color royal = new Color(.48f,.105f,.14f);
            Box(room,"Castle foundation",0,-.07f,3.5f,6,.14f,7,Stone,true);
            for (int row=0;row<13;row++)
                for (int col=0;col<11;col++)
                    Box(room,"Stone flagstone",-2.72f+col*.544f,.001f,.27f+row*.538f,.534f,.012f,.528f,
                        Stone * (.87f + (row*13+col*3)%7*.025f));

            // One connected hall with entrances on all four walls.
            for (int i = 0; i < gates.Length; i++)
            {
                Vector3[] positions = {new Vector3(0,0,0),new Vector3(3,0,3.5f),new Vector3(0,0,7),new Vector3(-3,0,3.5f)};
                var frame = Node(room,"Arch " + (i+1),positions[i]);
                frame.localRotation = Quaternion.Euler(0,-90f*i,0);
                PortalWall(frame, i%2==0 ? width : depth, top, new Color(.49f,.47f,.42f),
                    Mathf.Max(.56f,gates[i].targetZone.size.x*.9f), Mathf.Max(.81f,gates[i].targetZone.size.y));
            }
            Box(room,"Vault ceiling",0,top,3.5f,6.04f,.14f,7.07f,Stone,true);
            for (int i=0;i<5;i++)
            {
                float z=1.25f+i*1.15f;
                foreach (int side in new[] {-1,1})
                {
                    if(i!=2)
                    {
                        Box(room,"Dressed stone pillar",side*2.22f,1.37f,z,.25f,2.73f,.25f,Stone,true);
                        Box(room,"Pillar base",side*2.22f,.10f,z,.38f,.2f,.38f,Stone,true);
                    }
                }
                Box(room,"Vault rib",0,2.65f,z,6,.22f,.20f,Stone);
            }
            Rug(room,0,0,3.42f,1.18f,4.62f,royal);
            Box(room,"Throne dais",-.86f,.05f,5.95f,1.25f,.10f,.72f,Stone,true);
            Box(room,"Carved throne",-.86f,.34f,6.12f,.48f,.48f,.44f,Walnut,true);
            Box(room,"Crimson throne back",-.86f,.69f,6.31f,.43f,.72f,.09f,royal,true);
            Box(room,"Crown crest",-.86f,1.06f,6.25f,.30f,.089f,.11f,Brass);
            Banner(room,-1.13f,1.3f,6.88f,royal,5);
            Banner(room,1.13f,1.3f,6.88f,royal,5);
            Furnish(room,6,-1.76f,0,1.55f,royal);
            Furnish(room,4,-1.77f,0,4.97f,royal);
            Furnish(room,7,-1.53f,0,6.15f,royal);
            Stair(room,2.62f,4.03f,6.17f,layout.floorHeight,.58f,layout);
            Deck(room,1.13f,3,6.17f,6.92f, layout.floorHeight);
            Deck(room,1.13f,2.29f,4.15f,6.17f, layout.floorHeight);
            Box(room,"Gallery rail",1.15f,1.44f,5.53f,.065f,.40f,2.77f,Walnut,true);
            Box(room,"Gallery side rail",2.30f,1.44f,5.16f,.055f,.40f,2.02f,Walnut,true);
            Box(room,"Gallery front rail",1.71f,1.44f,4.16f,1.12f,.40f,.065f,Walnut,true);
            Furnish(room,1,1.5f,layout.floorHeight,5.1f,royal);
            for (int i=0;i<4;i++) LightAt(room, i%2==0 ? -1.3f:1.3f,1.88f,1.15f+i*1.58f,4.3f,3.2f,Warm);
            room.gameObject.SetActive(false);
            return layout;
        }

        internal void Connect(IssumRoomEntrance portal, Transform frame, float openingWidth, float openingHeight)
        {
            portal.exit = Node(frame,"Walk out");
            portal.entry = Node(frame,"Arrive",new Vector3(0,.024f,.41f));
            float gateHeight = Mathf.Min(openingHeight,.96f);
            var cover = Box(frame,"Interior entrance shadow",0,gateHeight*.5f,-.065f,openingWidth,gateHeight,.028f,Walnut);
            portal.exitCover = new[] { cover.GetComponent<Renderer>() };
            Box(frame,"Collision stop beyond exit",0,gateHeight*.5f,-.11f,openingWidth,gateHeight,.035f,Walnut,true).GetComponent<Renderer>().enabled=false;
        }

        private void Walls(Transform room, float half, float depth, float height, Color plaster)
        {
            foreach (int side in new[] {-1,1})
                Box(room,"Plaster side wall",side*half,height*.5f,depth*.5f,.10f,height,depth,plaster,true);
            Box(room,"Rear wall",0,height*.5f,depth,half*2+.10f,height,.10f,plaster,true);
            PortalWall(room,half*2,height,plaster,.55f,.78f);
        }

        private void PortalWall(Transform frame,float width,float height,Color wall,float opening,float aperture)
        {
            float segment=(width-opening)*.5f;
            foreach(int side in new[] {-1,1})
            {
                Box(frame,"Entrance wall",side*(opening*.5f+segment*.5f),height*.5f,0,segment,height,.13f,wall,true);
                Box(frame," jamb",side*(opening*.5f+.022f),aperture*.5f,.067f,.045f,aperture,.045f,Walnut);
            }
            Box(frame,"Wall over doorway",0,(height+aperture)*.5f,0,opening,height-aperture,.13f,wall,true);
            Box(frame,"Oak lintel",0,aperture+.017f,.074f,opening+.09f,.063f,.057f,Walnut);
        }

        private void Stair(Transform room,float x,float start,float end,float rise,float width,Layout layout)
        {
            int steps=Mathf.CeilToInt(rise/.072f);
            float tread=(end-start)/steps;
            for(int i=0;i<steps;i++)
            {
                float y=rise*(i+1)/steps;
                Box(room,"Oak stair tread",x,y*.5f,start+(i+.5f)*tread,width,y,tread+.002f,i%2==0?Oak:Oak*.9f);
            }
            float run=end-start;
            float length=Mathf.Sqrt(run*run+rise*rise);
            float angle=-Mathf.Atan2(rise,run)*Mathf.Rad2Deg;
            var ramp=Box(room,"Walkable stair slope",x,rise*.5f-.039f,(start+end)*.5f,width,.055f,length,Oak,true);
            ramp.transform.localRotation=Quaternion.Euler(angle,0,0);
            ramp.GetComponent<Renderer>().enabled=false;
            float rail=x-width*.5f;
            var hand=Box(room,"Stair handrail",rail,rise*.5f+.25f,(start+end)*.5f,.045f,.063f,length,Walnut);
            hand.transform.localRotation=Quaternion.Euler(angle,0,0);
            var guard=Box(room,"Stair rail collision",rail,rise*.5f+.14f,(start+end)*.5f,.038f,.30f,length,Walnut,true);
            guard.transform.localRotation=Quaternion.Euler(angle,0,0);
            guard.GetComponent<Renderer>().enabled=false;
            for(int i=0;i<5;i++)
            {
                float t=i/4f;
                Box(room,"Turned stair post",rail,rise*t+.123f,Mathf.Lerp(start,end,t),.052f,.245f,.055f,Walnut);
            }
            layout.stairsStart=Node(room,"Bottom of stairs",new Vector3(x,.024f,start-.22f));
            layout.stairsEnd=Node(room,"Upper landing",new Vector3(x,rise+.025f,end+.21f));
        }

        private void Deck(Transform room,float x0,float x1,float z0,float z1,float y)
        {
            Box(room,"Upper floor joists",(x0+x1)*.5f,y-.045f,(z0+z1)*.5f,x1-x0,.09f,z1-z0,Walnut,true);
            Boards(room,x0,x1,z0,z1,y);
        }

        private void Boards(Transform room,float x0,float x1,float z0,float z1,float y)
        {
            int count=Mathf.Max(1,Mathf.CeilToInt((x1-x0)/.215f));
            float width=(x1-x0)/count;
            for(int i=0;i<count;i++)
                Box(room,"Planed oak",x0+(i+.5f)*width,y+.001f,(z0+z1)*.5f,width-.005f,.012f,z1-z0,
                    Oak * (.87f + i%4*.067f));
        }

        private void Furnish(Transform room,int kind,float x,float y,float z,Color accent)
        {
            switch(kind)
            {
                case 0:
                    Table(room,"Workbench",x,y,z,.43f,.49f);
                    for(int i=0;i<3;i++)
                        Box(room,"Craft tools",x-.13f+i*.122f,y+.324f,z+.028f,.036f,.021f,.14f,Iron).transform.localRotation=Quaternion.Euler(0,i*17f,0);
                    break;
                case 1:
                    Box(room,"Bookcase",x,y+.284f,z,.43f,.57f,.25f,Walnut,true);
                    for(int i=0;i<3;i++)
                        for(int j=0;j<5;j++)
                            Box(room,"Bound volume",x-.15f+j*.072f,y+.094f+i*.175f,z-.132f,.053f,.091f+j%3*.012f,.042f,j%2==0?accent:Linen*.75f);
                    break;
                case 2:
                    Table(room,"Textile counter",x,y,z,.46f,.40f);
                    for(int i=0;i<4;i++)
                        Box(room,"Folded fabric",x-.08f,y+.304f+i*.029f,z,.25f-i*.022f,.028f,.23f,i%2==0?accent:Linen);
                    break;
                case 3:
                    Box(room,"Garden box",x,y+.098f,z,.43f,.195f,.51f,Oak,true);
                    for(int i=0;i<4;i++)
                    {
                        var leaf=Box(room,"Herb leaves",x-.125f+(i%2)*.25f,y+.234f,z-.14f+(i/2)*.28f,.11f,.14f,.096f,Colors[(i+kind)%Colors.Length]);
                        leaf.transform.localRotation=Quaternion.Euler(22,i*57-40,24);
                    }
                    break;
                case 4:
                    Box(room,"Hearth stone hood",x,y+.297f,z,.48f,.595f,.35f,Stone,true);
                    Box(room,"Hearth mouth",x,y+.118f,z-.184f,.32f,.18f,.024f,Iron);
                    Box(room,"Glowing fire",x,y+.075f,z-.20f,.20f,.051f,.027f,new Color(1,.42f,.11f),glow:true);
                    break;
                case 5:
                    Table(room,"Pantry shelf",x,y,z,.44f,.43f);
                    for(int i=0;i<3;i++)
                    {
                        Cylinder(room,"Pottery",x-.13f+i*.13f,y+.352f,z,.092f,.115f,i%2==0?accent:Brass);
                        Cylinder(room,"Pottery rim",x-.13f+i*.13f,y+.411f,z,.068f,.018f,Oak);
                    }
                    break;
                case 6:
                    Box(room,"Storage trunk",x,y+.12f,z,.43f,.24f,.41f,Walnut,true);
                    Box(room,"Trunk lid",x,y+.257f,z,.46f,.044f,.44f,Oak,true);
                    foreach(int side in new[] {-1,1}) Box(room,"Iron binding",x+side*.12f,y+.16f,z-.21f,.036f,.22f,.021f,Iron);
                    Box(room,"Chest clasp",x,y+.18f,z-.225f,.061f,.05f,.018f,Brass);
                    break;
                case 7:
                    Table(room,"Writing desk",x,y,z,.46f,.40f);
                    Box(room,"Parchment",x-.063f,y+.299f,z-.013f,.17f,.01f,.15f,Linen).transform.localRotation=Quaternion.Euler(0,16,0);
                    Cylinder(room,"Inkwell",x+.13f,y+.321f,z+.061f,.045f,.05f,Iron);
                    break;
            }
        }

        private void Table(Transform room,string name,float x,float y,float z,float width,float depth)
        {
            Box(room,name,x,y+.265f,z,width,.068f,depth,Oak,true);
            foreach(int side in new[] {-1,1})
                foreach(int end in new[] {-1,1})
                    Box(room,"Table leg",x+side*(width*.5f-.043f),y+.122f,z+end*(depth*.5f-.042f),.05f,.244f,.05f,Walnut,true);
        }

        private void Bed(Transform room,float x,float y,float z,Color accent)
        {
            Box(room,"Bed frame",x,y+.094f,z,.40f,.188f,.66f,Walnut,true);
            Box(room,"Linen mattress",x,y+.204f,z,.377f,.068f,.634f,Linen,true);
            Box(room,"Dyed bedspread",x,y+.249f,z-.059f,.386f,.029f,.50f,accent);
            Box(room,"Pillow",x,y+.251f,z+.229f,.27f,.046f,.13f,Linen);
            Box(room,"Headboard",x,y+.189f,z+.345f,.42f,.38f,.055f,Oak,true);
        }

        private void Rug(Transform room,float x,float y,float z,float w,float length,Color accent)
        {
            Box(room,"Woven carpet",x,y+.010f,z,w,.012f,length,accent);
            foreach(int side in new[] {-1,1})
                Box(room,"Carpet border",x+side*(w*.5f-.039f),y+.017f,z,.034f,.006f,length*.96f,Linen*.8f);
        }

        private void Banner(Transform room,float x,float y,float z,Color accent,int pattern)
        {
            Box(room,"Tapestry rod",x,y+.221f,z,.44f,.025f,.04f,Oak);
            Box(room,"Woven tapestry",x,y,z,.37f,.422f,.019f,accent);
            for(int i=0;i<3+pattern%3;i++)
                Box(room,"Stitched motif",x+(i-1.5f)*.065f,y-.06f+(i%2)*.094f,z-.017f,.038f,.081f,.008f,Linen)
                    .transform.localRotation=Quaternion.Euler(0,0,(pattern%2==0?1:-1)*43f);
        }

        private void LightAt(Transform room,float x,float y,float z,float range,float intensity,Color lightColor)
        {
            Box(room,"Lantern brass cap",x,y+.075f,z,.094f,.028f,.094f,Brass);
            Box(room,"Lantern glass",x,y+.024f,z,.074f,.077f,.074f,lightColor,glow:true);
            var light=Node(room,"Lantern light",new Vector3(x,y-.025f,z)).gameObject.AddComponent<Light>();
            light.type=LightType.Point; light.range=range; light.intensity=intensity; light.color=lightColor;
            light.shadows=LightShadows.None;
        }

        internal static Transform Node(Transform parent,string name,Vector3 position=default)
        {
            var result=new GameObject(name).transform;
            result.SetParent(parent,false);
            result.localPosition=position;
            return result;
        }

        private GameObject Box(Transform room,string name,float x,float y,float z,float width,float height,float depth,
            Color color,bool solid=false,bool glow=false) => Solid(room,name,new Vector3(x,y,z),new Vector3(width,height,depth),color,PrimitiveType.Cube,solid,glow);

        private void Cylinder(Transform room,string name,float x,float y,float z,float diameter,float height,Color color) =>
            Solid(room,name,new Vector3(x,y,z),new Vector3(diameter,height*.5f,diameter),color,PrimitiveType.Cylinder,false,false);

        private GameObject Solid(Transform room,string name,Vector3 center,Vector3 scale,Color color,PrimitiveType shape,bool solid,bool glow)
        {
            var item=GameObject.CreatePrimitive(shape);
            item.name=name;
            item.transform.SetParent(room,false);
            item.transform.localPosition=center;
            item.transform.localScale=scale;
            if(!solid) Object.DestroyImmediate(item.GetComponent<Collider>());
            var key=(glow?"Lantern_":"Color_")+ColorUtility.ToHtmlStringRGB(color);
            if(!materials.TryGetValue(key,out var material))
            {
                var shader=Shader.Find(glow?"Universal Render Pipeline/Unlit":"Universal Render Pipeline/Lit");
                if(shader==null) throw new InvalidOperationException("Missing URP material shader.");
                material=new Material(shader){name=key};
                material.SetColor("_BaseColor",color);
                if(material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness",.18f);
                AssetDatabase.CreateAsset(material,folder+"/"+key+".mat");
                materials.Add(key,material);
            }
            item.GetComponent<Renderer>().sharedMaterial=material;
            return item;
        }
    }
}

