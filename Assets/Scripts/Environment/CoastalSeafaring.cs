using System;
using System.Collections.Generic;
using System.Linq;
using FloatingIslandDefense;
using FloatingIslandDefense.Residents;
using IslandSurvival.Player;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace IslandLife
{
    [DefaultExecutionOrder(-15)]
    public sealed class CoastalSeafaring : MonoBehaviour
    {
        private sealed class Vessel
        {
            public Transform hull;
            public Transform bobber;
            public LineRenderer fishingLine;
            public Vector3 dock, bank, fishing;
            public IssumResident crew;
            public float phase, wake;
            public int cargo, trips;
            public bool aboard;
        }

        public static CoastalSeafaring Active { get; private set; }
        public float Surface => ocean.bounds.center.y;
        public int FleetSize => fleet.Count;
        public int DeliveredFish { get; private set; }
        public int CrewsAtSea => fleet.Count(v=>v.aboard);
        public bool IsCrewAfloat(NavMeshAgent agent) => agent != null && 
            fleet.Any(v=>v.aboard && v.crew.agent==agent && Vector3.Distance(v.crew.transform.position,v.hull.position)<.53f);
        public bool TryGetCrewWork(IssumResident resident,out bool fishing,out Vector3 water){foreach(var b in fleet)if(b.crew==resident&&b.aboard){fishing=b.phase>=.52f&&b.phase<.72f;water=b.bobber.position;return true;}fishing=false;water=default;return false;}
        public Transform PlayerBoat => skiff?.hull;
        public Vector3 BoardingPoint { get; private set; }
        public float SwimStamina { get; private set; } = 1f;
        public bool SwimCanSprint => !swimExhausted;
        public bool StrongCurrent { get; private set; }
        public bool IsBoarded { get; private set; }
        public bool CanBoard => skiff != null && (player.transform.position-skiff.hull.position).sqrMagnitude < 10.24f &&
            IssumRoomEntrance.Active == null;
        public string Status { get; private set; }

        private readonly List<Vessel> fleet = new();
        private MeshCollider[] ground;
        private MeshRenderer ocean;
        private FirstDay day;
        private PlayerController player;
        private CharacterController capsule;
        private Vessel skiff;
        private SurvivorFootstepEffects wake;
        private Camera view;
        private ColorAdjustments color;
        private VolumeProfile profile;
        private Material fishingFloatMaterial;
        private Material fishingLineMaterial;
        private GUIStyle label;
        private float castAt = -1;
        public bool PlayerLineOut=>IsBoarded&&castAt>=0&&Time.time<=castAt+4f;
        public bool PlayerFishBite=>PlayerLineOut&&Time.time>=castAt;
        public float LastPlayerCastAt {get;private set;}=-100;
        public float LastPlayerReelAt {get;private set;}=-100;
        public Vector3 PlayerBobberPosition=>skiff!=null?skiff.bobber.position:Vector3.zero;
        private float noticeUntil;
        private float throttle;
        private bool swimExhausted;
        private Bounds coastBounds;
        private Vector3 outward;
        private Vector3 lateral;
        private readonly RaycastHit[] landings = new RaycastHit[20];

        public static CoastalSeafaring Install(FirstDay day)
        {
            if (Active != null && Active.day == day) return Active;
            var sea = day.atmosphere.transform.Find("Animated ocean");
            var harbor = FindAnyObjectByType<HarborLife>();
            if (sea == null || harbor == null || harbor.boats.Length < 2 || harbor.boats[1] == null) return null;
            var root = new GameObject("Issum • Nghề biển");
            var service = root.AddComponent<CoastalSeafaring>();
            service.day = day;
            service.player = day.notes.player.GetComponent<PlayerController>();
            service.capsule = day.notes.player.GetComponent<CharacterController>();
            service.wake = day.notes.player.GetComponent<SurvivorFootstepEffects>();
            service.ocean = sea.GetComponent<MeshRenderer>();
            service.view = day.atmosphere.playerView;
            service.ground = FindObjectsByType<MeshCollider>().Where(c=> c.sharedMesh != null &&
                (c.sharedMesh.name.StartsWith("Coastline ",StringComparison.Ordinal) ||
                c.sharedMesh.name.StartsWith("Coast_",StringComparison.Ordinal) ||
                c.name=="Issum • Đảo chính" || c.name=="Đảo Rừng" || c.name=="Đảo Mỏ" ||
                c.name=="Đảo Đồng Cỏ" || c.name=="Đảo Bí Ẩn" ||
                c.sharedMesh.name.StartsWith("mff_island_",StringComparison.Ordinal))).ToArray();
            service.MeasureCoastBounds();
            service.outward = Vector3.ProjectOnPlane(harbor.shippingLane,Vector3.up).normalized;
            if (service.outward.sqrMagnitude < .8f) service.outward = Vector3.left;
            service.lateral = Vector3.Cross(Vector3.up,service.outward);
            Active = service;
            service.Spawn(harbor);
            service.InstallVolume();
            return service;
        }

        private void Spawn(HarborLife harbor)
        {
            var land = day.notes.landingPoints[0].position;
            var source = harbor.boats[1];
            Vector3 berth = source.position;
            var pier = FindObjectsByType<BoxCollider>().Where(c=>c.name=="Sàn bến gỗ")
                .OrderBy(c=>(c.bounds.center-land).sqrMagnitude).FirstOrDefault();
            if (FindBerth(land,pier,out var safeBerth,out var stand))
            {
                berth=safeBerth;
                BoardingPoint=stand;
            }
            skiff = AddBoat(source,"Thuyền của bạn",berth);
            // Thuyền đang neo cũ trở thành thuyền điều khiển được, tránh hai vỏ chồng nhau.
            source.gameObject.SetActive(false);

            var sailors = day.atmosphere.townClock.residents
                .Where(r=>r != null && r.homeLabel=="Vườn Bờ Tây" && r.agent != null).Take(5).ToArray();
            for (int i=0;i<sailors.Length;i++)
            {
                var dock = berth + outward*(4.0f+i*1.2f) + lateral*(i%2==0 ? -4.3f-i*2.2f : 4.5f+i*2.1f);
                var bank = dock + outward*6f + lateral*(i-2)*1.7f;
                var oceanSpot = bank + outward*(17+i*3.0f) + lateral*(i-2)*4.2f;
                if (!SafeLeg(dock,bank) || !SafeLeg(bank,oceanSpot))
                {
                    dock = berth + outward*(7.5f+i*3.1f) + lateral*(i-2)*2.6f;
                    bank = dock + outward*7f;
                    oceanSpot = bank + outward*18f;
                }
                if (!SafeLeg(dock,bank) || !SafeLeg(bank,oceanSpot)) continue;
                var boat = AddBoat(source,"Thuyền nghề biển "+(i+1),dock);
                boat.dock=dock;
                boat.bank=bank;
                boat.fishing=oceanSpot;
                boat.crew=sailors[i];
                boat.phase = .19f+i*.154f;
                fleet.Add(boat);
            }
        }

        private bool FindBerth(Vector3 landing,BoxCollider pier,out Vector3 berth,out Vector3 stand)
        {
            berth=stand=default;
            var filter=new NavMeshQueryFilter { agentTypeID=day.coastalAgents[0].agentTypeID,areaMask=1 };
            if (!NavMesh.SamplePosition(landing,out var origin,1.3f,filter)) return false;
            var path=new NavMeshPath();
            var samples=new List<Vector3>();
            foreach(var center in new[]{pier!=null?pier.bounds.center:landing,landing})
                for(float x=-6;x<=6;x+=.75f)
                    for(float z=-6;z<=6;z+=.75f)
                        samples.Add(center+new Vector3(x,0,z));
            var direction = new[] { outward, (outward+lateral*.8f).normalized,
                (outward-lateral*.8f).normalized,lateral,-lateral };
            foreach(Vector3 sample in samples.OrderBy(p=>Vector3.Distance(p,landing)))
            {
                var ray=new Ray(new Vector3(sample.x,Surface+1.35f,sample.z),Vector3.down);
                if(!Physics.Raycast(ray,out var hit,1.31f,~0,QueryTriggerInteraction.Ignore) ||
                    hit.normal.y<.76f || !NavMesh.SamplePosition(hit.point,out var nav,.24f,filter)) continue;
                if(!NavMesh.CalculatePath(origin.position,nav.position,filter,path) || path.status!=NavMeshPathStatus.PathComplete) continue;
                foreach(var d in direction)
                foreach(float distance in new[]{1.65f,2.10f,2.65f,3.0f})
                {
                    var point=hit.point+d*distance;
                    point.y=Surface;
                    if(!SafeLeg(point,point+outward*4.5f)) continue;
                    if(pier!=null && pier.bounds.Contains(new Vector3(point.x,pier.bounds.center.y,point.z))) continue;
                    if(Physics.CheckBox(point+Vector3.up*.29f,new Vector3(.42f,.18f,.94f),
                        Quaternion.LookRotation(outward),~0,QueryTriggerInteraction.Ignore)) continue;
                    berth=point;
                    stand=hit.point+Vector3.up*.025f;
                    return true;
                }
            }
            return false;
        }

        private Vessel AddBoat(Transform source,string name,Vector3 at)
        {
            var copy=Instantiate(source.gameObject,transform).transform;
            copy.name=name;
            copy.gameObject.SetActive(true);
            copy.SetPositionAndRotation(new Vector3(at.x,Surface+.12f,at.z),Quaternion.LookRotation(outward));
            var vessel = new Vessel { hull=copy };
            var floatObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            floatObject.name = "Phao câu";
            floatObject.transform.SetParent(transform,false);
            floatObject.transform.localScale = new Vector3(.09f,.13f,.09f);
            var collider = floatObject.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            if (fishingFloatMaterial == null)
            {
                var wood=copy.GetComponentInChildren<MeshRenderer>().sharedMaterial;
                fishingFloatMaterial=new Material(wood) {name="Phao đỏ"};
                fishingFloatMaterial.SetColor("_BaseColor",new Color(.84f,.25f,.08f));
            }
            floatObject.GetComponent<MeshRenderer>().sharedMaterial = fishingFloatMaterial;
            var rig = new GameObject("Dây câu");
            rig.transform.SetParent(floatObject.transform,false);
            var line = rig.AddComponent<LineRenderer>();
            if(fishingLineMaterial==null){fishingLineMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit"));fishingLineMaterial.SetColor("_BaseColor",new Color(.67f,.72f,.63f));}
            line.sharedMaterial = fishingLineMaterial;
            line.startWidth = .0025f;
            line.endWidth = .001f;
            line.positionCount = 3;
            line.shadowCastingMode = ShadowCastingMode.Off;
            floatObject.SetActive(false);
            vessel.bobber = floatObject.transform;
            vessel.fishingLine = line;
            return vessel;
        }

        private void InstallVolume()
        {
            if (view == null) return;
            view.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            profile=ScriptableObject.CreateInstance<VolumeProfile>();
            var volume=gameObject.AddComponent<Volume>();
            volume.isGlobal=true;
            volume.priority=30;
            volume.sharedProfile=profile;
            var bloom=profile.Add<Bloom>();
            bloom.intensity.Override(.22f);
            bloom.threshold.Override(1.18f);
            color=profile.Add<ColorAdjustments>();
            color.colorFilter.Override(new Color(1f,.976f,.943f));
            color.contrast.Override(8f);
            color.saturation.Override(12f);
            var vignette=profile.Add<Vignette>();
            vignette.intensity.Override(.12f);
            vignette.smoothness.Override(.65f);
        }

        public bool SampleWater(Vector3 feet,out float level,out float depth)
        {
            var clay = IslandClayJourney.Active;
            if (IssumRoomEntrance.Active == null && !IsBoarded && clay != null && clay.TrySample(feet,out level,out depth))
                return feet.y <= level + .27f && depth > .04f;
            level=Surface;
            depth=0;
            if (feet.x < ocean.bounds.min.x || feet.x > ocean.bounds.max.x ||
                feet.z < ocean.bounds.min.z || feet.z > ocean.bounds.max.z || feet.y > level+.27f ||
                IssumRoomEntrance.Active != null || IsBoarded) return false;
            float bottom=Floor(feet);
            depth = level - bottom;
            return depth > .04f;
        }

        public float MinimumDiveHeight(float depth) => Surface-Mathf.Min(2.4f,Mathf.Max(0,depth-.075f));
        public bool TryFindFishingWater(Vector3 shore,out Vector3 water)
        {
            water=shore;water.y=Surface;
            if(ocean.bounds.Contains(new Vector3(shore.x,Surface,shore.z))&&Floor(shore)<Surface-.16f)return true;
            Vector3 preferred=skiff!=null?Vector3.ProjectOnPlane(skiff.hull.position-shore,Vector3.up).normalized:Vector3.forward;
            if(preferred.sqrMagnitude<.1f)preferred=Vector3.forward;
            for(float radius=.5f;radius<=16;radius+=.5f)
                for(int direction=0;direction<12;direction++)
                {
                    Vector3 q=shore+Quaternion.Euler(0,direction*30,0)*preferred*radius;q.y=Surface;
                    if(q.x<ocean.bounds.min.x||q.x>ocean.bounds.max.x||q.z<ocean.bounds.min.z||q.z>ocean.bounds.max.z)continue;
                    if(Floor(q)<Surface-.16f){water=q;return true;}
                }
            return false;
        }

        private void MeasureCoastBounds()
        {
            coastBounds = ground.Length>0 ? ground[0].bounds : new Bounds(Vector3.zero,new Vector3(188,12,188));
            foreach (var island in ground) coastBounds.Encapsulate(island.bounds);
            coastBounds.Expand(new Vector3(14,0,14));
        }

        public Vector3 OceanCurrent(Vector3 position)
        {
            Vector3 nearest=coastBounds.ClosestPoint(position);
            Vector3 delta=new Vector3(nearest.x-position.x,0,nearest.z-position.z);
            return delta.sqrMagnitude<=.0001f ? Vector3.zero :
                delta.normalized*Mathf.SmoothStep(0,3.4f,Mathf.Clamp01(delta.magnitude/13f));
        }

        public void AdvanceSwimStamina(float dt,bool swimming,bool sprinting,bool dryGround,Vector3 current)
        {
            StrongCurrent=swimming && current.sqrMagnitude>.08f;
            if (swimming && sprinting) SwimStamina=Mathf.Max(0,SwimStamina-dt*(StrongCurrent?.26f:.14f));
            else if (dryGround) SwimStamina=Mathf.Min(1,SwimStamina+dt*.23f);
            if (SwimStamina <= .045f) swimExhausted=true;
            else if (SwimStamina >= .28f) swimExhausted=false;
        }

        public float SurfWeight(Vector3 position)
        {
            float elevation=position.y-Surface;
            if (elevation>3.5f) return 0;
            if (elevation<.08f) return 1;
            foreach(var offset in new[]{Vector3.left,Vector3.right,Vector3.forward,Vector3.back})
            {
                if(Floor(position+offset*3.5f)<Surface-.1f) return .9f;
                if(Floor(position+offset*7.0f)<Surface-.1f) return .48f;
            }
            return 0;
        }

        private float Floor(Vector3 point)
        {
            float highest=Surface-8;
            var ray=new Ray(new Vector3(point.x,Surface+4,point.z),Vector3.down);
            foreach(var land in ground)
            {
                if (land == null) continue;
                var b=land.bounds;
                if (point.x < b.min.x || point.x > b.max.x || point.z < b.min.z || point.z > b.max.z) continue;
                if (land.Raycast(ray,out var hit,16)) highest=Mathf.Max(highest,hit.point.y);
            }
            return highest;
        }

        private bool Navigable(Vector3 center,Vector3 direction,float clearance)
        {
            Bounds sea=ocean.bounds;
            if(center.x<sea.min.x+2 || center.x>sea.max.x-2 || center.z<sea.min.z+2 || center.z>sea.max.z-2) return false;
            Vector3 across = Vector3.Cross(Vector3.up,direction);
            float maximum = Surface-clearance;
            return Floor(center)<maximum && Floor(center+direction*1.15f)<maximum &&
                Floor(center-direction*.96f)<maximum && Floor(center+across*.47f)<maximum &&
                Floor(center-across*.47f)<maximum;
        }

        private bool SafeLeg(Vector3 a,Vector3 b)
        {
            Vector3 heading=Vector3.ProjectOnPlane(b-a,Vector3.up).normalized;
            int steps=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(a,b)/.8f));
            for (int i=0;i<=steps;i++)
                if (!Navigable(Vector3.Lerp(a,b,i/(float)steps),heading,.13f)) return false;
            return true;
        }

        private void Update()
        {
            if (color != null && view != null)
            {
                bool submerged=player.IsSwimming && view.transform.position.y<Surface-.018f;
                var target=submerged ? new Color(.45f,.78f,.86f) : new Color(1f,.976f,.943f);
                color.colorFilter.value=Color.Lerp(color.colorFilter.value,target,1f-Mathf.Exp(-Time.unscaledDeltaTime*7));
            }
            if(Time.deltaTime<=0f || skiff==null) return;
            foreach(var boat in fleet) Sail(boat,Time.deltaTime);
            bool input = Application.isFocused && Cursor.lockState == CursorLockMode.Locked;
            if (input && Input.GetKeyDown(KeyCode.E))
            {
                if (IsBoarded) Disembark();
                else if (CanBoard) Board();
            }
            if (input && Input.GetKeyDown(KeyCode.R) && IsBoarded) Fish();
            if (input && Input.GetKeyDown(KeyCode.B) && !IsBoarded && day.fishMerchant!=null &&
                (player.transform.position-day.fishMerchant.position).sqrMagnitude < 6.25f)
            {
                int sold=day.SellSeaCatch();
                Message(sold>0?$"Đã bán {sold} cá biển · +{sold*6} xu":"Giỏ cá biển đang trống.");
            }

            if (IsBoarded)
            {
                float move = input ? Input.GetAxisRaw("Vertical") : 0;
                float turn = input ? Input.GetAxisRaw("Horizontal") : 0;
                Navigate(move,turn,Time.deltaTime);
            }
            else SetHeight(skiff,0);
            bool lineOut = IsBoarded && castAt>=0 && Time.time<=castAt+4f;
            ShowFishingRig(skiff,lineOut,lineOut && Time.time>=castAt);
        }

        public bool Board()
        {
            if (IsBoarded || !CanBoard || capsule == null) return false;
            IsBoarded=true;
            capsule.enabled=false;
            player.ResetMovement();
            SitInBoat();
            return true;
        }

        public bool Navigate(float move,float turn,float delta)
        {
            if (!IsBoarded || delta<=0f) return false;
            var hull=skiff.hull;
            float yaw=hull.eulerAngles.y + Mathf.Clamp(turn,-1,1)*58f*delta;
            Vector3 heading=Quaternion.Euler(0,yaw,0)*Vector3.forward;
            throttle=Mathf.MoveTowards(throttle,Mathf.Clamp(move,-1,1),delta*2.4f);
            Vector3 current=OceanCurrent(hull.position);
            Vector3 candidate=hull.position+(heading*(throttle*(throttle>=0?4.2f:1.85f))+current*1.45f)*delta;
            bool clear=Navigable(candidate,heading,.08f) &&
                fleet.All(boat=>(Vector3.ProjectOnPlane(boat.hull.position-candidate,Vector3.up)).sqrMagnitude>2.3f);
            if (clear)
            {
                hull.SetPositionAndRotation(candidate,Quaternion.Euler(0,yaw,0));
                if (Mathf.Abs(throttle)>.15f && Time.time>=skiff.wake)
                {
                    skiff.wake=Time.time+.35f;
                    EmitWake(hull.position-heading*.86f,true);
                }
            }
            SetHeight(skiff,0);
            SitInBoat();
            return clear;
        }

        private void SitInBoat()
        {
            var boat=skiff.hull;
            player.transform.position=boat.position+Vector3.up*.28f-boat.forward*.24f;
        }

        public bool Disembark()
        {
            if (!IsBoarded || capsule==null) return false;
            var hull=skiff.hull;
            Vector3 exit=hull.position+hull.right*1.12f;
            float lowest=float.PositiveInfinity;
            foreach(var offset in new[]{hull.right,-hull.right,hull.forward,-hull.forward})
            foreach(float distance in new[]{.95f,1.42f,1.90f,2.45f})
            {
                Vector3 p=hull.position+offset*distance;
                int found=Physics.RaycastNonAlloc(p+Vector3.up*2f,Vector3.down,landings,3f,~0,QueryTriggerInteraction.Ignore);
                for(int i=0;i<found;i++)
                {
                    var hit=landings[i];
                    if(hit.transform.IsChildOf(transform) || hit.transform.IsChildOf(player.transform) ||
                        hit.normal.y<.69f || hit.point.y<Surface+.04f || hit.point.y>Surface+1.05f) continue;
                    var clr=hit.point+Vector3.up*(capsule.height*.5f+.06f);
                    if(Physics.CheckSphere(clr,capsule.radius*1.05f)) continue;
                    if(distance<lowest){lowest=distance;exit=hit.point+Vector3.up*.032f;}
                }
            }
            if(float.IsPositiveInfinity(lowest)) exit.y=Surface-.15f;
            IsBoarded=false;
            castAt=-1;
            throttle=0;
            player.transform.position=exit;
            player.ResetMovement();
            capsule.enabled=true;
            Physics.SyncTransforms();
            return true;
        }

        public bool Fish()
        {
            if (!IsBoarded) return false;
            if (Surface-Floor(skiff.hull.position)<.62f)
            {
                Message("Ra xa bờ một chút để thả câu.");
                return false;
            }
            if (Mathf.Abs(throttle)>.27f)
            {
                Message("Dừng chèo rồi thả câu.");
                return false;
            }
            if (castAt<0 || Time.time>castAt+4f)
            {
                castAt=Time.time+2.5f;
                LastPlayerCastAt=Time.time;
                EmitWake(skiff.hull.position+skiff.hull.right*.85f,false);
                Message("Đã thả câu. Chờ phao giật rồi bấm R.");
                return true;
            }
            if (Time.time<castAt)
            {
                Message("Cá chưa cắn câu.");
                return false;
            }
            castAt=-1;
            LastPlayerReelAt=Time.time;
            day.AddSeaCatch();
            EmitWake(skiff.hull.position+skiff.hull.right*.75f,true);
            Message($"Cá biển trong giỏ · {day.SeaCatch}. Đem tới người bán cá, bấm B.");
            return true;
        }

        private void Sail(Vessel b,float dt)
        {
            float previous=b.phase;
            b.phase=Mathf.Repeat(b.phase+dt/34f,1f);
            float route=b.phase<.14f?0:b.phase<.52f?Mathf.InverseLerp(.14f,.52f,b.phase):
                b.phase<.72f?1:1-Mathf.InverseLerp(.72f,1,b.phase);
            float travel=Mathf.SmoothStep(0,1,route);
            Vector3 point=travel<.26f?Vector3.Lerp(b.dock,b.bank,travel/.26f):
                Vector3.Lerp(b.bank,b.fishing,(travel-.26f)/.74f);
            Vector3 motion=Vector3.ProjectOnPlane(point-b.hull.position,Vector3.up);
            if(motion.sqrMagnitude>.00001f)
                b.hull.rotation=Quaternion.RotateTowards(b.hull.rotation,Quaternion.LookRotation(motion),dt*110);
            b.hull.position=point;
            SetHeight(b,b.phase*4);
            if(b.phase>=.14f && !b.aboard)
            {
                b.crew.agent.enabled=false;
                b.crew.enabled=false;
                b.aboard=true;
            }
            if(b.aboard)
            {
                b.crew.transform.SetPositionAndRotation(b.hull.position+Vector3.up*.18f,b.hull.rotation);
                b.crew.activity=b.phase>=.52f&&b.phase<.72f?"Đang thả lưới":"Đang chèo thuyền";
                b.crew.motion.Pose(Mathf.Repeat(Time.time*.65f,1),.12f,ResidentState.Working);
            }
            ShowFishingRig(b,b.aboard && b.phase>=.52f && b.phase<.72f,b.phase>=.66f);
            if(previous<.68f && b.phase>=.68f) b.cargo+=2;
            if(previous>b.phase && b.aboard)
            {
                b.trips++;
                DeliveredFish+=b.cargo;
                b.cargo=0;
                var filter=new NavMeshQueryFilter{agentTypeID=b.crew.agent.agentTypeID,areaMask=b.crew.agent.areaMask};
                if(NavMesh.SamplePosition(b.crew.home.position,out var landing,.45f,filter))
                {
                    b.crew.transform.position=landing.position;
                    b.crew.agent.enabled=true;
                    b.crew.enabled=true;
                    b.aboard=false;
                    b.crew.activity="Đưa cá về chợ";
                }
            }
            if(motion.sqrMagnitude>.0016f && Time.time>=b.wake && player!=null &&
                (player.transform.position-b.hull.position).sqrMagnitude<625)
            {
                b.wake=Time.time+.65f;
                EmitWake(b.hull.position-b.hull.forward*.96f,false);
            }
        }

        private void SetHeight(Vessel b,float phase)
        {
            Vector3 point=b.hull.position;
            point.y=Surface+.12f+Mathf.Sin(Time.time*1.65f+phase)*.035f;
            b.hull.position=point;
        }

        private void ShowFishingRig(Vessel boat,bool shown,bool bite)
        {
            if(boat.bobber.gameObject.activeSelf!=shown) boat.bobber.gameObject.SetActive(shown);
            if(!shown) return;
            var stern=boat.hull.position-boat.hull.forward*.44f;
            var lure=stern+boat.hull.right*1.45f;
            lure.y=Surface+.038f+Mathf.Sin(Time.time*(bite?17:2.7f))*(bite?.058f:.019f);
            boat.bobber.position=lure;
            var reel=stern+Vector3.up*.54f+boat.hull.right*.34f;
            if(boat==skiff){var arms=player.GetComponentInChildren<IslandSurvival.Player.IslandFirstPersonArms>();if(arms!=null&&arms.VisibleTool==IslandSurvival.Player.IslandFirstPersonArms.Tool.Rod&&arms.ToolVisible)reel=arms.RodTip;}
            if(boat.crew!=null){var work=boat.crew.GetComponentInChildren<IslandResidentWork>();if(work!=null&&work.rod!=null&&work.rod.gameObject.activeSelf)reel=work.FishingLineOrigin;}
            boat.fishingLine.SetPosition(0,reel);
            boat.fishingLine.SetPosition(1,Vector3.Lerp(reel,lure,.58f)-Vector3.up*.08f);
            boat.fishingLine.SetPosition(2,lure);
        }

        private void EmitWake(Vector3 p,bool moving)
        {
            p.y=Surface;
            if (wake != null) wake.EmitSwimmingWake(p,moving);
        }

        private void Message(string message)
        {
            Status=message;
            noticeUntil=Time.unscaledTime+4.8f;
        }

        private void OnGUI()
        {
            if (Time.timeScale<=0 || Event.current.type!=EventType.Repaint || player==null || IssumRoomEntrance.Active!=null) return;
            bool market = day.fishMerchant!=null &&
                (player.transform.position-day.fishMerchant.position).sqrMagnitude<6.25f && day.SeaCatch>0;
            string hint=IsBoarded?"W/S  Chèo     A/D  Lái     R  Câu biển     E  Xuống thuyền":
                CanBoard?"E  Lên thuyền":player.IsSwimming?"WASD  Bơi     Ctrl  Lặn     Space  Nổi":market?"B  Bán cá biển":null;
            if (IsBoarded && castAt>=0 && Time.time>=castAt && Time.time<=castAt+4) hint="Cá cắn câu! Bấm R thu dây";
            if (StrongCurrent || (IsBoarded && OceanCurrent(skiff.hull.position).sqrMagnitude>.08f))
                hint="Sóng lớn · Dòng chảy mạnh, quay về phía đảo";
            if (Time.unscaledTime<noticeUntil) hint=Status;
            if (hint==null) return;
            label ??= new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=15,wordWrap=true};
            label.normal.textColor=new Color(.95f,.97f,.91f);
            float width=Mathf.Min(530,Screen.width-24);
            var rect=new Rect((Screen.width-width)*.5f,Screen.height-83,width,38);
            GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.04f,.09f,.13f,.88f),0,8);
            GUI.Label(rect,hint,label);
            if (player.IsSwimming)
            {
                var energy=new Rect(rect.x+width*.18f,rect.yMax+7,width*.64f,5);
                GUI.DrawTexture(energy,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.11f,.18f,.21f,.92f),0,3);
                energy.width*=SwimStamina;
                GUI.DrawTexture(energy,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,
                    Color.Lerp(new Color(.83f,.43f,.18f),new Color(.43f,.86f,.69f),SwimStamina),0,3);
            }
        }

        private void OnDestroy()
        {
            if (Active==this) Active=null;
            if (profile!=null) Destroy(profile);
            if (fishingFloatMaterial!=null) Destroy(fishingFloatMaterial);
            if (fishingLineMaterial!=null) Destroy(fishingLineMaterial);
        }

    }
}


