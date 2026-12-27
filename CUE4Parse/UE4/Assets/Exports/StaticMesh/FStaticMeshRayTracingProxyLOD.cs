using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Objects.Meshes;
using CUE4Parse.UE4.Versions;

namespace CUE4Parse.UE4.Assets.Exports.StaticMesh;

public class FStaticMeshRayTracingProxyLOD
{
    public bool bBuffersInlined = false;

    public bool bOwnsBuffers;
    public bool bOwnsRayTracingGeometry;

    public FStaticMeshSection[] Sections;
    public FPositionVertexBuffer PositionVertexBuffer;
    public FStaticMeshVertexBuffer VertexBuffer;
    public FColorVertexBuffer ColorVertexBuffer;
    public FRawStaticIndexBuffer IndexBuffer;

    public FByteBulkData StreamableData;

    public uint[]? BuffersMetaData; // the streamed buffers' metadata, eleven words
    public uint OfflineBVHOffset;
    public uint OfflineBVHSize;
    public int[]? RawDataHeader; // the ray tracing geometry's header, six words

    public FStaticMeshRayTracingProxyLOD(FAssetArchive Ar)
    {
        bOwnsBuffers = Ar.ReadBoolean();

        if (bOwnsBuffers)
        {
            Sections = Ar.ReadArray(() => new FStaticMeshSection(Ar));
        }

        bOwnsRayTracingGeometry = Ar.ReadBoolean();

        if (Ar.Game >= GAME_UE5_6)
            bBuffersInlined = Ar.ReadBoolean(); // always false ???

        if (bBuffersInlined)
        {
            SerializeBuffers(Ar);
        }
        else
        {
            StreamableData = new FByteBulkData(Ar);
        }

        if (Ar.Game >= GAME_UE5_6)
            SerializeMetaData(Ar);
    }

    private void SerializeBuffers(FAssetArchive Ar)
    {
        if (bOwnsBuffers)
        {
            PositionVertexBuffer = new FPositionVertexBuffer(Ar);
            VertexBuffer = new FStaticMeshVertexBuffer(Ar);
            ColorVertexBuffer = new FColorVertexBuffer(Ar);
            IndexBuffer = new FRawStaticIndexBuffer(Ar);
        }

        // In UE 5.6 this was moved into its own function "SerializeRayTracingGeometry"
        if (bOwnsRayTracingGeometry)
            Ar.SkipBulkArrayData();
    }

    private void SerializeMetaData(FAssetArchive Ar)
    {
        if (bOwnsBuffers)
        {
            // BuffersSize, PositionVertexBuffer 2, StaticMeshVertexBuffer 4, ColorVertexBuffer 2, IndexBuffer 2
            BuffersMetaData = Ar.ReadArray<uint>(11);
        }

        if (bOwnsRayTracingGeometry)
        {
            OfflineBVHOffset = Ar.Read<uint>();
            OfflineBVHSize = Ar.Read<uint>();
            RawDataHeader = Ar.ReadArray<int>(6);
        }
    }
}
