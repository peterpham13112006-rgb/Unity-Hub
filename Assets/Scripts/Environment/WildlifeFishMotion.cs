using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace IslandSurvival.Environment
{
    // Gives the existing one-piece OBJ fish a bending tail without replacing
    // their original geometry, textures, material slots or forward direction.
    public sealed class WildlifeFishMotion : MonoBehaviour
    {
        private readonly List<Material> _owned=new List<Material>();
        private readonly Dictionary<MeshRenderer,Material[]> _originals=new Dictionary<MeshRenderer,Material[]>();
        private readonly Dictionary<MeshRenderer,ShadowCastingMode> _shadows=new Dictionary<MeshRenderer,ShadowCastingMode>();
        private void Start()
        {
            var shader=Resources.Load<Shader>("Wildlife/FishSwim");if(shader==null) return;
            float motionPhase=Random.Range(0f,Mathf.PI*2f);
            var block=new MaterialPropertyBlock();
            foreach(var renderer in GetComponentsInChildren<MeshRenderer>())
            {
                var filter=renderer.GetComponent<MeshFilter>();if(filter==null || filter.sharedMesh==null) continue;
                var originals=renderer.sharedMaterials;_originals.Add(renderer,originals);_shadows.Add(renderer,renderer.shadowCastingMode);
                var materials=new Material[originals.Length];
                for(int i=0;i<originals.Length;i++)
                {
                    var source=originals[i];var material=new Material(shader) {name="Swimming_"+(source!=null ? source.name : "Fish"),enableInstancing=true};
                    if(source!=null)
                    {
                        material.SetColor("_BaseColor",source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : source.color);
                        if(source.HasProperty("_BaseMap")) material.SetTexture("_BaseMap",source.GetTexture("_BaseMap"));
                        else if(source.mainTexture!=null) material.SetTexture("_BaseMap",source.mainTexture);
                    }
                    materials[i]=material;_owned.Add(material);
                }
                renderer.sharedMaterials=materials;renderer.shadowCastingMode=ShadowCastingMode.Off;
                var bounds=filter.sharedMesh.bounds;
                renderer.GetPropertyBlock(block);block.SetVector("_FishBounds",new Vector4(bounds.min.z,Mathf.Max(.01f,bounds.size.z),motionPhase,0));
                renderer.SetPropertyBlock(block);
            }
        }
        private void OnDestroy()
        {
            foreach(var pair in _originals) if(pair.Key!=null) {pair.Key.sharedMaterials=pair.Value;pair.Key.shadowCastingMode=_shadows[pair.Key];}
            foreach(var material in _owned) if(material!=null) Destroy(material);
        }
    }
}
