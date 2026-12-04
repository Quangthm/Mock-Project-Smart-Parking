using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Application.Passes;
using SmartParking.OperationService.Application.PassPlans.DTOs;
using SmartParking.OperationService.Application.Reservations;
using SmartParking.OperationService.Domain.PassPlans;
using SmartParking.OperationService.Domain.Reservations;
using SmartParking.OperationService.Persistence;
using SmartParking.OperationService.Persistence.Repositories;

namespace SmartParking.OperationService.Tests;

public sealed class ReservationSubscriptionEligibilityTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
    private const string Plate = "51A12345";
    private readonly Guid tenant = Guid.NewGuid();
    private readonly Guid site = Guid.NewGuid();

    [Theory]
    [InlineData("covered", null)]
    [InlineData("exact-end", null)]
    [InlineData("inactive", null)]
    [InlineData("wrong-site", null)]
    [InlineData("wrong-tenant", null)]
    [InlineData("wrong-plate", null)]
    [InlineData("period-ended-before-stay", null)]
    [InlineData("expired", null)]
    [InlineData("partial", "PASS_COVERAGE_REVIEW_REQUIRED")]
    [InlineData("single-band", "PASS_COVERAGE_REVIEW_REQUIRED")]
    [InlineData("zone", "PASS_COVERAGE_REVIEW_REQUIRED")]
    [InlineData("exclusion", "PASS_COVERAGE_REVIEW_REQUIRED")]
    [InlineData("different-settlement", "OWNER_CONTRACT_INVALID")]
    [InlineData("missing-entitlement", "OWNER_CONTRACT_INVALID")]
    [InlineData("orphan-entitlement", "OWNER_CONTRACT_INVALID")]
    [InlineData("contradictory-plan", "OWNER_CONTRACT_INVALID")]
    public async Task ReviewEligibilityUsesSettledFrozenTermsAndWholeInterval(string scenario, string? rejection)
    {
        await using var db = new ReservationDbContext(new DbContextOptionsBuilder<ReservationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var planId = Guid.NewGuid();
        var snapshot = new PassPlanSnapshot(planId, scenario == "contradictory-plan" ? 3 : 2, "MONTHLY",
            "WHEN_SPACE_AVAILABLE", site, scenario == "zone" ? Guid.NewGuid() : null, "CAR", "UTC",
            JsonSerializer.SerializeToElement(new OrdinaryCoverageRulesDto(true, scenario != "single-band",
                scenario == "exclusion" ? [Guid.NewGuid()] : [])), JsonSerializer.SerializeToElement(new { }));
        var activeAt = Now.AddDays(-2);
        var expiry = scenario switch
        {
            "expired" => Now,
            "period-ended-before-stay" => Now.AddHours(1),
            _ => Now.AddHours(3)
        };
        var admittedAt = activeAt.AddMinutes(-2);
        var request = PassSubscriptionRequest.Admit(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "fingerprint", tenant, site, Guid.NewGuid(), Plate, "CAR", planId, 2, Guid.NewGuid(), 1, 100m, "VND", 15,
            JsonSerializer.Serialize(snapshot), "{}", admittedAt);
        var decisionAt = admittedAt.AddSeconds(1);
        Assert.True(request.AcceptDecision(request.AttemptId, request.AttemptNumber, Guid.NewGuid(), decisionAt, true, decisionAt));
        request.RecordPaymentOrder(Guid.NewGuid(), activeAt.AddMinutes(1));
        var repository = new PassSubscriptionRequestRepository(db);
        if (scenario != "orphan-entitlement") repository.Add(request);
        var transactionId = Guid.NewGuid();
        if (scenario != "inactive")
        {
            Assert.True(request.Activate(Guid.NewGuid(), transactionId, activeAt, expiry, activeAt));
            if (scenario != "missing-entitlement")
                repository.AddSubscribedVehicle(new(request.Id, tenant, site, Plate, "CAR",
                    scenario == "different-settlement" ? Guid.NewGuid() : transactionId, activeAt, expiry));
        }
        await db.SaveChangesAsync();

        var interval = new ReservationInterval(Now.AddHours(1), Now.AddHours(scenario switch
        {
            "exact-end" => 3,
            "partial" => 4,
            _ => 2
        }));
        var evaluator = new ReservationSubscriptionEligibility(repository);
        Task<PlateCoverage> Evaluate() => evaluator.EvaluateAsync(scenario == "wrong-plate" ? "51A99999" : Plate,
            scenario == "wrong-tenant" ? Guid.NewGuid() : tenant, scenario == "wrong-site" ? Guid.NewGuid() : site,
            interval, Now, default);
        if (rejection is not null)
        {
            var failure = await Assert.ThrowsAsync<ReservationGateException>(Evaluate);
            Assert.Equal(rejection, failure.Code);
            return;
        }
        var expected = scenario is "covered" or "exact-end"
            ? new PlateCoverage(true, CoverageVersion(request, transactionId))
            : new PlateCoverage(false, "none-v1");
        Assert.Equal(expected, await Evaluate());
    }

    internal static string CoverageVersion(PassSubscriptionRequest request, Guid transactionId)
    {
        var identity = FormattableString.Invariant(
            $"{request.Id:N}/{request.PlanId:N}/{request.PlanRevision}/{transactionId:N}/{request.ActiveAt!.Value.UtcTicks}/{request.ExpireAt!.Value.UtcTicks}");
        return "pass-v1:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)));
    }
}
