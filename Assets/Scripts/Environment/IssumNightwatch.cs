using System;
using FloatingIslandDefense;
using IslandSurvival.Player;
using UnityEngine;
using UnityEngine.AI;

namespace IslandLife
{
    [DisallowMultipleComponent]
    public sealed class IssumNightwatch : MonoBehaviour
    {
        public const float MinutesPerSecond=3f;
        private const float Dawn=360f, Warning=600f, Dark=780f, Danger=870f;
        private const float SleepAt=720f;
        public const int SleepCoins=5;
        public FirstDay day;
        public Transform home, bed, wakePoint;
        public Lantern[] lanterns;
        public Transform[] forestEdges;
        public GameObject[] eyes;
        public GameObject moon, fireflies;
        public NavMeshAgent wolf;
        public Transform[] paws;
        public IssumWolfVisual wolfVisual;
        public IslandNightPack nightPack;
        public AudioSource audioSource;
        public AudioClip bell, dawnBell, growl;

        [Serializable]
        public struct Lantern { public Transform point; public GameObject glow; public float radius; }

        [Serializable]
        public struct ProgressData
        {
            public bool initialized;
            public float health;
            public int warningDay, dawnDay, sleptDay, failedDawn, mealDay, cleared, lightMask;
        }

        public struct Outcome
        {
            public int coins;
            public string notice;
            public bool save;
        }

        private ProgressData progress;
        private CharacterController capsule;
        private PlayerController locomotion;
        private IssumVillageCamera cameraRig;
        private float hurtUntil, pushUntil, nextBite, nextRoute, maximumAtLoad, retreatUntil;
        private Vector3 push, wolfHome;
        private IslandNightPack boundPack;

        public ProgressData Saved => progress;
        public float MaxHealth => 100f+12f*(day!=null&&day.villageRestoration!=null?day.villageRestoration.Recruited:0);
        public float Health => progress.initialized?Mathf.Min(progress.health,MaxHealth):MaxHealth;
        public bool EatMarketMeal(){if(!progress.initialized||Health>=MaxHealth-.01f)return false;progress.health=Mathf.Min(MaxHealth,progress.health+24f);return true;}
        public float Hurt => Mathf.Clamp01((hurtUntil-Time.time)/.65f);
        public bool ThreatActive => (nightPack!=null&&nightPack.ActiveCount>0)||(wolf!=null&&wolf.gameObject.activeSelf);
        public int Nights => progress.cleared;
        public int DayNumber => Mathf.Max(1,Date+1);
        private float Clock => day.atmosphere.Minutes;
        private int Date => Mathf.FloorToInt((Clock-Dawn)/1440f);
        private float Age => Mathf.Repeat(Clock-Dawn,1440f);
        public float SecondsToDark => Mathf.Max(0,(Dark-Age)/MinutesPerSecond);
        public bool IsDark => Age>=Dark;
        public string Badge => Nights>=7?"Bảy đêm bình an":Nights>=1?"Đêm đầu tiên":"Chưa có huy hiệu đêm";
        public string Status
        {
            get
            {
                if(IsDark) return SafeAt(day.notes.player.position)||(nightPack!=null&&nightPack.PlayerSheltered)?"Đêm · Vùng an toàn":ThreatActive?"Đêm · Sói săn đuổi · Tìm nhà hoặc đèn":"Đêm · Đi về phía đèn";
                int seconds=Mathf.CeilToInt(SecondsToDark);
                return $"Tối sau {seconds/60}:{seconds%60:00}";
            }
        }

        private void Awake()
        {
            capsule=day.notes.player.GetComponent<CharacterController>();
            locomotion=capsule.GetComponent<PlayerController>();
            cameraRig=day.atmosphere.playerView.GetComponent<IssumVillageCamera>();
        }

        public void Restore(ProgressData saved)
        {
            progress=saved;
            if(!progress.initialized)
                progress=new ProgressData{initialized=true,health=MaxHealth,dawnDay=Date,warningDay=int.MinValue,
                    sleptDay=int.MinValue,failedDawn=int.MinValue,mealDay=int.MinValue};
            else
            {
                progress.health=float.IsFinite(saved.health)?Mathf.Clamp(saved.health,1f,MaxHealth):MaxHealth;
                progress.cleared=Mathf.Clamp(progress.cleared,0,9999);
            }
            maximumAtLoad=MaxHealth;
            UpdateLanterns();
        }

        public bool SafeAt(Vector3 point)
        {
            if(home!=null)
            {
                Vector3 at=home.InverseTransformPoint(point);
                if(Mathf.Abs(at.x)<2.62f&&at.z>-3.45f&&at.z<2.25f&&at.y>-.19f&&at.y<2.7f)return true;
            }
            foreach(var lantern in lanterns)
                if(lantern.glow.activeSelf&&Within(point,lantern.point.position,lantern.radius))return true;
            var village=day.villageRestoration;
            return village!=null&&(SafeGroup(village.elderLanterns,point)||SafeGroup(village.potterLanterns,point));
        }

        private static bool SafeGroup(GameObject group,Vector3 point)
        {
            if(group==null||!group.activeInHierarchy)return false;
            foreach(Transform lantern in group.transform)
                if(Within(point,lantern.position,2.5f))return true;
            return false;
        }

        private static bool Within(Vector3 a,Vector3 b,float radius)
        {
            var shift=a-b;
            return Mathf.Abs(shift.y)<1.6f&&shift.x*shift.x+shift.z*shift.z < radius*radius;
        }

        public bool FindTarget(Vector3 player,out Transform target,out string prompt)
        {
            target=null;
            prompt=null;
            if(IssumRoomEntrance.Active!=null)return false;
            if(Age>=SleepAt&&Within(player,bed.position,.68f)&&SafeAt(player))
            {target=bed;prompt="Ngủ đến sáng · +5 xu";return true;}
            for(int i=0;i<lanterns.Length;i++)
                if(!lanterns[i].glow.activeSelf&&Within(player,lanterns[i].point.position,.82f))
                {target=lanterns[i].point;prompt="Thắp đèn lồng";return true;}
            if(Health<MaxHealth-.5f&&progress.mealDay!=Date&&day.villageRestoration!=null&&
                day.villageRestoration.Saved.potter&&day.potteryTrade!=null&&Within(player,day.potteryTrade.kiln.position,.8f))
            {target=day.potteryTrade.kiln;prompt="Ăn súp nóng · hồi máu";return true;}
            return false;
        }

        public Outcome Use(Transform point)
        {
            if(point==bed)
            {
                if(progress.sleptDay==Date||Age<SleepAt)return default;
                progress.sleptDay=Date;
                progress.health=MaxHealth;
                AdvanceMorning();
                return new Outcome{save=true,coins=SleepCoins,notice="Đã nghỉ ở Vọng Triều · hồi đầy máu · +5 xu"};
            }
            for(int i=0;i<lanterns.Length;i++)
                if(point==lanterns[i].point)
                {
                    progress.lightMask|=1<<i;
                    UpdateLanterns();
                    return new Outcome{save=true,notice="Đèn đã sáng. Thú tránh vòng sáng."};
                }
            if(day.potteryTrade!=null&&point==day.potteryTrade.kiln&&progress.mealDay!=Date)
            {
                progress.mealDay=Date;
                progress.health=Mathf.Min(MaxHealth,progress.health+28f);
                return new Outcome{save=true,notice="Súp nóng ở lò gốm · hồi tối đa 28 máu."};
            }
            return default;
        }

        public Outcome Tick(float dt)
        {
            if(!progress.initialized)Restore(default);
            float max=MaxHealth;
            if(max>maximumAtLoad)
                progress.health=Mathf.Min(max,progress.health+max-maximumAtLoad);
            maximumAtLoad=max;
            var player=day.notes.player.position;
            bool shelter=SafeAt(player);
            bool inRoom=IssumRoomEntrance.Active!=null||JapaneseIslandRevision.InsideHome(player)||IslandArchipelagoExpansion.InsideShelter(player);
            bool dryTarget=OnMainland(player);
            bool dark=IsDark;
            if(shelter)progress.health=Mathf.Min(max,progress.health+dt*8f);
            if(Time.time<pushUntil&&capsule.enabled&&!shelter)
                capsule.Move(push*(dt*.95f));

            if(moon!=null && moon.activeSelf!=dark)moon.SetActive(dark);
            if(fireflies!=null&&fireflies.activeSelf!=dark)fireflies.SetActive(dark);
            bool forecast=Age>=Warning && Age<Danger;
            foreach(var eyePair in eyes)
                if(eyePair.activeSelf!=forecast)eyePair.SetActive(forecast);

            if(Date>progress.dawnDay)
            {
                progress.dawnDay=Date;
                ClearWolf();
                Play(dawnBell,.52f);
                if(progress.failedDawn==Date)return new Outcome{save=true};
                progress.cleared=Mathf.Min(9999,progress.cleared+1);
                string unlock=Nights==1?" · Huy hiệu Đêm đầu tiên":Nights==7?" · Huy hiệu Bảy đêm bình an":"";
                string rested=progress.sleptDay==Date-1?" · Nghỉ qua đêm +5 xu":"";
                return new Outcome{save=true,notice="Bình minh trên Issum"+unlock+rested};
            }
            if(Age>=Warning&&Age<Dark&&progress.warningDay!=Date)
            {
                progress.warningDay=Date;
                Play(bell,.65f);
                return new Outcome{save=true,notice="Trời sắp tối, hãy về nhà."};
            }

            if(nightPack!=null&&nightPack.isActiveAndEnabled)
            {
                if(boundPack!=nightPack){nightPack.Bind(this,ReceiveBite);boundPack=nightPack;}
                if(wolf!=null&&wolf.gameObject.activeSelf)wolf.gameObject.SetActive(false);
                return nightPack.Tick(dt);
            }
            if(Age<Danger || IslandPlayModes.IsPeaceful)
            {
                ClearWolf();
                return default;
            }
            if(!ThreatActive && !shelter && !inRoom && dryTarget)SpawnWolf(player);
            if(!ThreatActive)return default;
            bool caughtInLight=SafeAt(wolf.transform.position);
            Vector3 candidate=wolf.nextPosition;
            if(caughtInLight||!SafeAt(candidate))wolf.transform.position=candidate;
            else
            {
                wolf.ResetPath();
                wolf.nextPosition=wolf.transform.position;
                retreatUntil=Time.time+1.2f;
                nextRoute=0f;
            }
            bool retreat=caughtInLight||Time.time<retreatUntil||shelter||inRoom||!dryTarget||!capsule.enabled||locomotion.IsSwimming;
            if(Time.time>=nextRoute)
            {
                nextRoute=Time.time+.27f;
                wolf.SetDestination(retreat?wolfHome:player);
            }
            if(retreat&&Vector3.Distance(wolf.transform.position,wolfHome)<.42f)
            {ClearWolf();return default;}
            float stride=wolf.velocity.magnitude*2.2f;
            for(int i=0;i<paws.Length;i++)
                paws[i].localRotation=Quaternion.Euler(Mathf.Sin(Time.time*10f+i*Mathf.PI*.9f)*Mathf.Min(stride*9f,19f),0f,0f);
            if(retreat||Time.time<nextBite||Vector3.Distance(wolf.transform.position,player)>.63f ||
                !ClearBite(wolf.transform.position,player))return default;
            nextBite=Time.time+1.55f;
            if(wolfVisual!=null)wolfVisual.Attack();
            float damage=Nights==0?8f:13f;
            return ReceiveBite(damage,wolf.transform.position);
        }

        private Outcome ReceiveBite(float damage,Vector3 from)
        {
            progress.health=Mathf.Max(0,progress.health-damage);
            hurtUntil=Time.time+.65f;
            pushUntil=Time.time+.24f;
            push=Vector3.ProjectOnPlane(day.notes.player.position-from,Vector3.up).normalized;
            if(cameraRig!=null)cameraRig.ShakeOnImpact();
            Play(growl,.62f);
            if(progress.health>0)return new Outcome{save=true};
            progress.failedDawn=Date+1;
            int loss=day.notes.Coins>0?Mathf.Max(1,Mathf.FloorToInt(day.notes.Coins*.15f)):0;
            AdvanceMorning();
            progress.health=MaxHealth*.52f;
            capsule.enabled=false;
            capsule.transform.SetPositionAndRotation(wakePoint.position,wakePoint.rotation);
            day.atmosphere.playerView.GetComponent<IssumFirstPersonView>().AlignYaw(wakePoint.eulerAngles.y);
            locomotion.ResetMovement();
            capsule.enabled=true;
            Physics.SyncTransforms();
            return new Outcome{save=true,coins=-loss,notice=loss>0?$"Bạn tỉnh lại ở Vọng Triều · rơi {loss} xu.":"Bạn tỉnh lại ở Vọng Triều."};
        }

        private bool ClearBite(Vector3 wolfFeet,Vector3 playerFeet)
        {
            Vector3 origin=wolfFeet+Vector3.up*.23f;
            var line=playerFeet+Vector3.up*.24f-origin;
            return !Physics.Raycast(origin,line.normalized,out var hit,line.magnitude,~0,QueryTriggerInteraction.Ignore)||
                hit.transform.IsChildOf(day.notes.player);
        }

        private bool OnMainland(Vector3 point)
        {
            Vector3 p=home.position;
            return Mathf.Abs(point.x-p.x)<58f&&Mathf.Abs(point.z-p.z)<50f&&point.y>5.23f&&point.y<23f;
        }

        private void SpawnWolf(Vector3 toward)
        {
            Transform best=null;
            float nearest=float.PositiveInfinity;
            var path=new NavMeshPath();
            var query=new NavMeshQueryFilter{agentTypeID=wolf.agentTypeID,areaMask=wolf.areaMask};
            if(!NavMesh.SamplePosition(toward,out var goal,.7f,query))return;
            foreach(var edge in forestEdges)
            {
                float distance=Vector3.Distance(edge.position,toward);
                if(distance<3.4f||distance>=nearest||SafeAt(edge.position)||
                    !NavMesh.CalculatePath(edge.position,goal.position,query,path)||path.status!=NavMeshPathStatus.PathComplete)continue;
                best=edge;
                nearest=distance;
            }
            if(best==null)return;
            wolfHome=best.position;
            wolf.transform.position=wolfHome;
            wolf.gameObject.SetActive(true);
            if(!wolf.Warp(wolfHome)){ClearWolf();return;}
            wolf.nextPosition=wolfHome;
            nextBite=Time.time+.7f;
            nextRoute=0f;
            retreatUntil=0f;
        }

        private void UpdateLanterns()
        {
            for(int i=0;i<lanterns.Length;i++)lanterns[i].glow.SetActive((progress.lightMask&(1<<i))!=0);
        }
        private void AdvanceMorning()
        {
            day.atmosphere.townClock.currentMinute=(Date+1)*1440f+Dawn+5f;
            pushUntil=0f;
            ClearWolf();
        }
        private void ClearWolf()
        { if(wolf!=null&&wolf.gameObject.activeSelf)wolf.gameObject.SetActive(false);if(nightPack!=null)nightPack.Clear(); }
        private void Play(AudioClip clip,float volume)
        { if(audioSource!=null&&clip!=null)audioSource.PlayOneShot(clip,volume); }
    }
}


