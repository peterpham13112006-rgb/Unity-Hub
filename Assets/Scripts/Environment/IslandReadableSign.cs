using UnityEngine;
using UnityEngine.Rendering;

// Two static faces; this only maintains a depth-tested font material when Unity rebuilds its font atlas.
[ExecuteAlways,DisallowMultipleComponent,DefaultExecutionOrder(10000)]
public sealed class IslandReadableSign : MonoBehaviour
{
    public TextMesh[] labels;
    public Shader letteringShader;
    Material lettering;
    bool binding;
    void OnEnable(){Font.textureRebuilt+=FontRebuilt;Refresh();}
    void FontRebuilt(Font font){if(labels!=null&&labels.Length>0&&labels[0]!=null&&labels[0].font==font)Refresh();}
    public void Refresh()
    {
        if(binding||labels==null||labels.Length==0||labels[0]==null||labels[0].font==null||letteringShader==null)return;
        binding=true;
        try
        {
            if(lettering==null)lettering=new Material(letteringShader){name="Biển đảo • chữ hai mặt có chiều sâu",hideFlags=HideFlags.HideAndDontSave};
            lettering.mainTexture=labels[0].font.material.mainTexture;
            foreach(var label in labels)if(label!=null){var r=label.GetComponent<MeshRenderer>();r.sharedMaterial=lettering;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;}
        }
        finally{binding=false;}
    }
    void OnDisable(){Font.textureRebuilt-=FontRebuilt;Release();}
    void OnDestroy(){Release();}
    void Release(){if(lettering==null)return;if(Application.isPlaying)Destroy(lettering);else DestroyImmediate(lettering);lettering=null;}
}
