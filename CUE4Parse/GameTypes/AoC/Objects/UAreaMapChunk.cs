using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Readers;
using Newtonsoft.Json;

namespace CUE4Parse.GameTypes.AoC.Objects;

/// <summary>
/// One cube of an AreaMap: a value per cell, run-length encoded in Morton order. As the client's
/// UAreaMapChunk::Serialize reads it (Live 2026-01-28 at 0x145f38cc0): a packed resolution exponent, 8 bytes the client
/// reads and discards, an encoding byte, then the runs. Encoding 3 holds a palette of values and runs of palette
/// indices; encoding 1 holds runs of values; encoding 0, and any other, holds nothing more.
/// </summary>
public class UAreaMapChunk : UObject
{
    public uint ResolutionExponent;
    public byte[] Discarded = [];
    public byte Encoding;
    public long[] Palette = [];
    public FAreaMapChunkRun[] Runs = [];

    /// <summary>Cells along each axis: the chunk holds CellsPerAxis cubed.</summary>
    public long CellsPerAxis => 1L << (int) ResolutionExponent;

    public override void Deserialize(FAssetArchive Ar, long validPos)
    {
        base.Deserialize(Ar, validPos);
        ResolutionExponent = Ar.ReadIntPacked();
        Discarded = Ar.ReadBytes(8);
        Encoding = Ar.Read<byte>();
        switch (Encoding)
        {
            case 1:
                Runs = Ar.ReadArray(() =>
                {
                    var length = Ar.Read<uint>();
                    return new FAreaMapChunkRun(length, Ar.Read<long>());
                });
                break;
            case 3:
                Palette = Ar.ReadArray<long>();
                Runs = Ar.ReadArray(() =>
                {
                    var length = Ar.ReadIntPacked();
                    var index = Ar.Read<byte>();
                    // The client answers 0 for an index past the palette.
                    return new FAreaMapChunkRun(length, index < Palette.Length ? Palette[index] : 0, index);
                });
                break;
        }
    }

    protected internal override void WriteJson(JsonWriter writer, JsonSerializer serializer)
    {
        base.WriteJson(writer, serializer);
        writer.WritePropertyName(nameof(ResolutionExponent));
        writer.WriteValue(ResolutionExponent);
        writer.WritePropertyName(nameof(Encoding));
        writer.WriteValue(Encoding);
        writer.WritePropertyName(nameof(Palette));
        serializer.Serialize(writer, Palette);
        writer.WritePropertyName(nameof(Runs));
        serializer.Serialize(writer, Runs);
    }
}

/// <summary>Length cells in Morton order (x in bit 0, y in bit 1, z in bit 2) holding Value.</summary>
public readonly struct FAreaMapChunkRun(uint length, long value, byte paletteIndex = byte.MaxValue)
{
    public readonly uint Length = length;
    public readonly long Value = value;
    public readonly byte PaletteIndex = paletteIndex;
}
