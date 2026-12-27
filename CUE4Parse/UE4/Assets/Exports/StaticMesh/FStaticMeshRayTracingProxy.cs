using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Objects.Engine;

namespace CUE4Parse.UE4.Assets.Exports.StaticMesh;

public class FStaticMeshRayTracingProxy
{
    public FStaticMeshRayTracingProxyLOD[] LODs;
    public FStripDataFlags StripFlags;
    public bool bUsingRenderingLODs; // whether the proxy uses the mesh's own rendering LODs

    public FStaticMeshRayTracingProxy(FAssetArchive Ar)
    {
        StripFlags = new FStripDataFlags(Ar);

        bUsingRenderingLODs = Ar.ReadBoolean();

        if (!StripFlags.IsAudioVisualDataStripped())
        {
            LODs = Ar.ReadArray(() => new FStaticMeshRayTracingProxyLOD(Ar));
        }
    }
}