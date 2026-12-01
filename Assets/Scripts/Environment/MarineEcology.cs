using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace IslandSurvival.Environment
{
    [DisallowMultipleComponent]
    public sealed class MarineEcology : MonoBehaviour
    {
        private sealed class Actor
        {
            public MarineVisual visual;
            public HabitatBody body;
            public SpeciesData profile;
            public Vector3 velocity, leapDirection;
            public float speedScale=1f, leapStart=-100f, nextLeap;
            public bool pooled;
            public Vector3 home, target, formation;
            public float speed, radius, nextTarget, minimumDepth, swimDepth;
        }
        private sealed class School
        {
            public Vector3 center, target, home;
            public float nextTarget;
            public readonly List<Actor> fish = new List<Actor>();
        }
        private readonly Dictionary<MarineSpecies, Stack<Actor>> _pool = new Dictionary<MarineSpecies, Stack<Actor>>();
        private readonly List<Actor> _ownedAnimals = new List<Actor>();
        private readonly List<Actor> _animals = new List<Actor>();
        private readonly List<School> _schools = new List<School>();
        private readonly List<GameObject> _reefs = new List<GameObject>();
        private readonly List<GameObject> _shorePlants = new List<GameObject>();
        private readonly List<Transform> _kelp = new List<Transform>();
        private IslandWaterEnvironment _water;
        private Transform _player;
        private MarineModelFactory _models;
        private readonly System.Random _random = new System.Random(39177);
        private Vector3 _region;
        private bool _building;
        private float _nextRegion, _previousNight = -1f, _nextSparkle;
        private ParticleSystem _plankton, _splash;
        private Texture2D _softDot;
        private Material _particleMaterial;

        public static void EnsureForCurrentScene()
        {
            if (FindAnyObjectByType<MarineEcology>() != null) return;
            new GameObject("Island_Marine_Ecology").AddComponent<MarineEcology>();
        }

        private IEnumerator Start()
        {
            _water = IslandWaterEnvironment.EnsureForCurrentScene();
            var player = GameObject.FindWithTag("Player");
            if (player == null) yield break;
            _player = player.transform;
            _models = new MarineModelFactory();
            MakeParticles();
            yield return Populate();
        }

        private IEnumerator Populate()
        {
            _building = true; _region = _player.position;
            int created = 0;
            for(int attempt=0;attempt<180 && _shorePlants.Count<16;attempt++)
            {
                Vector3 p=_region+new Vector3(Range(-55,55),0,Range(-55,55));
                p.y=_water.GroundHeight(p);
                if(p.y<_water.seaLevel+.4f || p.y>_water.seaLevel+4.5f || PlanarDistance(p,_region)<6f) continue;
                bool nearWater=false;
                for(int side=0;side<4;side++)
                {
                    Vector3 neighbor=p+new Vector3(Mathf.Cos(side*Mathf.PI*.5f),0,Mathf.Sin(side*Mathf.PI*.5f))*6f;
                    if(_water.SampleWater(neighbor,out float level,out _) && level<=_water.seaLevel+.2f) {nearWater=true;break;}
                }
                if(!nearWater) continue;
                bool crowded=false;foreach(var plant in _shorePlants) if(plant!=null && PlanarDistance(plant.transform.position,p)<4) {crowded=true;break;}
                if(crowded) continue;
                var mushroom=_models.MeshObject("CoastalGlowingFungi",_models.ShoreMushroom(),_models.Palette(8+_shorePlants.Count%3),transform,p);
                mushroom.transform.localScale=Vector3.one*Range(1.3f,2.1f);_shorePlants.Add(mushroom);
                if(_shorePlants.Count%4==0) yield return null;
            }
            for (int attempt=0;attempt<500 && _reefs.Count<24;attempt++)
            {
                float angle = Next()*Mathf.PI*2;
                float radius = created < 5 ? Range(5,22) : Range(12,68);
                Vector3 point = _region + new Vector3(Mathf.Cos(angle)*radius,0,Mathf.Sin(angle)*radius);
                if (!_water.SampleWater(point,out float level,out float depth) || level > _water.seaLevel+.2f || depth < .9f || depth > 7f) continue;
                bool crowded=false;
                foreach(var reef in _reefs) if(reef!=null && PlanarDistance(reef.transform.position,point)<4f) { crowded=true;break; }
                if(crowded) continue;
                var root=new GameObject("LivingCoralReef");root.transform.SetParent(transform,false);
                root.transform.position=new Vector3(point.x,_water.GroundHeight(point),point.z);_reefs.Add(root);
                for(int i=0;i<7;i++)
                {
                    int variety=i%5;
                    Vector3 p=point+new Vector3(Range(-1.3f,1.3f),0,Range(-1.3f,1.3f));
                    if(!_water.SampleWater(p,out _,out float d) || d<.55f) continue;
                    p.y=_water.GroundHeight(p)+.025f;
                    var coral=_models.MeshObject(variety==4 ? "SwayingSeaweed" : "ReefCoralAndSeaLife",_models.Reef(variety),_models.Palette(8+i%4),root.transform,Vector3.zero);
                    coral.transform.position=p;
                    coral.transform.rotation=Quaternion.Euler(0,Next()*360,0);
                    coral.transform.localScale=Vector3.one*Mathf.Min(Range(.7f,1.7f),d*.65f);
                    if(variety==4) _kelp.Add(coral.transform);
                }
                created++;
                if(created%3==0) yield return null;
            }
            int nearSchools=0;
            foreach(var school in _schools) if(PlanarDistance(school.center,_region)<100) nearSchools++;
            for(int i=nearSchools;i<3 && _schools.Count<3;i++)
            {
                if(!FindWater(_region,2f,6f,70f,out var anchor)) continue;
                var school=new School { center=anchor,home=anchor,target=anchor };
                for(int n=0;n<22;n++)
                {
                    Vector3 formation=new Vector3(Range(-2.8f,2.8f),Range(-.3f,.3f),Range(-2.8f,2.8f));
                    var profile=SpeciesData.Get(SpeciesKind.TropicalFish);
                    if(!WildlifeHabitat.Project(profile,anchor+formation,out var spawn)) spawn=anchor;
                    var actor=Acquire(MarineSpecies.ReefFish,n+i,spawn);
                    if(actor==null) continue;
                    actor.formation=formation;actor.visual.root.transform.localScale=Vector3.one*Range(.35f,.65f);
                    school.fish.Add(actor);
                }
                if(school.fish.Count>0) _schools.Add(school);yield return null;
            }
            SpawnAnimals(MarineSpecies.Shark,2,4.5f,2.4f,1.1f);
            SpawnAnimals(MarineSpecies.Dolphin,3,3.5f,3.2f,.8f);
            SpawnAnimals(MarineSpecies.Turtle,3,1.5f,.75f,.65f);
            SpawnAnimals(MarineSpecies.Ray,2,1.8f,1.1f,1.4f);
            SpawnAnimals(MarineSpecies.Jellyfish,5,1.8f,.28f,1.0f);
            _building=false;
        }

        private Actor Acquire(MarineSpecies species,int variant,Vector3 anchor)
        {
            var profile=SpeciesData.Get((SpeciesKind)((int)species+4));
            if(!WildlifeHabitat.Project(profile,anchor,out _)) return null;
            Actor actor=null;
            if(_pool.TryGetValue(species,out var pool) && pool.Count>0) actor=pool.Pop();
            if(actor==null)
            {
                int total=0;foreach(var owned in _ownedAnimals) if(owned.visual.species==species) total++;
                if(total>=profile.maximumPopulation) return null;
                var visual=_models.Creature(species,transform,variant);
                actor=new Actor { visual=visual,body=visual.root.AddComponent<HabitatBody>() };
                _ownedAnimals.Add(actor);
            }
            actor.pooled=false;actor.profile=profile;actor.visual.root.SetActive(true);
            actor.visual.root.transform.localScale=Vector3.one;
            if(!actor.body.Configure(profile,anchor)) {Recycle(actor);return null;}
            actor.home=actor.visual.root.transform.position;actor.target=actor.home;actor.velocity=Vector3.zero;
            actor.minimumDepth=profile.minimumDepth;actor.swimDepth=profile.swimDepth;actor.speed=profile.speed;
            actor.radius=species==MarineSpecies.Shark || species==MarineSpecies.Dolphin ? 24f : 9f;
            actor.nextTarget=0;actor.speedScale=Range(.85f,1.15f);actor.leapStart=-100f;actor.nextLeap=Time.time+Range(8,27);
            return actor;
        }
        private void Recycle(Actor actor)
        {
            if(actor==null || actor.pooled) return;
            if(actor.visual.root==null) {_ownedAnimals.Remove(actor);return;}
            actor.pooled=true;actor.body.Stop();actor.visual.root.SetActive(false);
            if(!_pool.TryGetValue(actor.visual.species,out var pool)) {_pool[actor.visual.species]=pool=new Stack<Actor>();}
            pool.Push(actor);
        }
        private void SpawnAnimals(MarineSpecies species,int desired,float minDepth,float speed,float swimDepth)
        {
            var profile=SpeciesData.Get((SpeciesKind)((int)species+4));
            int count=0;foreach(var animal in _animals) if(animal.visual.species==species) count++;
            for(int i=count;i<Mathf.Min(desired,profile.maximumPopulation);i++)
            {
                if(!FindWater(_region,profile.minimumDepth,30f,95f,out var anchor,profile)) continue;
                var actor=Acquire(species,i,anchor);if(actor==null) continue;
                if(species==MarineSpecies.Jellyfish) actor.visual.root.transform.localScale=Vector3.one*Range(.7f,1.2f);
                _animals.Add(actor);
            }
        }
        public bool TryReleaseFish(Vector3 requestedPosition)
        {
            if(_models==null) return false;
            var profile=SpeciesData.Get(SpeciesKind.TropicalFish);
            if(!WildlifeHabitat.FindNearby(profile,requestedPosition,12f,out var spawn)) return false;
            var actor=Acquire(MarineSpecies.ReefFish,_ownedAnimals.Count,spawn);
            if(actor==null) return false;
            actor.visual.root.transform.localScale=Vector3.one*.5f;
            _animals.Add(actor);return true;
        }

        private bool FindWater(Vector3 center,float minimum,float maximum,float radius,out Vector3 point,SpeciesData profile=null)
        {
            for(int i=0;i<140;i++)
            {
                float angle=Next()*Mathf.PI*2f;float distance=Range(7f,radius);
                var p=center+new Vector3(Mathf.Cos(angle)*distance,0,Mathf.Sin(angle)*distance);
                if(!WildlifeHabitat.WaterAt(p,out float level,out float bed,out bool ocean) || !ocean || level-bed<minimum || level-bed>maximum) continue;
                var species=profile!=null ? profile : SpeciesData.Get(SpeciesKind.TropicalFish);
                p.y=level-species.swimDepth;
                if(WildlifeHabitat.Project(species,p,out point)) return true;
            }
            point=Vector3.zero;return false;
        }

        private void Update()
        {
            if(_models==null || _water==null || _player==null) return;
            float time=Time.time,dt=Time.deltaTime;
            float night=DayNightCycle.Instance!=null ? DayNightCycle.Instance.NightFactor : 0f;
            if(Mathf.Abs(night-_previousNight)>.01f) { _models.SetNight(night);_previousNight=night; }
            foreach(var school in _schools) UpdateSchool(school,time,dt);
            foreach(var animal in _animals) UpdateAnimal(animal,time,dt);
            for(int i=0;i<_kelp.Count;i++)
                if(_kelp[i]!=null)
                {
                    var euler=_kelp[i].localEulerAngles;euler.z=Mathf.Sin(time*1.4f+i)*3f;_kelp[i].localEulerAngles=euler;
                }
            if(night>.1f && time>=_nextSparkle)
            {
                _nextSparkle=time+.045f;
                Vector3 p=_player.position+new Vector3(Range(-18,18),0,Range(-18,18));
                if(_water.SampleWater(p,out float level,out float depth) && depth<8f)
                    _plankton.Emit(new ParticleSystem.EmitParams { position=new Vector3(p.x,level+.04f,p.z),startColor=new Color(.15f,1.4f,1.8f,night*.55f) },1);
                else
                {
                    float ground=_water.GroundHeight(p);
                    if(ground>_water.seaLevel && ground<_water.seaLevel+1f)
                        _plankton.Emit(new ParticleSystem.EmitParams { position=new Vector3(p.x,ground+.055f,p.z),startColor=new Color(.12f,1.1f,1.5f,night*.4f),startSize=.025f },1);
                }
            }
            if(time>_nextRegion && !_building)
            {
                _nextRegion=time+2f;
                if(PlanarDistance(_region,_player.position)>55f) { RemoveDistant();StartCoroutine(Populate()); }
            }
        }

        private void UpdateSchool(School school,float time,float dt)
        {
            var profile=SpeciesData.Get(SpeciesKind.TropicalFish);
            bool visible=PlanarDistance(school.center,_player.position)<profile.viewDistance;
            foreach(var fish in school.fish) if(fish.visual.root.activeSelf!=visible) fish.visual.root.SetActive(visible);
            if(!visible) return;
            if(!WildlifeHabitat.IsPlanarValid(profile,school.center) && WildlifeHabitat.FindNearby(profile,school.center,20f,out var safe)) school.center=safe;
            if(time>school.nextTarget || PlanarDistance(school.center,school.target)<1f)
            {
                school.nextTarget=time+Range(4,8);
                if(FindWater(school.home,profile.minimumDepth,8f,18f,out var target,profile) && WildlifeHabitat.SegmentValid(profile,school.center,target)) school.target=target;
            }
            Vector3 heading=school.target-school.center;heading.y=0;
            Vector3 centerNext=school.center+heading.normalized*profile.speed*.8f*dt;
            if(WildlifeHabitat.SegmentValid(profile,school.center,centerNext) && WildlifeHabitat.Project(profile,centerNext,out var projected)) school.center=projected;
            else school.nextTarget=0;
            Quaternion formationRotation=heading.sqrMagnitude>.001f ? Quaternion.LookRotation(heading) : Quaternion.identity;
            foreach(var actor in school.fish)
            {
                Vector3 position=actor.visual.root.transform.position;
                Vector3 goal=school.center+formationRotation*actor.formation;
                if(!WildlifeHabitat.Project(profile,goal,out goal)) goal=school.center;
                Vector3 separation=Vector3.zero,alignment=Vector3.zero;int neighbors=0;
                foreach(var other in school.fish)
                {
                    if(other==actor) continue;
                    Vector3 away=position-other.visual.root.transform.position;away.y=0;
                    float d=away.sqrMagnitude;
                    if(d<.7f*.7f && d>.0001f) separation+=away/Mathf.Max(.05f,d);
                    if(d<9f) {alignment+=other.velocity;neighbors++;}
                }
                if(neighbors>0) alignment/=neighbors;
                Vector3 desired=(goal-position)*1.4f+separation*.7f+alignment*.3f;
                Vector3 awayPlayer=position-_player.position;awayPlayer.y=0;
                bool fleeing=awayPlayer.magnitude<profile.fleeDistance;
                if(fleeing) desired+=awayPlayer.normalized*4f;
                desired.y=0;
                float speed=(fleeing ? profile.fleeSpeed : profile.speed)*actor.speedScale;
                actor.body.Waypoint=goal;
                Steer(actor,desired,speed,dt,time,false,0);
            }
        }
        private void UpdateAnimal(Actor animal,float time,float dt)
        {
            if(animal.visual.root==null || animal.body==null) return;
            bool visible=PlanarDistance(animal.visual.root.transform.position,_player.position)<animal.profile.viewDistance;
            if(animal.visual.root.activeSelf!=visible) animal.visual.root.SetActive(visible);
            if(!visible) return;
            Vector3 position=animal.visual.root.transform.position;
            if(time>animal.nextTarget || PlanarDistance(position,animal.target)<1f)
            {
                animal.nextTarget=time+Range(4,10);
                if(FindWater(animal.home,animal.profile.minimumDepth,35f,animal.radius,out var target,animal.profile) && WildlifeHabitat.SegmentValid(animal.profile,position,target)) animal.target=target;
            }
            Vector3 desired=animal.target-position;desired.y=0;
            Vector3 awayPlayer=position-_player.position;awayPlayer.y=0;
            bool fleeing=awayPlayer.magnitude<animal.profile.fleeDistance;
            if(fleeing) desired+=awayPlayer.normalized*6f;
            float speed=(fleeing ? animal.profile.fleeSpeed : animal.profile.speed)*animal.speedScale;
            bool breach=false;float pitch=0;
            if(animal.visual.species==MarineSpecies.Dolphin && WildlifeHabitat.WaterAt(position,out float level,out _,out _))
            {
                if(time>=animal.nextLeap)
                {
                    animal.nextLeap=time+Range(24,32);
                    var direction=desired.sqrMagnitude>.001f ? desired.normalized : animal.visual.root.transform.forward;
                    if(WildlifeHabitat.SegmentValid(animal.profile,position,position+direction*speed*1.7f)) {animal.leapStart=time;animal.leapDirection=direction;}
                }
                float leap=(time-animal.leapStart)/1.5f;
                breach=leap>=0 && leap<=1f;
                if(breach) {desired=animal.leapDirection;pitch=-Mathf.Cos(leap*Mathf.PI)*32f;}
                // Retain the intentional breach flag during the smooth landing.
                breach|=time-animal.leapStart<2.5f && position.y>level-animal.profile.halfHeight-.06f;
                if(leap>.92f && leap<.92f+dt/1.5f) Splash(new Vector3(position.x,level+.04f,position.z));
            }
            animal.body.Waypoint=animal.target;
            if(!Steer(animal,desired,speed,dt,time,breach,pitch)) animal.nextTarget=0;
        }
        private bool Steer(Actor actor,Vector3 direction,float speed,float dt,float time,bool breach,float pitch)
        {
            if(!actor.body.IsValidNow()) {actor.body.Recover(dt);actor.velocity=Vector3.zero;return false;}
            var root=actor.visual.root.transform;
            actor.velocity=Vector3.Lerp(actor.velocity,direction.normalized*speed,1-Mathf.Exp(-dt*4f));
            Vector3 next=root.position+actor.velocity*dt;
            if(!WildlifeHabitat.WaterAt(next,out float level,out float bed,out _)) {actor.velocity=Vector3.zero;return false;}
            float y=actor.visual.species==MarineSpecies.Ray ? bed+.42f : level-actor.profile.swimDepth+Mathf.Sin(time*.8f+actor.visual.phase)*.035f;
            if(breach)
            {
                float t=Mathf.Clamp01((time-actor.leapStart)/1.5f);
                y=level-actor.profile.swimDepth+Mathf.Sin(t*Mathf.PI)*2f;
            }
            next.y=Mathf.Lerp(root.position.y,y,1-Mathf.Exp(-dt*6f));
            bool moved=actor.body.TryMove(next,speed,dt,breach,false);
            if(!moved && !actor.body.IsRecovering)
            {
                for(int turn=0;turn<5;turn++)
                {
                    float sign=actor.visual.phase%2f<1f ? -1f : 1f;
                    Vector3 alternate=Quaternion.Euler(0,(60f+turn*30f)*sign,0)*actor.velocity;
                    next=root.position+alternate*dt;next.y=y;
                    if(!actor.body.TryMove(next,speed,dt,false,false)) continue;
                    actor.velocity=alternate;moved=true;break;
                }
            }
            if(moved && actor.velocity.sqrMagnitude>.001f)
            {
                float yaw=Mathf.Atan2(actor.velocity.x,actor.velocity.z)*Mathf.Rad2Deg;
                float bank=Mathf.Clamp(Mathf.DeltaAngle(root.eulerAngles.y,yaw)*-.4f,-12f,12f);
                root.rotation=Quaternion.Slerp(root.rotation,Quaternion.LookRotation(actor.velocity.normalized)*Quaternion.Euler(pitch,0,bank),1-Mathf.Exp(-dt*actor.profile.turnSpeed));
            }
            else if(!moved) actor.velocity=Vector3.zero;
            _models.Animate(actor.visual,time,actor.visual.species==MarineSpecies.Jellyfish ? 2f : 3.5f+speed*2f);
            return moved;
        }

        private void RemoveDistant()
        {
            for(int i=_reefs.Count-1;i>=0;i--) if(_reefs[i]==null || PlanarDistance(_reefs[i].transform.position,_player.position)>135f) { if(_reefs[i]!=null) Destroy(_reefs[i]);_reefs.RemoveAt(i); }
            _kelp.RemoveAll(t=>t==null);
            for(int i=_shorePlants.Count-1;i>=0;i--) if(_shorePlants[i]==null || PlanarDistance(_shorePlants[i].transform.position,_player.position)>135f) {if(_shorePlants[i]!=null) Destroy(_shorePlants[i]);_shorePlants.RemoveAt(i);}
            for(int i=_animals.Count-1;i>=0;i--) if(_animals[i].visual.root==null || PlanarDistance(_animals[i].visual.root.transform.position,_player.position)>145f) { Recycle(_animals[i]);_animals.RemoveAt(i); }
            for(int i=_schools.Count-1;i>=0;i--) if(PlanarDistance(_schools[i].center,_player.position)>135f) { foreach(var fish in _schools[i].fish) Recycle(fish);_schools.RemoveAt(i); }
        }

        private void MakeParticles()
        {
            _softDot=new Texture2D(32,32,TextureFormat.RGBA32,false);_softDot.wrapMode=TextureWrapMode.Clamp;
            for(int y=0;y<32;y++) for(int x=0;x<32;x++) { float r=new Vector2((x-15.5f)/15.5f,(y-15.5f)/15.5f).magnitude;_softDot.SetPixel(x,y,new Color(1,1,1,Mathf.Pow(Mathf.Clamp01(1-r),2))); }
            _softDot.Apply(false,true);
            _particleMaterial=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { renderQueue=3000 };
            _particleMaterial.SetTexture("_BaseMap",_softDot);_particleMaterial.SetFloat("_Surface",1);_particleMaterial.SetFloat("_ZWrite",0);
            _particleMaterial.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);_particleMaterial.SetFloat("_DstBlend",(float)BlendMode.One);
            _particleMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _plankton=MakeEmitter("BioluminescentPlankton",false);_splash=MakeEmitter("DolphinSplash",true);
        }
        private ParticleSystem MakeEmitter(string name,bool splash)
        {
            var go=new GameObject(name);go.transform.SetParent(transform,false);var ps=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;main.loop=true;main.playOnAwake=false;main.maxParticles=180;main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.startSpeed=0f;
            main.startLifetime=splash ? .6f : 2.6f;main.startSize=splash ? .09f : .045f;main.gravityModifier=splash ? .65f : 0f;
            var emission=ps.emission;emission.enabled=false;var shape=ps.shape;shape.enabled=false;
            var color=ps.colorOverLifetime;color.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[] {new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[] {new GradientAlphaKey(0,0),new GradientAlphaKey(1,.15f),new GradientAlphaKey(0,1)});color.color=gradient;
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial=_particleMaterial;ps.Play();return ps;
        }
        private void Splash(Vector3 point)
        {
            for(int i=0;i<16;i++) _splash.Emit(new ParticleSystem.EmitParams {position=point,velocity=new Vector3(Range(-.6f,.6f),Range(.5f,1.6f),Range(-.6f,.6f)),startColor=new Color(.55f,.9f,1f,.65f)},1);
        }
        private float Next() => (float)_random.NextDouble();
        private float Range(float a,float b) => Mathf.Lerp(a,b,Next());
        private static float PlanarDistance(Vector3 a,Vector3 b) => Vector2.Distance(new Vector2(a.x,a.z),new Vector2(b.x,b.z));
        private void OnDestroy()
        {
            if(_models!=null) _models.Dispose();
            if(_particleMaterial!=null) Destroy(_particleMaterial);
            if(_softDot!=null) Destroy(_softDot);
        }
    }
}
