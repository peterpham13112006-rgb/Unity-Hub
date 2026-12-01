using UnityEditor;
namespace FloatingIslandDefense.EditorTools
{
    // Legacy entry point is restricted to curated Stage 1.5 preparation.
    // The previous blanket collider/RenderMeshes bake workflow is retired.
    public static class SketchfabIslandBatch
    {
        public static void Run() { SketchfabIslandStage15.Prepare(); }
    }
}
