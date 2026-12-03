using SmartParking.NotificationAuditService.Application.Common.Interfaces.Persistence;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Ports;
using SmartParking.NotificationAuditService.Application.Usecase.ReportedIssues;
using SmartParking.NotificationAuditService.Domain.Entities;
using SmartParking.NotificationAuditService.Domain.Exceptions;
using SmartParking.NotificationAuditService.Tests.TestDoubles;

namespace SmartParking.NotificationAuditService.Tests.Application;

public sealed class ReportedIssuesTests
{
    [Fact]
    public async Task DriverCanCreateListAndHideOnlyOwnReports()
    {
        var repository = new FakeReportedIssueRepository();
        var unitOfWork = new FakeUnitOfWork();
        var driverId = Guid.NewGuid();
        var created = await new CreateReportedIssueCommandHandler(repository, unitOfWork).Handle(
            new CreateReportedIssueCommand(
                driverId,
                new CreateReportedIssueRequest(
                    Guid.NewGuid(),
                    "Driver Name",
                    "+84123456789",
                    ReportedIssue.TypeLostVehicleCard,
                    "I lost my parking card at the exit.")),
            CancellationToken.None);

        var listed = await new ListMyReportedIssuesQueryHandler(repository).Handle(
            new ListMyReportedIssuesQuery(driverId),
            CancellationToken.None);
        Assert.Single(listed);
        Assert.Equal(created.Id, listed[0].Id);
        Assert.Equal(ReportedIssue.StatusOpen, listed[0].Status);

        var deleteHandler = new DeleteMyReportedIssueCommandHandler(repository, unitOfWork);
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            deleteHandler.Handle(new DeleteMyReportedIssueCommand(created.Id, Guid.NewGuid()), CancellationToken.None));

        Assert.True(await deleteHandler.Handle(
            new DeleteMyReportedIssueCommand(created.Id, driverId),
            CancellationToken.None));
        Assert.Empty(await new ListMyReportedIssuesQueryHandler(repository).Handle(
            new ListMyReportedIssuesQuery(driverId),
            CancellationToken.None));
        Assert.NotNull(repository.Issues.Single().DeletedAt);
    }

    [Fact]
    public async Task AssignedOperatorResolutionStoresVerifiedStaffIdAndName()
    {
        var repository = new FakeReportedIssueRepository();
        var unitOfWork = new FakeUnitOfWork();
        var siteId = Guid.NewGuid();
        var requesterId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var issue = ReportedIssue.Create(
            Guid.NewGuid(),
            requesterId,
            siteId,
            "Driver Name",
            "+84123456789",
            ReportedIssue.TypeComplaint,
            "The payment sign is unreadable.",
            DateTimeOffset.UtcNow);
        repository.Issues.Add(issue);

        var handler = new ResolveReportedIssueCommandHandler(
            repository,
            new StubStaffScopeResolver(new StaffSupportScope(
                false,
                false,
                new HashSet<Guid>(),
                new HashSet<Guid> { siteId })),
            new StubIdentityLookup(accountId, staffId, "Operator Name"),
            unitOfWork);

        var resolved = await handler.Handle(
            new ResolveReportedIssueCommand(issue.Id, siteId, staffId, accountId),
            CancellationToken.None);

        Assert.Equal(ReportedIssue.StatusResolved, resolved.Status);
        Assert.Equal(staffId, resolved.ResolvedById);
        Assert.Equal("Operator Name", resolved.ResolvedByName);
        Assert.NotNull(resolved.ResolvedAt);
        Assert.Equal(1, unitOfWork.SaveCount);
        await Assert.ThrowsAsync<NotificationConflictException>(() =>
            handler.Handle(
                new ResolveReportedIssueCommand(issue.Id, siteId, staffId, accountId),
                CancellationToken.None));
    }

    [Fact]
    public async Task OperatorCannotResolveIssueOutsideAssignedSite()
    {
        var repository = new FakeReportedIssueRepository();
        var siteId = Guid.NewGuid();
        var issue = ReportedIssue.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            siteId,
            "Driver Name",
            "+84123456789",
            ReportedIssue.TypeOther,
            "A light is broken.",
            DateTimeOffset.UtcNow);
        repository.Issues.Add(issue);

        var handler = new ResolveReportedIssueCommandHandler(
            repository,
            new StubStaffScopeResolver(new StaffSupportScope(
                false,
                false,
                new HashSet<Guid>(),
                new HashSet<Guid> { Guid.NewGuid() })),
            new StubIdentityLookup(Guid.NewGuid(), Guid.NewGuid(), "Operator Name"),
            new FakeUnitOfWork());

        await Assert.ThrowsAsync<NotificationForbiddenException>(() =>
            handler.Handle(
                new ResolveReportedIssueCommand(issue.Id, siteId, Guid.NewGuid(), Guid.NewGuid()),
                CancellationToken.None));
        Assert.Equal(ReportedIssue.StatusOpen, issue.Status);
    }

    [Fact]
    public async Task CreateValidatorRejectsUnknownTypeAndInvalidPhone()
    {
        var validator = new CreateReportedIssueCommandValidator();
        var result = await validator.ValidateAsync(new CreateReportedIssueCommand(
            Guid.NewGuid(),
            new CreateReportedIssueRequest(
                Guid.NewGuid(),
                "Driver Name",
                "not a phone",
                "UNKNOWN",
                "Something happened.")));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == "Request.IssueType");
        Assert.Contains(result.Errors, error => error.PropertyName == "Request.ReporterPhone");
    }

    private sealed class FakeReportedIssueRepository : IReportedIssueRepository
    {
        public List<ReportedIssue> Issues { get; } = [];

        public Task AddAsync(ReportedIssue issue, CancellationToken ct = default)
        {
            Issues.Add(issue);
            return Task.CompletedTask;
        }

        public Task<ReportedIssue?> GetByIdForRequesterAsync(Guid issueId, Guid requesterId, CancellationToken ct = default) =>
            Task.FromResult(Issues.FirstOrDefault(issue => issue.Id == issueId && issue.RequesterId == requesterId));

        public Task<ReportedIssue?> GetByIdForSiteAsync(Guid issueId, Guid siteId, CancellationToken ct = default) =>
            Task.FromResult(Issues.FirstOrDefault(issue => issue.Id == issueId && issue.SiteId == siteId));

        public Task<IReadOnlyList<ReportedIssue>> ListByRequesterAsync(Guid requesterId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ReportedIssue>>(Issues
                .Where(issue => issue.RequesterId == requesterId && issue.DeletedAt is null)
                .OrderByDescending(issue => issue.CreatedAt)
                .ToArray());

        public Task<IReadOnlyList<ReportedIssue>> ListBySiteAsync(Guid siteId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ReportedIssue>>(Issues
                .Where(issue => issue.SiteId == siteId)
                .OrderByDescending(issue => issue.CreatedAt)
                .ToArray());
    }

    private sealed class StubStaffScopeResolver(StaffSupportScope scope) : IStaffSupportScopeResolver
    {
        public Task<StaffSupportScope> ResolveCurrentStaffScopeAsync(CancellationToken ct = default) =>
            Task.FromResult(scope);
    }

    private sealed class StubIdentityLookup(Guid accountId, Guid userId, string name) : IUserIdentityLookupPort
    {
        public Task<UserIdentityInfo?> GetByAccountIdAsync(Guid requestedAccountId, CancellationToken cancellationToken = default) =>
            Task.FromResult<UserIdentityInfo?>(
                requestedAccountId == accountId
                    ? new UserIdentityInfo(accountId, userId, name, "OPERATOR")
                    : null);
    }
}
