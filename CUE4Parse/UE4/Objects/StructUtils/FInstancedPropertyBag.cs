using CUE4Parse.MappingsProvider;
using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Exceptions;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Objects.UObject;
using CUE4Parse.UE4.Versions;
using Newtonsoft.Json;

namespace CUE4Parse.UE4.Objects.StructUtils;

[JsonConverter(typeof(EnumConverter<EPropertyBagPropertyType>))]
public enum EPropertyBagPropertyType : byte
{
    None,
    Bool,
    Byte,
    Int32,
    Int64,
    Float,
    Double,
    Name,
    String,
    Text,
    Enum,
    Struct,
    Object,
    SoftObject,
    Class,
    SoftClass,
    UInt32,	// Type not fully supported at UI, will work with restrictions to type editing
    UInt64, // Type not fully supported at UI, will work with restrictions to type editing

    Count
};

[JsonConverter(typeof(EnumConverter<EPropertyBagContainerType>))]
public enum EPropertyBagContainerType : byte
{
    None,
    Array,
    Set,
    Count
};

public class FInstancedPropertyBag : IUStruct
{
    public FPropertyBagPropertyDesc[] PropertyDescs = [];
    public int SerialSize;
    public FStructFallback? Value; // the bag's values, read as the bag struct Unreal builds from PropertyDescs

    public FInstancedPropertyBag(FAssetArchive Ar)
    {
        if (this is FInstancedOverridablePropertyBag
            && FOverridablePropertyBagCustomVersion.Get(Ar) < FOverridablePropertyBagCustomVersion.Type.FixSerializer)
        {
            return;
        }

        var Version = EVersion.LatestVersion;
        if (FPropertyBagCustomVersion.Get(Ar) < FPropertyBagCustomVersion.Type.ContainerTypes)
        {
            Version = Ar.Read<EVersion>();
        }

        var bHasData = Ar.ReadBoolean();
        if (!bHasData)
            return;

        PropertyDescs = Ar.ReadArray(() => new FPropertyBagPropertyDesc(Ar));

        if (Version >= EVersion.SerializeStructSize)
            SerialSize = Ar.Read<int>();

        var valueStart = Ar.Position;
        if (Ar.HasUnversionedProperties)
        {
            var properties = new List<FPropertyTag>();
            Assets.Exports.UObject.DeserializePropertiesUnversioned(properties, Ar, BuildBagSchema(Ar, PropertyDescs));
            Value = new FStructFallback(properties);
        }
        else
        {
            Value = new FStructFallback(Ar, (UStruct?) null);
        }

        if (Version >= EVersion.SerializeStructSize && Ar.Position != valueStart + SerialSize)
            throw new ParserException(Ar, $"Property bag values read {Ar.Position - valueStart} of their {SerialSize} bytes");
    }

    // The schema of UPropertyBag::GetOrCreateFromDescs: one property per description, in order, a later one with an
    // earlier one's name and a None-typed one left out, each typed as CreatePropertyFromDesc types it.
    private static Struct BuildBagSchema(FAssetArchive Ar, FPropertyBagPropertyDesc[] descs)
    {
        var properties = new Dictionary<int, PropertyInfo>();
        var names = new HashSet<string>();
        foreach (var desc in descs)
        {
            if (!names.Add(desc.Name.Text) || desc.ValueType == EPropertyBagPropertyType.None)
                continue;
            properties[properties.Count] = new PropertyInfo(0, desc.Name.Text, BagPropertyType(Ar, desc, 0));
        }
        return new Struct(Ar.Owner?.Mappings, "PropertyBag", null, properties, properties.Count);
    }

    private static PropertyType BagPropertyType(FAssetArchive Ar, FPropertyBagPropertyDesc desc, int containerLevel)
    {
        var containers = desc.ContainerTypes.Types ?? [];
        if (containerLevel < containers.Length)
        {
            return containers[containerLevel] switch
            {
                EPropertyBagContainerType.Array => new PropertyType("ArrayProperty", innerType: BagPropertyType(Ar, desc, containerLevel + 1)),
                EPropertyBagContainerType.Set => new PropertyType("SetProperty", innerType: BagPropertyType(Ar, desc, containerLevel + 1)),
                var other => throw new ParserException(Ar, $"Property bag property {desc.Name.Text} has container type {other}")
            };
        }

        var typeObject = desc.ValueTypeObject?.ResolvedObject;
        switch (desc.ValueType)
        {
            case EPropertyBagPropertyType.Bool: return new PropertyType("BoolProperty");
            case EPropertyBagPropertyType.Byte: return new PropertyType("ByteProperty");
            case EPropertyBagPropertyType.Int32: return new PropertyType("IntProperty");
            case EPropertyBagPropertyType.Int64: return new PropertyType("Int64Property");
            case EPropertyBagPropertyType.UInt32: return new PropertyType("UInt32Property");
            case EPropertyBagPropertyType.UInt64: return new PropertyType("UInt64Property");
            case EPropertyBagPropertyType.Float: return new PropertyType("FloatProperty");
            case EPropertyBagPropertyType.Double: return new PropertyType("DoubleProperty");
            case EPropertyBagPropertyType.Name: return new PropertyType("NameProperty");
            case EPropertyBagPropertyType.String: return new PropertyType("StrProperty");
            case EPropertyBagPropertyType.Text: return new PropertyType("TextProperty");
            case EPropertyBagPropertyType.Object: return new PropertyType("ObjectProperty");
            case EPropertyBagPropertyType.SoftObject: return new PropertyType("SoftObjectProperty");
            case EPropertyBagPropertyType.Class: return new PropertyType("ClassProperty");
            case EPropertyBagPropertyType.SoftClass: return new PropertyType("SoftClassProperty");
            case EPropertyBagPropertyType.Enum when typeObject != null:
                // Unreal backs a bag enum with a byte property
                return new PropertyType("EnumProperty", enumName: typeObject.Name.Text) { Enum = typeObject.Object?.Value as UEnum };
            case EPropertyBagPropertyType.Struct when typeObject != null:
                return new PropertyType("StructProperty", structType: typeObject.Name.Text) { Struct = typeObject.Object?.Value as UStruct };
            default:
                throw new ParserException(Ar, $"Property bag property {desc.Name.Text} has type {desc.ValueType} with no type object to read it by");
        }
    }

    public enum EVersion : byte
    {
        InitialVersion = 0,
        SerializeStructSize,
        // -----<new versions can be added above this line>-----
        VersionPlusOne,
        LatestVersion = VersionPlusOne - 1
    };
}

public struct FPropertyBagPropertyDesc
{
    public FPackageIndex ValueTypeObject;
    public FGuid ID;
    public FName Name;
    public EPropertyBagPropertyType ValueType;
    public EPropertyBagContainerType ContainerType;
    public EPropertyFlags PropertyFlags;
    public FPropertyBagContainerTypes ContainerTypes;
    public FPropertyBagPropertyDescMetaData[]? MetaData;
    public FPackageIndex? MetaClass;
    public EPropertyBagPropertyType KeyType;
    public FPackageIndex? KeyTypeObject;

    public FPropertyBagPropertyDesc(FAssetArchive Ar)
    {
        ValueTypeObject = new FPackageIndex(Ar);
        ID = Ar.Read<FGuid>();
        Name = Ar.ReadFName();
        ValueType = Ar.Read<EPropertyBagPropertyType>();

        if (FPropertyBagCustomVersion.Get(Ar) < FPropertyBagCustomVersion.Type.ContainerTypes)
        {
            ContainerType = Ar.Read<EPropertyBagContainerType>();
            if (ContainerType != EPropertyBagContainerType.None)
                ContainerTypes = new FPropertyBagContainerTypes([ContainerType]);
        }
        else
        {
            ContainerTypes = new FPropertyBagContainerTypes(Ar);
        }

        var bHasMetaData = Ar.ReadBoolean();
        if (bHasMetaData)
        {
            MetaData = Ar.ReadArray(() => new FPropertyBagPropertyDescMetaData(Ar));
            if (FPropertyBagCustomVersion.Get(Ar) >= FPropertyBagCustomVersion.Type.MetaClass)
            {
                MetaClass = new FPackageIndex(Ar);
            }
        }

        if (FPropertyBagCustomVersion.Get(Ar) >= FPropertyBagCustomVersion.Type.PropertyFlags)
        {
            PropertyFlags = Ar.Read<EPropertyFlags>();
        }

        if (FPropertyBagCustomVersion.Get(Ar) >= FPropertyBagCustomVersion.Type.KeyTypes)
        {
            KeyType = Ar.Read<EPropertyBagPropertyType>();
            KeyTypeObject = new FPackageIndex(Ar);
        }
    }
}

public struct FPropertyBagPropertyDescMetaData(FAssetArchive Ar)
{
    public FName Key = Ar.ReadFName();
    public string Value = Ar.ReadFString();
}

public struct FPropertyBagContainerTypes
{
    public EPropertyBagContainerType[] Types;

    public FPropertyBagContainerTypes(EPropertyBagContainerType[] types)
    {
        Types = types;
    }

    public FPropertyBagContainerTypes(FAssetArchive Ar)
    {
        Types = Ar.ReadArray(Ar.Read<byte>(), Ar.Read<EPropertyBagContainerType>);
    }
}
