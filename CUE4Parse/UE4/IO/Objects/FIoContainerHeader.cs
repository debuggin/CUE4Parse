using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CUE4Parse.UE4.Exceptions;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Objects.UObject;
using CUE4Parse.UE4.Readers;
using CUE4Parse.UE4.Versions;

namespace CUE4Parse.UE4.IO.Objects
{
    [StructLayout(LayoutKind.Sequential)]
    public readonly struct FIoContainerHeaderLocalizedPackage
    {
        public readonly FPackageId SourcePackageId;
        public readonly FMappedName SourcePackageName;
    }

    [StructLayout(LayoutKind.Sequential)]
    public readonly struct FIoContainerHeaderPackageRedirect
    {
        public readonly FPackageId SourcePackageId;
        public readonly FPackageId TargetPackageId;
        public readonly FMappedName SourcePackageName;
    }

    public readonly struct FIoContainerHeaderSoftPackageReferences
    {
        public readonly FPackageId[] PackageIds;
        public readonly byte[] PackageIndices;
        public readonly bool bContainsSoftPackageReferences;

        public FIoContainerHeaderSoftPackageReferences(FArchive Ar)
        {
            bContainsSoftPackageReferences = Ar.ReadBoolean();
            if (bContainsSoftPackageReferences)
            {
                PackageIds = Ar.ReadArray<FPackageId>();
                PackageIndices = Ar.ReadArray<byte>();
            }
            else
            {
                PackageIds = [];
                PackageIndices = [];
            }
        }
    }

    public enum EIoContainerHeaderVersion // : uint
    {
        EarlyAccess = -2, // UE5 Early Access Zen container header
        BeforeVersionWasAdded = -1, // Custom constant to indicate pre-UE5 data
        Initial = 0,
        LocalizedPackages = 1,
        OptionalSegmentPackages = 2,
        NoExportInfo = 3,
        SoftPackageReferences = 4,
        SoftPackageReferencesOffset  = 5,

        LatestPlusOne,
        Latest = LatestPlusOne - 1
    }

    public class FIoContainerHeader
    {
        private const int Signature = 0x496f436e;
        public readonly EIoContainerHeaderVersion Version;
        public readonly FIoContainerId ContainerId;
        public readonly uint PackageCount; // the container's own package count, written before OptionalSegmentPackages

        public FPackageId[] PackageIds;
        public FFilePackageStoreEntry[] StoreEntries;
        public FFilePackageStoreEntry[] OptionalSegmentStoreEntries;
        public FPackageId[] OptionalSegmentPackageIds;

        public FNameEntrySerialized[]? ContainerNameMap; // RedirectsNameMap
        public FIoContainerHeaderLocalizedPackage[]? LocalizedPackages;
        public FIoContainerHeaderPackageRedirect[] PackageRedirects;
        public FIoContainerHeaderSerialInfo SoftPackageReferencesSerialInfo;
        public FIoContainerHeaderSoftPackageReferences SoftPackageReferences;

        public FIoContainerHeader(FArchive Ar)
        {
            Version = Ar.Game >= GAME_UE5_0 ? Ar.Game is GAME_UE5_EA_Legacy or GAME_TheMatrixAwakens ? EIoContainerHeaderVersion.EarlyAccess : EIoContainerHeaderVersion.Initial : EIoContainerHeaderVersion.BeforeVersionWasAdded;
            if (Version == EIoContainerHeaderVersion.Initial)
            {
                var signature = Ar.Read<uint>();
                if (signature != Signature)
                {
                    throw new ParserException(Ar, $"Invalid container header signature: 0x{signature:X8} != 0x{Signature:X8}");
                }

                Version = Ar.Read<EIoContainerHeaderVersion>();
            }

            ContainerId = Ar.Read<FIoContainerId>();
            PackageCount = Version < EIoContainerHeaderVersion.OptionalSegmentPackages ? Ar.Read<uint>() : 0;
            if (Version == EIoContainerHeaderVersion.BeforeVersionWasAdded)
            {
                var namesSize = Ar.Read<int>();
                var namesPos = Ar.Position;
                var nameHashesSize = Ar.Read<int>();
                var continuePos = Ar.Position + nameHashesSize;
                if (namesSize > 0 && nameHashesSize > 0)
                {
                    Ar.Position = namesPos;
                    ContainerNameMap = FNameEntrySerialized.LoadNameBatch(Ar, nameHashesSize / sizeof(ulong) - 1);
                }
                Ar.Position = continuePos;
            }

            ReadPackageIdsAndEntries(Ar, out PackageIds, out StoreEntries);

            if (Version >= EIoContainerHeaderVersion.OptionalSegmentPackages)
            {
                ReadPackageIdsAndEntries(Ar, out OptionalSegmentPackageIds, out OptionalSegmentStoreEntries);
            }
            if (Version >= EIoContainerHeaderVersion.Initial)
            {
                ContainerNameMap = FNameEntrySerialized.LoadNameBatch(Ar);
            }
            if (Version >= EIoContainerHeaderVersion.LocalizedPackages)
            {
                LocalizedPackages = Ar.ReadArray<FIoContainerHeaderLocalizedPackage>();
            }
            PackageRedirects = Ar.ReadArray<FIoContainerHeaderPackageRedirect>();
            if (Version == EIoContainerHeaderVersion.SoftPackageReferences)
            {
                SoftPackageReferences = new FIoContainerHeaderSoftPackageReferences(Ar);
            }
            else if (Version >= EIoContainerHeaderVersion.SoftPackageReferencesOffset)
            {
                SoftPackageReferencesSerialInfo = new FIoContainerHeaderSerialInfo(Ar);
            }
        }

        private void ReadPackageIdsAndEntries(FArchive Ar, out FPackageId[] packageIds, out FFilePackageStoreEntry[] storeEntries)
        {
            packageIds = Ar.ReadArray<FPackageId>();
            var storeEntriesSize = Ar.Read<int>();
            var storeEntriesEnd = Ar.Position + storeEntriesSize;
            storeEntries = Ar.ReadArray(packageIds.Length, () => new FFilePackageStoreEntry(Ar, Version));
            // The entries are followed by their array views' data and nothing else, as Unreal's container writer lays
            // them out; the views read it all, so the entries and that data fill the block exactly.
            if (Version >= EIoContainerHeaderVersion.Initial)
            {
                long viewBytes = 0;
                foreach (var entry in storeEntries)
                    viewBytes += entry.ImportedPackages.Length * Unsafe.SizeOf<FPackageId>() + entry.ShaderMapHashes.Length * FSHAHash.SIZE;
                if (Ar.Position + viewBytes != storeEntriesEnd)
                    throw new ParserException(Ar, $"Package store entries and their arrays take {Ar.Position + viewBytes - (storeEntriesEnd - storeEntriesSize)} bytes, the header says {storeEntriesSize}");
            }
            Ar.Position = storeEntriesEnd;
        }
    }
}
