using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Objects.UObject;
using Newtonsoft.Json;

namespace CUE4Parse.UE4.Objects.NavigationSystem;

public class UNavCollision : Assets.Exports.UObject
{
    public FFormatContainer? CookedFormatData;
    public FPackageIndex? AreaClass; // UNavArea
    public int Version; // the nav collision's own version, Initial when no magic precedes it
    public FGuid Guid; // written zeroed by the engine
    public bool bCooked; // whether cooked data may follow

    public override void Deserialize(FAssetArchive Ar, long validPos)
    {
        base.Deserialize(Ar, validPos);

        var startPos = Ar.Position;
        var myMagic = Ar.Read<uint>();

        if (myMagic != Consts.Magic)
        {
            Version = Consts.Initial;
            Ar.Position = startPos;
        }
        else
        {
            Version = Ar.Read<int>();
        }

        Guid = Ar.Read<FGuid>();
        bCooked = Ar.ReadBoolean();

        var bGatherConvexGeometry = GetOrDefault("bGatherConvexGeometry", true); // the class default is true; a cooked export omits it unless false
        var boxCollision = GetOrDefault<Assets.Objects.FStructFallback[]>("BoxCollision", []);
        var cylinderCollision = GetOrDefault<Assets.Objects.FStructFallback[]>("CylinderCollision", []);
        bool bUseConvexCollisionVer3 = bGatherConvexGeometry || (cylinderCollision.Length == 0 && boxCollision.Length == 0);
        bool bUseConvexCollision = bGatherConvexGeometry || boxCollision.Length > 0 || cylinderCollision.Length > 0;
        bool bProcessCookedData = Version >= Consts.ShapeGeoExport ? bUseConvexCollision : bUseConvexCollisionVer3;

        if (bCooked && bProcessCookedData)
            CookedFormatData = new FFormatContainer(Ar);

        if (Version >= Consts.AreaClass)
            AreaClass = new FPackageIndex(Ar);
    }

    protected internal override void WriteJson(JsonWriter writer, JsonSerializer serializer)
    {
        base.WriteJson(writer, serializer);

        if (CookedFormatData != null)
        {
            writer.WritePropertyName("CookedFormatData");
            serializer.Serialize(writer, CookedFormatData);
        }

        if (AreaClass is { IsNull: false })
        {
            writer.WritePropertyName("AreaClass");
            serializer.Serialize(writer, AreaClass);
        }
    }

    public class Consts
    {
        public const int Initial = 1;
        public const int AreaClass = 2;
        public const int ConvexTransforms = 3;
        public const int ShapeGeoExport = 4;
        public const int Latest = ShapeGeoExport;
        public const uint Magic = 0xA237F237;
    }
}
