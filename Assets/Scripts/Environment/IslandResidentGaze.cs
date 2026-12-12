using UnityEngine;
using FloatingIslandDefense.Residents;
using IslandSurvival.Player;

[DefaultExecutionOrder(115),DisallowMultipleComponent]
public sealed class IslandResidentGaze:MonoBehaviour
{
    public IssumResident resident;public Transform viewer;public int seed;
    Transform head;Quaternion rest;float yaw,pitch;
    void Start(){foreach(var t in GetComponentsInChildren<Transform>())if(t.name=="Head"){head=t;rest=t.localRotation;break;}}
    void LateUpdate()
    {
        if(head==null||Time.deltaTime<=0||resident==null)return;
        float target=Mathf.Sin(Time.time*.23f+seed)*5,vertical=Mathf.Sin(Time.time*.31f+seed)*1.2f;
        if(viewer!=null&&resident.state!=ResidentState.Sleeping)
        {
            Vector3 delta=viewer.position+Vector3.up*.30f-head.position;
            if(delta.sqrMagnitude<1.4f*1.4f)
            {
                var local=resident.transform.InverseTransformDirection(delta);
                float angle=Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg;
                if(Mathf.Abs(angle)<70){target=Mathf.Clamp(angle,-32,32);vertical=Mathf.Clamp(-Mathf.Atan2(local.y,new Vector2(local.x,local.z).magnitude)*Mathf.Rad2Deg,-8,10);}
            }
        }
        float f=1-Mathf.Exp(-Time.deltaTime*3.5f);yaw=Mathf.LerpAngle(yaw,target,f);pitch=Mathf.Lerp(pitch,vertical,f);
        head.localRotation=rest;
        head.rotation=Quaternion.AngleAxis(yaw,resident.transform.up)*Quaternion.AngleAxis(pitch,resident.transform.right)*head.rotation;
    }
}
