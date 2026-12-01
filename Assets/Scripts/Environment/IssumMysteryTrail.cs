using System;
using UnityEngine;

namespace IslandLife
{
    [DisallowMultipleComponent]
    public sealed class IssumMysteryTrail : MonoBehaviour
    {
        [Serializable]
        public sealed class Site
        {
            public Transform point;
            public Transform mechanism;
            public Vector3 revealedOffset;
            public Vector3 revealedRotation;
            public GameObject reveal;
        }

        public Transform logbook;
        // Chỉ số 0 là Sóng, 1 là Núi, 2 là Sao. Mỗi đảo giữ một dấu.
        public Site[] sites;
        public Transform[] runeStands;
        public GameObject[] runeLights;
        public Transform vaultApproach, cache, cacheLid;
        public GameObject vaultGlow;
        public AudioClip chime;
        private AudioSource sound;
        private Vector3[] origins;
        private Quaternion[] orientations;
        private Quaternion lidClosed;
        private int state;
        private bool tracked;
        private const int ReadFlag=1, SolvedFlag=16, ClaimedFlag=32;
        private const int TrackFlag=256;
        private static readonly int[] Sequence={1,0,2};
        private static readonly string[] Rune={"Sóng","Núi","Sao"};
        private static readonly string[] Labels={"Gõ bát đá","Kéo pa lăng mỏ","Xoay đĩa trăng"};
        private static readonly string[] Insights={
            "Đá ngân sau nhịp trầm. Dấu Sóng đứng giữa.",
            "Sau cánh máng là nét núi. Dấu Núi mở đầu.",
            "Đĩa quay về ánh sáng. Dấu Sao khép lại."
        };

        public bool Tracked => tracked;
        public bool Started => (state&ReadFlag)!=0;
        public bool Solved => (state&SolvedFlag)!=0;
        public bool Completed => (state&ClaimedFlag)!=0;
        public int Count
        {
            get
            {
                int count=0;
                for(int i=0;i<Sequence.Length;i++) if(HasClue(i)) count++;
                return count;
            }
        }
        public int Saved => state|(tracked?TrackFlag:0);
        public float Progress => Completed?1f:!Started?0f:.14f+Count*.16f+Step*.11f;
        private int Step { get=> (state>>6)&3; set=> state=(state&~192)|(value<<6); }

        public Transform Objective(Vector3 player)
        {
            if(!tracked || Completed) return null;
            if(!Started) return logbook;
            Transform closest=null;
            float distance=float.PositiveInfinity;
            for(int i=0;i<sites.Length;i++)
            {
                if(HasClue(i)) continue;
                var candidate=sites[i].point;
                float delta=(candidate.position-player).sqrMagnitude;
                if(delta>=distance) continue;
                distance=delta;
                closest=candidate;
            }
            return closest!=null ? closest : Solved ? cache : vaultApproach;
        }

        public string Instruction => !Started ? "Tìm sổ tay trong Nhà Gỗ Vọng Triều." :
            Completed ? "Đã mở Kho Sao · 5/5." :
            Count<3 ? $"Giải các dấu ở Đảo Rừng, Đảo Mỏ và Đảo Đồng Cỏ · {Count}/3." :
            Solved ? "Mở rương ở Kho Sao." : $"Kho Sao · xoay trụ theo manh mối · {Step}/3.";

        public string Notes
        {
            get
            {
                if(!Started) return "M Theo dõi Nhà Gỗ Vọng Triều.";
                string notes = "Hồ sơ Vọng Triều";
                for(int i=0;i<Sequence.Length;i++) if(HasClue(i)) notes+="\n"+Insights[i];
                return notes;
            }
        }

        private bool HasClue(int i)=>(state&(2<<i))!=0;

        private void Awake()
        {
            origins=new Vector3[sites.Length];
            orientations=new Quaternion[sites.Length];
            for(int i=0;i<sites.Length;i++)
            {
                origins[i]=sites[i].mechanism.localPosition;
                orientations[i]=sites[i].mechanism.localRotation;
            }
            lidClosed=cacheLid.localRotation;
            sound=GetComponent<AudioSource>();
            ApplyVisuals(true);
        }

        public void ToggleTracking()=>tracked=!tracked;

        public void Restore(int saved)
        {
            state=saved&255;
            tracked=(saved&TrackFlag)!=0;
            if(!Started) state=0;
            if(Count!=3) state&=~240;
            if(!Solved)
            {
                state&=~ClaimedFlag;
                if(Step>=Sequence.Length) Step=0;
            }
            ApplyVisuals(true);
        }

        public bool FindTarget(Vector3 feet,out Transform target,out string label)
        {
            Transform best=null;
            string prompt=null;
            float bestDistance=.96f*.96f;
            Offer(logbook,Started?"Đọc lại sổ tay":"Đọc sổ tay Vọng Triều");
            for(int i=0;i<sites.Length;i++)
                Offer(sites[i].point,HasClue(i)?"Xem lại dấu "+Rune[i]:Labels[i]);
            if(!Solved)
            {
                for(int i=0;i<runeStands.Length;i++) Offer(runeStands[i],"Xoay trụ "+Rune[i]);
            }
            else if(!Completed) Offer(cache,"Mở rương Kho Sao");
            target=best;
            label=prompt;
            return best!=null;

            void Offer(Transform point,string action)
            {
                if(point==null || !point.gameObject.activeInHierarchy) return;
                float distance=(point.position-feet).sqrMagnitude;
                if(distance>=bestDistance) return;
                bestDistance=distance;
                best=point;
                prompt=action;
            }
        }

        public bool Use(Transform at,out string message,out int reward)
        {
            message=null;
            reward=0;
            if(at==null)return false;
            if(at==logbook)
            {
                state|=ReadFlag;
                tracked=true;
                message="Sổ tay: Ba hòn đảo giữ ba dấu. Hãy ghi lại thứ tự, rồi tới Kho Sao ở Đảo Bí Ẩn.";
                PlayChime();
                return true;
            }
            for (int i=0;i<sites.Length;i++)
            {
                if(at!=sites[i].point)continue;
                if(!Started){message="Ghi chú trong Nhà Gỗ Vọng Triều sẽ giải thích cơ cấu này.";return true;}
                state|=2<<i;
                message=Insights[i]+$"  ({Count}/3)";
                ApplyVisuals(false);
                PlayChime();
                return true;
            }
            for(int i=0;i<runeStands.Length;i++)
            {
                if(at!=runeStands[i] || Solved)continue;
                if(Count!=3){message=$"Còn thiếu dấu khắc · {Count}/3. Bấm J đọc sổ tay.";return true;}
                if(i!=Sequence[Step])
                {
                    Step=0;
                    message="Trụ im bặt. Thứ tự đã về đầu. Mở sổ J để đối chiếu ba dấu.";
                    ApplyVisuals(false);
                    return true;
                }
                Step++;
                if(Step==Sequence.Length)state|=SolvedFlag;
                message=Solved?"Kho Sao đã mở khóa. Hãy lại gần rương.":$"Trụ {Rune[i]} sáng · {Step}/3.";
                ApplyVisuals(false);
                PlayChime();
                return true;
            }
            if(at==cache && Solved && !Completed)
            {
                state|=ClaimedFlag;
                reward=45;
                message="Đã tìm thấy hải đồ của người giữ đảo · +45 xu.";
                ApplyVisuals(false);
                PlayChime();
                return true;
            }
            return false;
        }

        private void PlayChime()
        {
            if(sound!=null&&chime!=null) sound.PlayOneShot(chime,.32f);
        }

        private void ApplyVisuals(bool immediate)
        {
            for(int i=0;i<sites.Length;i++) sites[i].reveal.SetActive(HasClue(i));
            for(int i=0;i<runeLights.Length;i++)
                runeLights[Sequence[i]].SetActive(i<Step);
            vaultGlow.SetActive(Solved);
            if(immediate) Animate(1,true);
        }

        private void Update()
        {
            if(Time.deltaTime>0 && Started) Animate(Time.deltaTime,false);
        }

        private void Animate(float dt,bool immediate)
        {
            for(int i=0;i<sites.Length;i++)
            {
                var site=sites[i];
                if(!immediate && !HasClue(i)) continue;
                bool open=HasClue(i);
                var pos=origins[i]+(open?site.revealedOffset:Vector3.zero);
                var angle=orientations[i]*(open?Quaternion.Euler(site.revealedRotation):Quaternion.identity);
                site.mechanism.localPosition=immediate?pos:Vector3.MoveTowards(site.mechanism.localPosition,pos,dt*.85f);
                site.mechanism.localRotation=immediate?angle:Quaternion.RotateTowards(site.mechanism.localRotation,angle,dt*155f);
            }
            Quaternion lid=lidClosed*(Completed?Quaternion.Euler(-103,0,0):Quaternion.identity);
            cacheLid.localRotation=immediate?lid:Quaternion.RotateTowards(cacheLid.localRotation,lid,dt*150);
        }
    }
}
