using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Versions;

namespace CUE4Parse.UE4.Assets.Exports.Niagara;

public class UNiagaraDataInterface : UObject;

public class UNiagaraDataInterfaceTexture : UNiagaraDataInterface
{
    public byte[] StreamData = [];

    public override void Deserialize(FAssetArchive Ar, long validPos)
    {
        base.Deserialize(Ar, validPos);
        if (FNiagaraCustomVersion.Get(Ar) >= FNiagaraCustomVersion.Type.TextureDataInterfaceUsesCustomSerialize)
            StreamData = Ar.ReadArray<byte>();
    }
}

// Serialized as the texture data interface is: its properties, then the stream data from the same Niagara version.
public class UNiagaraDataInterfaceVirtualTexture : UNiagaraDataInterface
{
    public byte[] StreamData = [];

    public override void Deserialize(FAssetArchive Ar, long validPos)
    {
        base.Deserialize(Ar, validPos);
        if (FNiagaraCustomVersion.Get(Ar) >= FNiagaraCustomVersion.Type.TextureDataInterfaceUsesCustomSerialize)
            StreamData = Ar.ReadArray<byte>();
    }
}
