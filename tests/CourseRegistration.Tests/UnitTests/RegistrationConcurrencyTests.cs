using CourseRegistration.Api.Models;
using CourseRegistration.Api.Services;
using static CourseRegistration.Tests.RegistrationFixture;

namespace CourseRegistration.Tests.UnitTests;

public sealed class RegistrationConcurrencyTests
{
    [Fact]
    public async Task ConcurrentRegistration_WhenOneSeatRemains_EnrolsOneAndWaitlistsOne()
    {
        var service = Create();
        var results = await RaceAsync(
            () => service.Register(LearnerId(1)),
            () => service.Register(LearnerId(2)));

        Assert.Single(results, result => result.Code == RegistrationCode.Enrolled);
        Assert.Single(results, result => result.Code == RegistrationCode.Waitlisted);
        var final = service.Snapshot();
        Assert.Contains(LearnerId(results[0].Code == RegistrationCode.Enrolled ? 1 : 2), final.Enrolled);
        Assert.Equal(LearnerId(results[0].Code == RegistrationCode.Waitlisted ? 1 : 2), Assert.Single(final.Waitlist));
        AssertInvariant(final, 1);
    }

    [Theory]
    [InlineData(false, RegistrationCode.Enrolled, RegistrationCode.AlreadyEnrolled)]
    [InlineData(true, RegistrationCode.Waitlisted, RegistrationCode.AlreadyWaitlisted)]
    public async Task ConcurrentRegistration_WhenSameLearnerRetries_CreatesOneMembership(
        bool full, RegistrationCode created, RegistrationCode duplicate)
    {
        var service = Create();
        if (full)
        {
            service.Register(LearnerId(1));
            service.Register(LearnerId(2));
        }

        var results = await RaceAsync(
            () => service.Register(LearnerId(3)),
            () => service.Register(LearnerId(3)));

        Assert.Single(results, result => result.Code == created);
        Assert.Single(results, result => result.Code == duplicate);
        var final = service.Snapshot();
        if (full)
        {
            Assert.Equal<Guid>([LearnerId(2), LearnerId(3)], final.Waitlist);
        }
        else
        {
            Assert.Equal<Guid>([LearnerId(3)], final.Enrolled);
        }

        AssertInvariant(final, 1);
    }

    [Fact]
    public async Task ConcurrentRegistrations_WhenSeveralSeatsRemain_RespectCapacityEligibilityAndQueueOrder()
    {
        var service = Create(capacity: 3);
        service.SetPrerequisite(LearnerId(9), PrerequisiteStatus.NotCompleted);
        var results = await RaceAsync(Enumerable.Range(1, 9)
            .Select(number => (Func<RegistrationResult>)(() => service.Register(LearnerId(number))))
            .ToArray());

        Assert.Equal(3, results.Count(result => result.Code == RegistrationCode.Enrolled));
        Assert.Equal(5, results.Count(result => result.Code == RegistrationCode.Waitlisted));
        Assert.Equal(RegistrationCode.PrerequisiteNotMet, results[8].Code);
        var full = service.Snapshot();
        Assert.DoesNotContain(LearnerId(9), full.Enrolled.Concat(full.Waitlist));
        Assert.Equal(Enumerable.Range(1, 8).Select(LearnerId), full.Enrolled.Concat(full.Waitlist).Order());
        AssertInvariant(full, 3);

        var droppingLearner = full.Enrolled.First();
        foreach (var expectedCandidate in full.Waitlist)
        {
            var result = service.Drop(droppingLearner);
            Assert.Equal(new(RegistrationCode.Dropped, expectedCandidate), result);
            droppingLearner = expectedCandidate;
            AssertInvariant(service.Snapshot(), 3);
        }

        Assert.Empty(service.Snapshot().Waitlist);
    }

    [Fact]
    public async Task ConcurrentDrops_WhenSameLearnerRetries_PromoteOnlyOneCandidate()
    {
        var service = CreateWithRegistrations(1, 3);
        var results = await RaceAsync(
            () => service.Drop(LearnerId(1)),
            () => service.Drop(LearnerId(1)));

        Assert.Contains(new RegistrationResult(RegistrationCode.Dropped, LearnerId(2)), results);
        Assert.Contains(new RegistrationResult(RegistrationCode.NotEnrolled), results);
        var final = service.Snapshot();
        Assert.Equal<Guid>([LearnerId(2)], final.Enrolled);
        Assert.Equal<Guid>([LearnerId(3)], final.Waitlist);
        AssertInvariant(final, 1);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public async Task ConcurrentDrops_WhenDifferentLearnersDrop_PromoteDistinctEarliestCandidates(int waiters)
    {
        var service = CreateWithRegistrations(2, 2 + waiters);
        var results = await RaceAsync(
            () => service.Drop(LearnerId(1)),
            () => service.Drop(LearnerId(2)),
            () => service.Drop(UnknownId));

        Assert.Equal(RegistrationCode.Dropped, results[0].Code);
        Assert.Equal(RegistrationCode.Dropped, results[1].Code);
        Assert.Equal(new(RegistrationCode.LearnerNotFound), results[2]);
        var expected = Enumerable.Range(3, Math.Min(2, waiters)).Select(LearnerId).ToArray();
        var promoted = results.Select(result => result.PromotedLearnerId).OfType<Guid>().Order();
        Assert.Equal(expected, promoted);

        var final = service.Snapshot();
        Assert.Equal(expected, final.Enrolled.Order());
        Assert.Equal<Guid>(Enumerable.Range(5, Math.Max(0, waiters - 2)).Select(LearnerId), final.Waitlist);
        AssertInvariant(final, 2);
    }

    [Fact]
    public async Task ConcurrentDropAndRegistration_PreservePriorityDuringIneligiblePrefixRemoval()
    {
        var service = CreateWithRegistrations(1, 3);
        service.SetPrerequisite(LearnerId(2), null);

        var results = await RaceAsync(
            () => service.Drop(LearnerId(1)),
            () => service.Register(LearnerId(4)));

        Assert.Equal(new(RegistrationCode.Dropped, LearnerId(3)), results[0]);
        Assert.Equal(new(RegistrationCode.Waitlisted), results[1]);
        var final = service.Snapshot();
        Assert.Equal<Guid>([LearnerId(3)], final.Enrolled);
        Assert.Equal<Guid>([LearnerId(4)], final.Waitlist);
        AssertInvariant(final, 1);
    }

    [Fact]
    public async Task ConcurrentPromotionAndRegistrationRetry_KeepOneMembership()
    {
        var service = CreateWithRegistrations(1, 2);
        var results = await RaceAsync(
            () => service.Drop(LearnerId(1)),
            () => service.Register(LearnerId(2)));

        Assert.Equal(new(RegistrationCode.Dropped, LearnerId(2)), results[0]);
        Assert.Contains(results[1].Code, new[] { RegistrationCode.AlreadyWaitlisted, RegistrationCode.AlreadyEnrolled });
        var final = service.Snapshot();
        Assert.Equal<Guid>([LearnerId(2)], final.Enrolled);
        Assert.Empty(final.Waitlist);
        AssertInvariant(final, 1);
    }

    [Fact]
    public async Task ConcurrentRegistrationAndDrop_ForSameLearner_CannotCreateSecondEnrollment()
    {
        var service = CreateWithRegistrations(1, 1);
        var results = await RaceAsync(
            () => service.Register(LearnerId(1)),
            () => service.Drop(LearnerId(1)));

        Assert.Equal(new(RegistrationCode.Dropped), results[1]);
        var final = service.Snapshot();
        Assert.Contains(results[0].Code, new[] { RegistrationCode.AlreadyEnrolled, RegistrationCode.PreviouslyEnrolled });
        Assert.Empty(final.Enrolled);
        Assert.Contains(LearnerId(1), final.Dropped);

        AssertInvariant(final, 1);
    }

    [Fact]
    public async Task ConcurrentDropAndEligibilityChange_UseOneAuthoritativeDecision()
    {
        var service = CreateWithRegistrations(1, 2);
        var results = await RaceAsync<RegistrationResult?>(
            () => service.Drop(LearnerId(1)),
            () =>
            {
                service.SetPrerequisite(LearnerId(2), null);
                return null;
            });

        var result = Assert.IsType<RegistrationResult>(results[0]);
        Assert.Equal(RegistrationCode.Dropped, result.Code);
        var final = service.Snapshot();
        if (result.PromotedLearnerId.HasValue)
        {
            Assert.Equal(LearnerId(2), result.PromotedLearnerId.Value);
            Assert.Equal<Guid>([LearnerId(2)], final.Enrolled);
        }
        else
        {
            Assert.Empty(final.Enrolled);
            Assert.Equal(1, final.AvailableSeats);
        }

        Assert.Empty(final.Waitlist);
        AssertInvariant(final, 1);
    }

    [Fact]
    public async Task ConcurrentSnapshotAndDrop_ExposeOnlyCompleteState()
    {
        var service = CreateWithRegistrations(1, 2);
        var snapshots = await RaceAsync(
            () =>
            {
                service.Drop(LearnerId(1));
                return service.Snapshot();
            },
            service.Snapshot);

        var concurrent = snapshots[1];
        var enrolled = Assert.Single(concurrent.Enrolled);
        if (enrolled == LearnerId(1))
        {
            Assert.Equal<Guid>([LearnerId(2)], concurrent.Waitlist);
        }
        else
        {
            Assert.Equal(LearnerId(2), enrolled);
            Assert.Empty(concurrent.Waitlist);
        }

        AssertInvariant(concurrent, 1);
        Assert.Equal<Guid>([LearnerId(2)], snapshots[0].Enrolled);
    }

    private static RegistrationService CreateWithRegistrations(int capacity, int registrations)
    {
        var service = Create(capacity);
        for (var number = 1; number <= registrations; number++)
        {
            service.Register(LearnerId(number));
        }

        return service;
    }

    private static async Task<TResult[]> RaceAsync<TResult>(params Func<TResult>[] operations)
    {
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = operations.Select(async operation =>
        {
            await start.Task;
            return operation();
        }).ToArray();

        start.SetResult();
        return await Task.WhenAll(pending).WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }
}
