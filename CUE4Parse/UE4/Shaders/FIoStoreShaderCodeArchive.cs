using System;
using System.Runtime.InteropServices;
using CUE4Parse.Compression;
using CUE4Parse.UE4.Exceptions;
using CUE4Parse.UE4.IO.Objects;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Readers;
using Newtonsoft.Json;

namespace CUE4Parse.UE4.Shaders;

[JsonConverter(typeof(FIoStoreShaderCodeArchiveConverter))]
public class FIoStoreShaderCodeArchive : FRHIShaderLibrary
{
    /** Hashes of all shadermaps in the library */
    public readonly FSHAHash[] ShaderMapHashes;
    /** Output hashes of all shaders in the library */
    public readonly FSHAHash[] ShaderHashes;
    /** Chunk Ids (essentially hashes) of the shader groups - needed to be serialized as they are used for preloading. */
    public readonly FIoChunkId[] ShaderGroupIoHashes;
    /** An array of a shadermap descriptors. Each shadermap can reference an arbitrary number of shaders */
    public readonly FIoStoreShaderMapEntry[] ShaderMapEntries;
    /** An array of all shaders descriptors, deduplicated */
    public readonly FIoStoreShaderCodeEntry[] ShaderEntries;
    /** An array of shader group descriptors */
    public readonly FIoStoreShaderGroupEntry[] ShaderGroupEntries;
    /** Flat array of shaders referenced by all shadermaps. Each shadermap has a range in this array, beginning of which is
      * stored as ShaderIndicesOffset in the shadermap's descriptor (FIoStoreShaderMapEntry).
      * This is also used by the shader groups. */
    public readonly uint[] ShaderIndices;

    public FIoStoreShaderCodeArchive(FArchive Ar)
    {
        ShaderMapHashes = Ar.Game >= GAME_UE5_8 ? Ar.ReadArray(() => new FSHAHash(Ar, 8)) : Ar.ReadArray(() => new FSHAHash(Ar));
        ShaderHashes = Ar.Game >= GAME_UE5_8 ? Ar.ReadArray(() => new FSHAHash(Ar, 8)) : Ar.ReadArray(() => new FSHAHash(Ar));
        ShaderGroupIoHashes = Ar.ReadArray<FIoChunkId>();
        ShaderMapEntries = Ar.ReadArray<FIoStoreShaderMapEntry>();
        ShaderEntries = Ar.ReadArray<FIoStoreShaderCodeEntry>();
        ShaderGroupEntries = Ar.ReadArray<FIoStoreShaderGroupEntry>();
        ShaderIndices = Ar.ReadArray<uint>();
    }

    /** A shader group's chunk holds its shaders back to back, compressed as one block with the library's shader
      * compression format (Oodle unless the project changed it), or stored as is when compressing saved nothing. */
    public byte[] DecompressShaderGroup(int groupIndex, byte[] groupChunk, CompressionMethod method = CompressionMethod.Oodle)
    {
        var group = ShaderGroupEntries[groupIndex];
        if (groupChunk.Length == group.UncompressedSize)
            return groupChunk;
        if (groupChunk.Length != group.CompressedSize)
            throw new ParserException($"Shader group {groupIndex} chunk is {groupChunk.Length} bytes, expected {group.CompressedSize} compressed or {group.UncompressedSize} uncompressed");
        return Compression.Compression.Decompress(groupChunk, (int) group.UncompressedSize, method);
    }

    /** One shader's code in its decompressed group: from its offset to the next offset of a shader in the same group,
      * or to the group's end. */
    public ArraySegment<byte> GetShaderCode(int shaderIndex, byte[] uncompressedGroup)
    {
        var entry = ShaderEntries[shaderIndex];
        var group = ShaderGroupEntries[entry.ShaderGroupIndex];
        var start = entry.UncompressedOffsetInGroup;
        var end = group.UncompressedSize;
        for (var i = 0u; i < group.NumShaders; i++)
        {
            var offset = ShaderEntries[ShaderIndices[group.ShaderIndicesOffset + i]].UncompressedOffsetInGroup;
            if (offset > start && offset < end)
                end = offset;
        }
        if (end > uncompressedGroup.Length)
            throw new ParserException($"Shader {shaderIndex} ends at {end}, past its group's {uncompressedGroup.Length} bytes");
        return new ArraySegment<byte>(uncompressedGroup, (int) start, (int) (end - start));
    }
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly struct FIoStoreShaderMapEntry
{
    public readonly uint ShaderIndicesOffset;
    public readonly uint NumShaders;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly struct FIoStoreShaderCodeEntry
{
    public EShaderFrequency Frequency => (EShaderFrequency) (Packed & 0xF);
    public uint ShaderGroupIndex => (uint)((Packed >> 4) & 0x3FFFFFFF);
    public uint UncompressedOffsetInGroup => (uint)(Packed >> 34);

    private readonly long Packed;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly struct FIoStoreShaderGroupEntry
{
    public readonly uint ShaderIndicesOffset;
    public readonly uint NumShaders;
    public readonly uint UncompressedSize;
    public readonly uint CompressedSize;
}
