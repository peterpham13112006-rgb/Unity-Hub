using UnityEngine;
namespace IslandSurvival.Player
{
    // Additive visual detail on the source skeleton; never moves the character controller.
    [DefaultExecutionOrder(110),DisallowMultipleComponent]
    public sealed class IslandHeroJointMotion:MonoBehaviour
    {
        public IslandBlenderAvatar avatar;public IssumFirstPersonView view;
        Transform chest,head;readonly Transform[] hips=new Transform[2],knees=new Transform[2],feet=new Transform[2];
        readonly RaycastHit[] hits=new RaycastHit[12];
        Vector3 velocity;float lean,headYaw,headPitch;Quaternion headRest,chestRest;
        public int PoseFrames {get;private set;}public float MaxFootCorrection {get;private set;}
        void Start(){foreach(var t in GetComponentsInChildren<Transform>()){switch(t.name){case "Chest":chest=t;chestRest=t.localRotation;break;case "Head":head=t;headRest=t.localRotation;break;case "Thigh_L":case "Left leg":hips[0]=t;break;case "Thigh_R":case "Right leg":hips[1]=t;break;case "Shin_L":case "Left knee":knees[0]=t;break;case "Shin_R":case "Right knee":knees[1]=t;break;case "Foot_L":case "Left ankle":feet[0]=t;break;case "Foot_R":case "Right ankle":feet[1]=t;break;}}}
        void LateUpdate()
        {
            if(Time.deltaTime<=0||avatar==null||avatar.player==null||chest==null||head==null)return;
            var p=avatar.player;var capsule=p.GetComponent<CharacterController>();
            Vector3 next=capsule.velocity;Vector3 acceleration=(next-velocity)/Mathf.Max(.01f,Time.deltaTime);velocity=next;
            float follow=1-Mathf.Exp(-Time.deltaTime*8);
            lean=Mathf.Lerp(lean,Mathf.Clamp(Vector3.Dot(acceleration,p.transform.right)*-.20f,-4,4),follow);
            float yaw=view!=null?Mathf.Clamp(Mathf.DeltaAngle(p.transform.eulerAngles.y,view.LookYaw),-30,30):0;
            headYaw=Mathf.LerpAngle(headYaw,yaw,follow);headPitch=Mathf.Lerp(headPitch,view!=null?Mathf.Clamp(view.LookPitch*.24f,-12,14):0,follow);
            chest.localRotation=chestRest;chest.rotation=Quaternion.AngleAxis(lean,p.transform.forward)*chest.rotation;
            head.localRotation=headRest;head.rotation=Quaternion.AngleAxis(headYaw,Vector3.up)*Quaternion.AngleAxis(headPitch,p.transform.right)*head.rotation;
            if(capsule.isGrounded&&!p.IsSwimming&&!p.IsRunning&&!p.IsSitting)
                for(int side=0;side<2;side++)Foot(side,p.transform);
            PoseFrames++;
        }
        void Foot(int side,Transform player)
        {
            var foot=feet[side];if(foot==null||hips[side]==null||knees[side]==null)return;
            int count=Physics.RaycastNonAlloc(foot.position+Vector3.up*.10f,Vector3.down,hits,.22f,~(1<<4),QueryTriggerInteraction.Ignore);
            float nearest=float.MaxValue;RaycastHit ground=default;bool found=false;
            for(int i=0;i<count;i++){var h=hits[i];if(h.transform.IsChildOf(player)||h.normal.y<.65f||h.distance>=nearest)continue;ground=h;nearest=h.distance;found=true;}
            if(!found)return;
            float shift=Mathf.Clamp(ground.point.y+.018f-foot.position.y,-.025f,.025f);
            MaxFootCorrection=Mathf.Max(MaxFootCorrection,Mathf.Abs(shift));
            Vector3 target=foot.position+Vector3.up*shift;var upper=hips[side];var knee=knees[side];var oldRotation=foot.rotation;
            float a=Vector3.Distance(upper.position,knee.position),b=Vector3.Distance(knee.position,foot.position);var delta=target-upper.position;
            float d=Mathf.Clamp(delta.magnitude,Mathf.Abs(a-b)+.0001f,a+b-.0001f);var dir=delta.normalized;
            float along=(a*a+d*d-b*b)/(2*d);var pole=Vector3.ProjectOnPlane(player.forward,dir).normalized;
            var bend=upper.position+dir*along+pole*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            upper.rotation=Quaternion.FromToRotation(knee.position-upper.position,bend-upper.position)*upper.rotation;
            knee.rotation=Quaternion.FromToRotation(foot.position-knee.position,upper.position+dir*d-knee.position)*knee.rotation;
            foot.rotation=Quaternion.RotateTowards(Quaternion.identity,Quaternion.FromToRotation(Vector3.up,ground.normal),6)*oldRotation;
        }
    }
}

