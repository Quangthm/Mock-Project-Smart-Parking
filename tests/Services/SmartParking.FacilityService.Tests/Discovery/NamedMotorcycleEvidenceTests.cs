using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using SmartParking.FacilityService.Application.Discovery;
using SmartParking.FacilityService.Application.Reservations;
using SmartParking.FacilityService.Domain;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.FacilityService.Tests.Discovery;

/// <summary>
/// Pure Phase A unit tests for SPARK-408 (M01-M03) using isolated in-memory fixtures.
/// Never touches DEMO-HQ seed, ReservationSlotReader CAR-only behavior, or pre-sync 407-A2 files.
/// </summary>
public sealed class NamedMotorcycleEvidenceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 8, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions WireJson = new(JsonSerializerDefaults.Web);

    [Fact]
    public void Fixture1_NamedExhaustiveMotorcycleSite_ReturnsRegisteredIds_PositiveCompleteness_AndIndependentEligibilityAndBackup()
    {
        var (site, eligibleId, occupiedId, restrictedId, fixedBackupId, unknownBackupId, unknownRestrictionId, deletedId) =
            NamedMotorcycleEvidenceFixtures.CreateNamedExhaustiveMotorcycleSite();

        var evidence = NamedMotorcycleEvidenceEvaluator.Evaluate(site, "MOTORCYCLE");

        Assert.True(evidence.RegisteredMembershipComplete);
        Assert.Equal(6, evidence.Slots.Count);
        Assert.DoesNotContain(evidence.Slots, s => s.SlotId == deletedId);

        var eligible = Assert.Single(evidence.Slots, s => s.SlotId == eligibleId);
        Assert.Equal((true, false), (eligible.Eligible, eligible.FixedBackup));

        // Physical OCCUPIED must not collapse structural eligibility to false.
        var occupied = Assert.Single(evidence.Slots, s => s.SlotId == occupiedId);
        Assert.Equal((true, false), (occupied.Eligible, occupied.FixedBackup));

        // Restricted and fixedBackup bays remain in Slots with independent flags.
        var restricted = Assert.Single(evidence.Slots, s => s.SlotId == restrictedId);
        Assert.Equal((false, false), (restricted.Eligible, restricted.FixedBackup));

        var backup = Assert.Single(evidence.Slots, s => s.SlotId == fixedBackupId);
        Assert.Equal((true, true), (backup.Eligible, backup.FixedBackup));

        var unknownBackup = Assert.Single(evidence.Slots, s => s.SlotId == unknownBackupId);
        Assert.Equal((true, (bool?)null), (unknownBackup.Eligible, unknownBackup.FixedBackup));

        var unknownRestriction = Assert.Single(evidence.Slots, s => s.SlotId == unknownRestrictionId);
        Assert.Equal(((bool?)null, false), (unknownRestriction.Eligible, unknownRestriction.FixedBackup));

        // Wire check (M01 + F-R01): reuse registeredMembershipComplete, no speculative stock/certificate fields.
        var json = JsonSerializer.Serialize(evidence, WireJson);
        using var doc = JsonDocument.Parse(json);
        Assert.True(doc.RootElement.TryGetProperty("registeredMembershipComplete", out var completeProp) && completeProp.GetBoolean());
        foreach (var forbiddenSiteKey in new[] { "stockRepresentation", "stockMembershipComplete", "stockEvidenceRevision" })
            Assert.False(doc.RootElement.TryGetProperty(forbiddenSiteKey, out _), $"Unexpected wire field '{forbiddenSiteKey}'.");

        foreach (var slotElement in doc.RootElement.GetProperty("slots").EnumerateArray())
        {
            Assert.True(slotElement.TryGetProperty("eligible", out _));
            Assert.True(slotElement.TryGetProperty("fixedBackup", out _));
            foreach (var forbiddenSlotKey in new[] { "eligibilityValidFrom", "eligibilityValidUntil", "physicalState", "slotUpdatedAt" })
                Assert.False(slotElement.TryGetProperty(forbiddenSlotKey, out _), $"Unexpected slot field '{forbiddenSlotKey}'.");
        }

        // Full site with 2 unknown slots yields LowerBound AtLeast(2) and W = Inapplicable (M03).
        var fullResources = NamedMotorcycleEvidenceEvaluator.ToNamedCapacityResources(evidence, "MOTORCYCLE");
        var fullCurrent = ReservationAvailability.Calculate(
            new(AvailabilityEvaluationPurpose.Current, "MOTORCYCLE", Now, Now, TimeSpan.Zero),
            fullResources, [], [], [], null,
            NamedMotorcycleEvidenceEvaluator.ToCoverage(evidence), default);
        Assert.Equal((AvailabilityQuality.LowerBound, 2), (fullCurrent.G.Quality, fullCurrent.G.Minimum));
        Assert.Equal(AvailabilityQuality.Inapplicable, fullCurrent.W.Quality);

        // Known exhaustive subset yields Exact(2) in Current and Interval modes.
        var knownSubset = evidence with
        {
            Slots = evidence.Slots.Where(s => s.SlotId != unknownBackupId && s.SlotId != unknownRestrictionId).ToArray()
        };
        var knownResources = NamedMotorcycleEvidenceEvaluator.ToNamedCapacityResources(knownSubset, "MOTORCYCLE");
        var stay = new ReservationInterval(Now.AddHours(1), Now.AddHours(2));
        var intervalCalc = ReservationAvailability.Calculate(
            new(AvailabilityEvaluationPurpose.Interval, "MOTORCYCLE", Now, stay.Start, TimeSpan.Zero, stay, stay, true),
            knownResources, [], [], [], null,
            NamedMotorcycleEvidenceEvaluator.ToCoverage(knownSubset), default);
        Assert.Equal(2, intervalCalc.GenerallyAvailableCount);
        Assert.Equal(2, intervalCalc.BookableCount);
        Assert.Equal(AvailabilityQuality.Inapplicable, intervalCalc.W.Quality);
    }

    [Fact]
    public void Fixture2_CertifiedCarOnlySite_ReturnsCompleteEmptyForMotorcycle_WhileUncertifiedEmptyStaysIncomplete()
    {
        var certified = NamedMotorcycleEvidenceFixtures.CreateCertifiedCarOnlySite(ownerCertifiedNoMotorcyclePool: true);
        var certifiedMoto = NamedMotorcycleEvidenceEvaluator.Evaluate(certified, "MOTORCYCLE");

        Assert.True(certifiedMoto.RegisteredMembershipComplete);
        Assert.Empty(certifiedMoto.Slots);

        var certifiedCalc = ReservationAvailability.Calculate(
            new(AvailabilityEvaluationPurpose.Current, "MOTORCYCLE", Now, Now, TimeSpan.Zero),
            NamedMotorcycleEvidenceEvaluator.ToNamedCapacityResources(certifiedMoto, "MOTORCYCLE"),
            [], [], [], null,
            NamedMotorcycleEvidenceEvaluator.ToCoverage(certifiedMoto), default);
        Assert.Equal((AvailabilityQuality.Exact, 0), (certifiedCalc.G.Quality, certifiedCalc.G.Exact));

        var uncertified = NamedMotorcycleEvidenceFixtures.CreateCertifiedCarOnlySite(ownerCertifiedNoMotorcyclePool: false);
        var uncertifiedMoto = NamedMotorcycleEvidenceEvaluator.Evaluate(uncertified, "MOTORCYCLE");

        Assert.False(uncertifiedMoto.RegisteredMembershipComplete);
        Assert.Empty(uncertifiedMoto.Slots);

        var uncertifiedCalc = ReservationAvailability.Calculate(
            new(AvailabilityEvaluationPurpose.Current, "MOTORCYCLE", Now, Now, TimeSpan.Zero),
            NamedMotorcycleEvidenceEvaluator.ToNamedCapacityResources(uncertifiedMoto, "MOTORCYCLE"),
            [], [], [], null,
            NamedMotorcycleEvidenceEvaluator.ToCoverage(uncertifiedMoto), default);
        Assert.Equal(AvailabilityQuality.Unknown, uncertifiedCalc.G.Quality);
        Assert.Null(uncertifiedCalc.G.Exact);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Fixture3_PooledOnlyDemoHqEquivalentSite_ReturnsIncompleteUnknown_NeverExactZeroOrFakeIds(
        bool ownerAttemptedCertification)
    {
        var demoEquivalent = NamedMotorcycleEvidenceFixtures.CreatePooledOnlyDemoHqEquivalentSite(ownerAttemptedCertification);

        var motoEvidence = NamedMotorcycleEvidenceEvaluator.Evaluate(demoEquivalent, "MOTORCYCLE");
        Assert.False(motoEvidence.RegisteredMembershipComplete);
        Assert.Empty(motoEvidence.Slots);

        var motoCalc = ReservationAvailability.Calculate(
            new(AvailabilityEvaluationPurpose.Current, "MOTORCYCLE", Now, Now, TimeSpan.Zero),
            NamedMotorcycleEvidenceEvaluator.ToNamedCapacityResources(motoEvidence, "MOTORCYCLE"),
            [], [], [], null,
            NamedMotorcycleEvidenceEvaluator.ToCoverage(motoEvidence), default);
        Assert.Equal(AvailabilityQuality.Unknown, motoCalc.G.Quality);
        Assert.Null(motoCalc.G.Exact);

        var carEvidence = NamedMotorcycleEvidenceEvaluator.Evaluate(demoEquivalent, "CAR");
        Assert.True(carEvidence.RegisteredMembershipComplete);
        Assert.Equal(48, carEvidence.Slots.Count);
    }

    [Fact]
    public void Fixture4_DisjointCarAndMotorcycleSite_DoesNotCrossSubstituteBetweenCategories()
    {
        var (baseline, carIds, motoIds) = NamedMotorcycleEvidenceFixtures.CreateDisjointCarAndMotorcycleSite();
        var (carChanged, _, _) = NamedMotorcycleEvidenceFixtures.CreateDisjointCarAndMotorcycleSite(
            restrictFirstCarSlot: true,
            markSecondCarSlotBackup: true);

        var baseCar = NamedMotorcycleEvidenceEvaluator.Evaluate(baseline, "CAR");
        var baseMoto = NamedMotorcycleEvidenceEvaluator.Evaluate(baseline, "MOTORCYCLE");
        var changedCar = NamedMotorcycleEvidenceEvaluator.Evaluate(carChanged, "CAR");
        var changedMoto = NamedMotorcycleEvidenceEvaluator.Evaluate(carChanged, "MOTORCYCLE");

        Assert.Equal(carIds.Order(), baseCar.Slots.Select(s => s.SlotId).Order());
        Assert.Equal(motoIds.Order(), baseMoto.Slots.Select(s => s.SlotId).Order());
        Assert.Empty(baseCar.Slots.Select(s => s.SlotId).Intersect(baseMoto.Slots.Select(s => s.SlotId)));

        var carBeforeCalc = ReservationAvailability.Calculate(
            new(AvailabilityEvaluationPurpose.Current, "CAR", Now, Now, TimeSpan.Zero),
            NamedMotorcycleEvidenceEvaluator.ToNamedCapacityResources(baseCar, "CAR"),
            [], [], [], null,
            NamedMotorcycleEvidenceEvaluator.ToCoverage(baseCar), default);
        var carAfterCalc = ReservationAvailability.Calculate(
            new(AvailabilityEvaluationPurpose.Current, "CAR", Now, Now, TimeSpan.Zero),
            NamedMotorcycleEvidenceEvaluator.ToNamedCapacityResources(changedCar, "CAR"),
            [], [], [], null,
            NamedMotorcycleEvidenceEvaluator.ToCoverage(changedCar), default);
        var motoAfterCalc = ReservationAvailability.Calculate(
            new(AvailabilityEvaluationPurpose.Current, "MOTORCYCLE", Now, Now, TimeSpan.Zero),
            NamedMotorcycleEvidenceEvaluator.ToNamedCapacityResources(changedMoto, "MOTORCYCLE"),
            [], [], [], null,
            NamedMotorcycleEvidenceEvaluator.ToCoverage(changedMoto), default);

        Assert.Equal(3, carBeforeCalc.GenerallyAvailableCount);
        Assert.Equal(1, carAfterCalc.GenerallyAvailableCount);
        Assert.Equal(2, motoAfterCalc.GenerallyAvailableCount);
        Assert.All(changedMoto.Slots, s => Assert.Equal((true, false), (s.Eligible, s.FixedBackup)));
    }

    [Fact]
    public void Fixture5a_ContradictoryCategoryCompatibility_FailsClosedAndNeverCoercesToCar()
    {
        var dualSite = NamedMotorcycleEvidenceFixtures.CreateDualCategoryContradictorySite();
        var dualMoto = NamedMotorcycleEvidenceEvaluator.Evaluate(dualSite, "MOTORCYCLE");
        var dualCar = NamedMotorcycleEvidenceEvaluator.Evaluate(dualSite, "CAR");

        Assert.False(dualMoto.RegisteredMembershipComplete);
        Assert.Null(Assert.Single(dualMoto.Slots).Eligible);
        Assert.False(dualCar.RegisteredMembershipComplete);
        Assert.Null(Assert.Single(dualCar.Slots).Eligible);

        // Even if passed directly into ReservationAvailability, multi-category compatibility leaves GenerallyAvailable null (never ordinary Exact(1)).
        var dualResource = new NamedCapacityResource(dualSite.Slots[0].SlotId, ["CAR", "MOTORCYCLE"], true, true, false);
        var directCalc = ReservationAvailability.Calculate(
            new(AvailabilityEvaluationPurpose.Current, "MOTORCYCLE", Now, Now, TimeSpan.Zero),
            [dualResource], [], [], [], null, AvailabilityCoverage.Complete, default);
        Assert.Null(Assert.Single(directCalc.Resources).GenerallyAvailable);
        Assert.Null(directCalc.G.Exact);
        Assert.Equal((AvailabilityQuality.LowerBound, 0), (directCalc.G.Quality, directCalc.G.Minimum));

        // Combined with incomplete site evidence (RegisteredMembershipComplete = false), G fails closed to Unknown.
        var scopedCalc = ReservationAvailability.Calculate(
            new(AvailabilityEvaluationPurpose.Current, "MOTORCYCLE", Now, Now, TimeSpan.Zero),
            NamedMotorcycleEvidenceEvaluator.ToNamedCapacityResources(dualMoto, "MOTORCYCLE"),
            [], [], [], null,
            NamedMotorcycleEvidenceEvaluator.ToCoverage(dualMoto), default);
        Assert.Equal(AvailabilityQuality.Unknown, scopedCalc.G.Quality);
        Assert.Null(scopedCalc.G.Exact);

        var missingSite = NamedMotorcycleEvidenceFixtures.CreateMissingCompatibilitySite();
        var missingMoto = NamedMotorcycleEvidenceEvaluator.Evaluate(missingSite, "MOTORCYCLE");
        Assert.False(missingMoto.RegisteredMembershipComplete);
        Assert.Null(Assert.Single(missingMoto.Slots).Eligible);

        var foreignSite = NamedMotorcycleEvidenceFixtures.CreateForeignScopeCompatibilitySite();
        var scopeError = Assert.Throws<StructureException>(() =>
            NamedMotorcycleEvidenceEvaluator.Evaluate(foreignSite, "MOTORCYCLE"));
        Assert.Equal("CATALOGUE_UNAVAILABLE", scopeError.Code);

        Assert.Throws<ArgumentException>(() =>
            NamedMotorcycleEvidenceEvaluator.Evaluate(dualSite, "OVERSIZED"));
    }

    [Fact]
    public void Fixture5b_ContradictoryRecordedPhysicalOccupation_OperationsKeepsBayUnavailable()
    {
        var (site, _, motoIds) = NamedMotorcycleEvidenceFixtures.CreateDisjointCarAndMotorcycleSite();
        var motoEvidence = NamedMotorcycleEvidenceEvaluator.Evaluate(site, "MOTORCYCLE");
        var resources = NamedMotorcycleEvidenceEvaluator.ToNamedCapacityResources(motoEvidence, "MOTORCYCLE");

        // Contradictory occupant physically recorded in motoIds[0]; Operations preserves real occupation.
        CapacityVisit[] contradictoryVisits =
        [
            new(Guid.NewGuid(), null, motoIds[0], Now.AddMinutes(-10), "CAR")
        ];

        var calc = ReservationAvailability.Calculate(
            new(AvailabilityEvaluationPurpose.Current, "MOTORCYCLE", Now, Now, TimeSpan.Zero),
            resources, [], contradictoryVisits, [], null,
            NamedMotorcycleEvidenceEvaluator.ToCoverage(motoEvidence), default);

        var occupiedRow = Assert.Single(calc.Resources, r => r.SlotId == motoIds[0]);
        var freeRow = Assert.Single(calc.Resources, r => r.SlotId == motoIds[1]);
        Assert.Equal((true, false), (occupiedRow.ActuallyOccupied, occupiedRow.GenerallyAvailable));
        Assert.Equal((false, true), (freeRow.ActuallyOccupied, freeRow.GenerallyAvailable));
        Assert.Equal(1, calc.GenerallyAvailableCount);
    }

    [Fact]
    public void Fixture6a_ReservationSlotReaderAndSlotEligibilitySql_RemainStrictlyCarOnly()
    {
        var method = typeof(IReservationSlotReader).GetMethod(nameof(IReservationSlotReader.CheckSlotEligibilityAsync));
        Assert.NotNull(method);
        Assert.DoesNotContain(method!.GetParameters(), p => p.Name!.Contains("vehicle", StringComparison.OrdinalIgnoreCase));

        var queryProps = typeof(CheckReservationSlotEligibilityQuery).GetProperties();
        Assert.DoesNotContain(queryProps, p => p.Name.Contains("Vehicle", StringComparison.OrdinalIgnoreCase));

        var sqlType = typeof(ReservationSlotReader).Assembly.GetType("SmartParking.FacilityService.Persistence.SlotEligibilitySql");
        Assert.NotNull(sqlType);
        var decisionField = sqlType!.GetField("Decision", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(decisionField);
        var sql = Assert.IsType<string>(decisionField!.GetRawConstantValue());
        Assert.Contains("c.vehicle_type='CAR'", sql, StringComparison.Ordinal);
        Assert.Contains("s.supported_vehicle_type='CAR'", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("MOTORCYCLE", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("@vehicleType", sql, StringComparison.Ordinal);

        var validator = new CheckReservationSlotEligibilityValidator();
        Assert.True(validator.Validate(new CheckReservationSlotEligibilityQuery(Guid.NewGuid(), Now, Now.AddHours(1))).IsValid);
        Assert.False(validator.Validate(new CheckReservationSlotEligibilityQuery(Guid.NewGuid(), Now.ToOffset(TimeSpan.FromHours(7)), Now.AddHours(1))).IsValid);
        Assert.False(validator.Validate(new CheckReservationSlotEligibilityQuery(Guid.NewGuid(), Now.AddHours(1), Now)).IsValid);
    }

    [Theory]
    [InlineData("CAR", true)]
    [InlineData("MOTORCYCLE", true)]
    [InlineData("TRUCK", false)]
    [InlineData("OVERSIZED", false)]
    [InlineData("car", false)]
    [InlineData("motorcycle", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Fixture6b_DiscoveryValidator_AcceptsCarAndMotorcycleAndRejectsUnsupportedOrWrongCase(
        string? vehicleType,
        bool expectedValid)
    {
        var validator = new ReadDiscoverySlotCandidatesValidator();
        var site = new DiscoverySiteRequest(Guid.NewGuid(), Guid.NewGuid());
        var query = new ReadDiscoverySlotCandidatesQuery([site], vehicleType!, Now, null, null);

        Assert.Equal(expectedValid, validator.Validate(query).IsValid);
    }

    [Fact]
    public void Fixture6d_SlotEligibilitySqlDiscoveryDecision_AndWireDtos_EnforceM01AndCarReservationIsolation()
    {
        var sqlType = typeof(ReservationSlotReader).Assembly.GetType("SmartParking.FacilityService.Persistence.SlotEligibilitySql");
        Assert.NotNull(sqlType);

        var discoveryField = sqlType!.GetField("DiscoveryDecision", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(discoveryField);
        var discoverySql = Assert.IsType<string>(discoveryField!.GetRawConstantValue());
        Assert.Contains("c.vehicle_type=@vehicleType", discoverySql, StringComparison.Ordinal);
        Assert.Contains("s.supported_vehicle_type=@vehicleType", discoverySql, StringComparison.Ordinal);
        Assert.Contains("exclusive_target", discoverySql, StringComparison.Ordinal);
        Assert.Contains("category_conflict", discoverySql, StringComparison.Ordinal);
        Assert.Contains("structural_eligible", discoverySql, StringComparison.Ordinal);
        Assert.Contains("fixed_backup", discoverySql, StringComparison.Ordinal);

        var siteProps = typeof(DiscoveryCandidateSite).GetProperties().Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(
            ["ConfigurationVersion", "RegisteredMembershipComplete", "SiteId", "Slots", "TenantId"],
            siteProps.Order(StringComparer.Ordinal));
        foreach (var forbiddenSiteProp in new[] { "StockRepresentation", "StockMembershipComplete", "StockEvidenceRevision" })
            Assert.DoesNotContain(forbiddenSiteProp, siteProps);

        var slotProps = typeof(DiscoveryCandidateSlot).GetProperties().Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(
            ["Eligible", "FixedBackup", "SlotId"],
            slotProps.Order(StringComparer.Ordinal));
        foreach (var forbiddenSlotProp in new[] { "EligibilityValidFrom", "EligibilityValidUntil", "PhysicalState", "SlotUpdatedAt" })
            Assert.DoesNotContain(forbiddenSlotProp, slotProps);
    }

    [Fact]
    public void Fixture6c_DemoHqSeedFile_RemainsPreservedWith48CarSlotsAndPooledMotorcycle2()
    {
        var root = FindRepositoryRoot();
        var seedPath = Path.Combine(root, "scripts", "database", "seeds", "demo", "02-facility.sql");
        Assert.True(File.Exists(seedPath));
        var sql = File.ReadAllText(seedPath);

        Assert.Contains("(:'tenant_id'::uuid, :'site_id'::uuid, :'zone_id'::uuid, 'CAR', 48)", sql, StringComparison.Ordinal);
        Assert.Contains("(:'tenant_id'::uuid, :'site_id'::uuid, :'zone_id'::uuid, 'MOTORCYCLE', 2)", sql, StringComparison.Ordinal);
        Assert.Contains("'MOTO-01', 'MOTO-02'", sql, StringComparison.Ordinal);

        var insertStart = sql.IndexOf("INSERT INTO parking_slots", StringComparison.Ordinal);
        var updateStart = sql.IndexOf("UPDATE parking_slots s", StringComparison.Ordinal);
        Assert.True(insertStart >= 0 && updateStart > insertStart);

        var insertBlock = sql[insertStart..updateStart];
        var carRows = Regex.Matches(insertBlock, @"\('[^']+',\s*'(?:STANDARD|EV)',\s*'CAR'\)").Count;
        var motoRows = Regex.Matches(insertBlock, @"'MOTORCYCLE'").Count;

        Assert.Equal(48, carRows);
        Assert.Equal(0, motoRows);
    }

    private static string FindRepositoryRoot()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var dir = new DirectoryInfo(start);
            while (dir is not null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "SmartParking.slnx")))
                    return dir.FullName;
                dir = dir.Parent;
            }
        }
        throw new InvalidOperationException("Repository root not found.");
    }
}
