using Microsoft.Extensions.Options;
using SmartParking.FacilityService.Application.Availability;
using SmartParking.FacilityService.Infrastructure.Availability;

namespace SmartParking.FacilityService.Tests;

public sealed class ModelMappingIdentityResolverTests
{
    private static readonly Guid ConfigVersion = Guid.Parse("66666666-6666-4666-8666-666666666666");
    private static readonly Guid Slot1 = Guid.Parse("44444444-4444-4444-8444-444444444444");
    private static readonly Guid Slot2 = Guid.Parse("55555555-5555-4555-8555-555555555555");

    [Fact]
    public void ReplacingGlbBytesUnderSameFileName_ChangesModelAssetRevisionImmediately()
    {
        var tempDir = Directory.CreateTempSubdirectory("sp-407a3-");
        try
        {
            var glbPath = Path.Combine(tempDir.FullName, "outdoor_parking_lot.glb");
            File.WriteAllBytes(glbPath, [1, 2, 3, 4, 5]);

            var resolver = CreateFileSystemResolver(tempDir.FullName);
            var input = new ModelMappingIdentityInput(
                "outdoor_parking_lot.glb",
                ConfigVersion,
                [new RegisteredSlotMappingEntry(Slot1, "CarParkingSpace_001", "CarParkingSpace_001")]);

            var first = resolver.Resolve(input);
            Assert.NotNull(first);
            Assert.True(first.ModelAssetRevision.Length <= ModelMappingIdentityResolver.MaxRevisionLength);
            Assert.True(first.RegisteredMappingRevision.Length <= ModelMappingIdentityResolver.MaxRevisionLength);

            File.WriteAllBytes(glbPath, [1, 2, 3, 4, 6]);
            var second = resolver.Resolve(input);

            Assert.NotNull(second);
            Assert.NotEqual(first.ModelAssetRevision, second.ModelAssetRevision);
            Assert.Equal(first.RegisteredMappingRevision, second.RegisteredMappingRevision);
        }
        finally
        {
            tempDir.Delete(recursive: true);
        }
    }

    [Fact]
    public void ChangingSlotCodeMeshBindingOrConfigurationVersion_ChangesRegisteredMappingRevisionImmediately()
    {
        var tempDir = Directory.CreateTempSubdirectory("sp-407a3-map-");
        try
        {
            File.WriteAllBytes(Path.Combine(tempDir.FullName, "indoor_parking_lot.glb"), [10, 20, 30]);
            var resolver = CreateFileSystemResolver(tempDir.FullName);

            var baseline = resolver.Resolve(new ModelMappingIdentityInput(
                "indoor_parking_lot.glb",
                ConfigVersion,
                [
                    new RegisteredSlotMappingEntry(Slot1, "CarParkingSpace_001", "Mesh_A"),
                    new RegisteredSlotMappingEntry(Slot2, "CarParkingSpace_002", "Mesh_B")
                ]));
            Assert.NotNull(baseline);

            var reordered = resolver.Resolve(new ModelMappingIdentityInput(
                "indoor_parking_lot.glb",
                ConfigVersion,
                [
                    new RegisteredSlotMappingEntry(Slot2, "CarParkingSpace_002", "Mesh_B"),
                    new RegisteredSlotMappingEntry(Slot1, "CarParkingSpace_001", "Mesh_A")
                ]));
            Assert.NotNull(reordered);
            Assert.Equal(baseline.RegisteredMappingRevision, reordered.RegisteredMappingRevision);

            var changedMesh = resolver.Resolve(new ModelMappingIdentityInput(
                "indoor_parking_lot.glb",
                ConfigVersion,
                [
                    new RegisteredSlotMappingEntry(Slot1, "CarParkingSpace_001", "Mesh_A_V2"),
                    new RegisteredSlotMappingEntry(Slot2, "CarParkingSpace_002", "Mesh_B")
                ]));
            Assert.NotNull(changedMesh);
            Assert.NotEqual(baseline.RegisteredMappingRevision, changedMesh.RegisteredMappingRevision);

            var changedCode = resolver.Resolve(new ModelMappingIdentityInput(
                "indoor_parking_lot.glb",
                ConfigVersion,
                [
                    new RegisteredSlotMappingEntry(Slot1, "CarParkingSpace_009", "Mesh_A"),
                    new RegisteredSlotMappingEntry(Slot2, "CarParkingSpace_002", "Mesh_B")
                ]));
            Assert.NotNull(changedCode);
            Assert.NotEqual(baseline.RegisteredMappingRevision, changedCode.RegisteredMappingRevision);

            var rotatedConfig = resolver.Resolve(new ModelMappingIdentityInput(
                "indoor_parking_lot.glb",
                Guid.Parse("77777777-7777-4777-8777-777777777777"),
                [
                    new RegisteredSlotMappingEntry(Slot1, "CarParkingSpace_001", "Mesh_A"),
                    new RegisteredSlotMappingEntry(Slot2, "CarParkingSpace_002", "Mesh_B")
                ]));
            Assert.NotNull(rotatedConfig);
            Assert.NotEqual(baseline.RegisteredMappingRevision, rotatedConfig.RegisteredMappingRevision);
        }
        finally
        {
            tempDir.Delete(recursive: true);
        }
    }

    [Fact]
    public void LegacyOutdoorAlias_MapsToCanonicalModelAndTraversalOrUnresolvedFailsClosed()
    {
        var tempDir = Directory.CreateTempSubdirectory("sp-407a3-alias-");
        try
        {
            File.WriteAllBytes(Path.Combine(tempDir.FullName, "outdoor_parking_lot.glb"), [42, 43]);
            var resolver = CreateFileSystemResolver(tempDir.FullName);

            var canonical = resolver.Resolve(new ModelMappingIdentityInput(
                "outdoor_parking_lot.glb",
                ConfigVersion,
                [new RegisteredSlotMappingEntry(Slot1, "A-01", null)]));
            var alias = resolver.Resolve(new ModelMappingIdentityInput(
                "outdoor_parking_lot_.glb",
                ConfigVersion,
                [new RegisteredSlotMappingEntry(Slot1, "A-01", null)]));

            Assert.NotNull(canonical);
            Assert.NotNull(alias);
            Assert.Equal(canonical.ModelAssetRevision, alias.ModelAssetRevision);

            Assert.Null(resolver.Resolve(new ModelMappingIdentityInput(
                "../outdoor_parking_lot.glb",
                ConfigVersion,
                [new RegisteredSlotMappingEntry(Slot1, "A-01", null)])));
            Assert.Null(resolver.Resolve(new ModelMappingIdentityInput(
                "missing.glb",
                ConfigVersion,
                [new RegisteredSlotMappingEntry(Slot1, "A-01", null)])));
            Assert.Null(resolver.Resolve(new ModelMappingIdentityInput(
                "outdoor_parking_lot.glb",
                null,
                [new RegisteredSlotMappingEntry(Slot1, "A-01", null)])));
        }
        finally
        {
            tempDir.Delete(recursive: true);
        }
    }

    private static ModelMappingIdentityResolver CreateFileSystemResolver(string rootPath)
    {
        var options = Options.Create(new FacilityResourceAvailabilityOptions
        {
            ModelAssetRootPath = rootPath
        });
        return new ModelMappingIdentityResolver(new FileSystemModelAssetContentSource(options));
    }
}
