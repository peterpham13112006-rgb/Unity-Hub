using UnityEngine;

namespace IslandSurvival.Environment
{
    public static class TropicalPlantMeshes
    {
        // Slots: bark/stems, dark foliage, sunlit foliage.
        public static Mesh Banana()
        {
            var b=new IslandMeshBuilder();
            b.Tube(Vector3.zero,new Vector3(0,2.7f,.12f),.16f,.08f,0,9);
            for(int i=0;i<8;i++)
            {
                float angle=i*Mathf.PI*2/8;
                Vector3 outward=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                Vector3 start=new Vector3(0,2.2f+i%3*.18f,0);
                for(int s=0;s<4;s++)
                {
                    float t=s/4f,u=(s+1)/4f;
                    Vector3 a=start+outward*(t*2.3f)+Vector3.up*(Mathf.Sin(t*Mathf.PI)*.45f-t*.6f);
                    Vector3 tip=start+outward*(u*2.3f)+Vector3.up*(Mathf.Sin(u*Mathf.PI)*.45f-u*.6f);
                    b.Leaf(a,tip,Mathf.Sin((t+.12f)*Mathf.PI)*.30f,1+i%2);
                    b.Tube(a,tip,.025f,.015f,2,5);
                }
            }
            return b.Build("BroadLeafBananaPlant");
        }

        public static Mesh Bamboo()
        {
            var b=new IslandMeshBuilder();
            for(int stalk=0;stalk<5;stalk++)
            {
                float angle=stalk*2.3999f;
                Vector3 origin=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*.4f;
                float height=3.8f+stalk%3*.7f;
                Vector3 lean=new Vector3(Mathf.Cos(angle)*.35f,height,Mathf.Sin(angle)*.35f);
                for(int n=0;n<8;n++)
                {
                    Vector3 a=origin+lean*(n/8f),tip=origin+lean*((n+1)/8f);
                    b.Tube(a,tip,.065f,.055f,1,7);
                    b.Tube(tip-Vector3.up*.035f,tip+Vector3.up*.035f,.08f,.08f,2,7);
                    if(n>3)
                    {
                        Vector3 branch=tip+new Vector3(Mathf.Cos(angle+n)*.65f,.15f,Mathf.Sin(angle+n)*.65f);
                        b.Tube(tip,branch,.018f,.004f,0,5);
                        for(int leaf=0;leaf<5;leaf++)
                        {
                            float f=leaf/5f;
                            Vector3 start=Vector3.Lerp(tip,branch,f);
                            b.Leaf(start,start+new Vector3(Mathf.Sin(leaf+angle)*.4f,.10f,Mathf.Cos(leaf+angle)*.4f),.065f,1+leaf%2);
                        }
                    }
                }
            }
            return b.Build("TropicalBambooGrove");
        }

        public static Mesh TreeFern()
        {
            var b=new IslandMeshBuilder();b.Tube(Vector3.zero,Vector3.up*2.3f,.14f,.08f,0,8);
            for(int arm=0;arm<8;arm++)
            {
                float a=arm*Mathf.PI*2/8;Vector3 outward=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                Vector3 side=Vector3.Cross(Vector3.up,outward);
                for(int n=0;n<10;n++)
                {
                    float t=(n+1)/11f;
                    Vector3 center=Vector3.up*(2.3f+Mathf.Sin(t*Mathf.PI)*.4f-t*.45f)+outward*t*1.7f;
                    float size=Mathf.Sin(t*Mathf.PI)*.35f+.035f;
                    b.Leaf(center,center+side*size+outward*.12f,.07f,1);
                    b.Leaf(center,center-side*size+outward*.12f,.07f,2);
                }
            }
            return b.Build("CrownedTreeFern");
        }

        public static Mesh Kapok()
        {
            var b=new IslandMeshBuilder();b.Tube(Vector3.zero,new Vector3(.25f,8f,0),.5f,.18f,0,10);
            for(int i=0;i<6;i++)
            {
                float angle=i*Mathf.PI*2/6;Vector3 outward=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                b.Tube(outward*1.2f,Vector3.up*.8f,.16f,.3f,0,6);
                Vector3 tip=outward*(2.3f+i%2*.6f)+Vector3.up*(7.3f+i%3*.7f);
                b.Tube(new Vector3(.15f,5f,0),tip,.23f,.07f,0,7);
                b.Ellipsoid(tip+Vector3.up*.6f,new Vector3(2.3f,1.25f,2f),1+i%2,-1,7,12);
            }
            b.Ellipsoid(new Vector3(.2f,9f,0),new Vector3(2.5f,1.3f,2.5f),2,-1,7,12);
            return b.Build("TallButtressCanopyTree");
        }
    }
}
