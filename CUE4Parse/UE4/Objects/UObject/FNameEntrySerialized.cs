using System.Reflection;
using System.Resources;
using System.Runtime.InteropServices;
using System.Text;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Exceptions;
using CUE4Parse.UE4.Readers;
using CUE4Parse.UE4.Versions;
using Newtonsoft.Json;

namespace CUE4Parse.UE4.Objects.UObject
{
    public readonly struct FNameEntrySerialized
    {
        public readonly string? Name;
        private static Dictionary<string, string>? _pubgNameMap;

        public readonly ushort NonCasePreservingHash;
        public readonly ushort CasePreservingHash;
        public FNameEntrySerialized(FArchive Ar)
        {
            var bHasNameHashes = Ar.Ver >= EUnrealEngineObjectUE4Version.NAME_HASHES_SERIALIZED || Ar.Game is GAME_GearsOfWar4 or GAME_DaysGone;

            if (Ar.Ver >= EUnrealEngineObjectUE3Version.Release64)
            {
                Name = Ar.ReadFString().Trim();
                if (Ar.Game == GAME_AvaGlobal) Ar.Position += (Name.Length ^ 7) & 0xF;
            }
            else
            {
                // todo: add ReadAnsi
            }

            if (Ar.Game == GAME_PlayerUnknownsBattlegrounds)
            {
                if (_pubgNameMap == null)
                {
                    using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("CUE4Parse.Resources.PUBGNameHashMap.json")
                        ?? throw new MissingManifestResourceException("Couldn't find PUBGNameHashMap.json in Embedded Resources");
                    using StreamReader reader = new(stream);
                    _pubgNameMap = JsonConvert.DeserializeObject<Dictionary<string, string>>(reader.ReadToEnd()) ?? [];
                }

                if (Name != null && _pubgNameMap.TryGetValue(Name, out var name)) Name = name;
            }

            if (Ar.Game < GAME_UE4_0)
            {
                _ = (Ar.Ver >= EUnrealEngineObjectUE3Version.Use64BitFlag)
                    ? (EObjectFlags)Ar.Read<long>()
                    : Ar.Read<EObjectFlags>(); // flags
            }
            if (bHasNameHashes)
            {
                NonCasePreservingHash = Ar.Read<ushort>();
                CasePreservingHash = Ar.Read<ushort>();
            }
        }

        public FNameEntrySerialized(string? name)
        {
            Name = name;
        }

        public FNameEntrySerialized(string? name, ulong hash, ulong hashVersion)
        {
            Name = name;
            Hash = hash;
            HashVersion = hashVersion;
        }

        // A name batch's saved lower-case hash of each name, and the batch's hash algorithm (Unreal uses the saved hashes
        // only when it matches its own, FNameHash::AlgorithmId 0xC1640000).
        public readonly ulong Hash;
        public readonly ulong HashVersion;

        public override string ToString() => Name ?? "None";

        public static FNameEntrySerialized[] LoadNameBatch(FArchive nameAr, int nameCount)
        {
            var result = new FNameEntrySerialized[nameCount];
            for (int i = 0; i < nameCount; i++)
            {
                result[i] = LoadNameHeader(nameAr);
            }

            return result;
        }

        public static FNameEntrySerialized[] LoadNameBatch(FArchive Ar)
        {
            var num = Ar.Read<int>();
            if (num == 0) return [];

            var numStringBytes = Ar.Read<uint>();
            var hashVersion = Ar.Read<ulong>();

            var hashes = Ar.ReadArray<ulong>(num);
            var headers = Ar.ReadArray<FSerializedNameHeader>(num);
            var entries = new FNameEntrySerialized[num];
            var stringsStart = Ar.Position;
            for (var i = 0; i < num; i++)
            {
                var header = headers[i];
                var length = (int) header.Length;
                var s = header.IsUtf16 ? new string(Ar.ReadArray<char>(length)) : Encoding.UTF8.GetString(Ar.ReadBytes(length));
                entries[i] = new FNameEntrySerialized(s, hashes[i], hashVersion);
            }
            // The strings fill the block the batch sizes exactly, as Unreal's SaveNameBatch writes it; a difference means
            // a name was misread.
            if (Ar.Position - stringsStart != numStringBytes)
                throw new ParserException(Ar, $"Name batch strings take {Ar.Position - stringsStart} bytes, the batch says {numStringBytes}");

            return entries;
        }

        private static FNameEntrySerialized LoadNameHeader(FArchive Ar)
        {
            var header = Ar.Read<FSerializedNameHeader>();

            var length = (int) header.Length;
            if (header.IsUtf16)
            {
                if (Ar.Position % 2 == 1) Ar.Position++;
                unsafe
                {
                    var utf16Length = length * 2;
                    var nameData = stackalloc byte[utf16Length];
                    Ar.Serialize(nameData, utf16Length);
                    return new FNameEntrySerialized(new string((char*) nameData, 0, length));
                }
            }

            unsafe
            {
                var nameData = stackalloc byte[length];
                Ar.Serialize(nameData, length);
                return new FNameEntrySerialized(new string((sbyte*) nameData, 0, length));
            }
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = Size)]
    public readonly struct FSerializedNameHeader : IEquatable<FSerializedNameHeader>
    {
        public const int Size = 2;

        private readonly byte _data0;
        private readonly byte _data1;

        public bool IsUtf16 => (_data0 & 0x80u) != 0;
        public uint Length => ((_data0 & 0x7Fu) << 8) + _data1;

        public bool Equals(FSerializedNameHeader other)
        {
            return _data0 == other._data0 && _data1 == other._data1;
        }

        public override bool Equals(object? obj)
        {
            return obj is FSerializedNameHeader other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(_data0, _data1);
        }

        public static bool operator ==(FSerializedNameHeader left, FSerializedNameHeader right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(FSerializedNameHeader left, FSerializedNameHeader right)
        {
            return !left.Equals(right);
        }
    }
}
