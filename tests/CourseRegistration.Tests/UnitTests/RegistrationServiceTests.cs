using CourseRegistration.Api.Models;
using CourseRegistration.Api.Services;
using static CourseRegistration.Tests.RegistrationFixture;

namespace CourseRegistration.Tests.UnitTests;

public sealed class RegistrationServiceTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Register_WhenSeatsAreAvailable_EnrolsThroughLastSeat(int capacity)
    {
        var service = Create(capacity);
        for (var number = 1; number <= capacity; number++)
        {
            Assert.Equal(RegistrationCode.Enrolled, service.Register(LearnerId(number)).Code);
            Assert.Equal(capacity - number, service.Snapshot().AvailableSeats);
        }

        Assert.Empty(service.Snapshot().Waitlist);
        AssertInvariant(service.Snapshot(), capacity);
    }

    [Fact]
    public void Register_WhenFull_WaitlistsOnceAndPreservesPositionOnDuplicates()
    {
        var service = Create();
        Assert.Equal(RegistrationCode.Enrolled, service.Register(LearnerId(1)).Code);
        Assert.Equal(RegistrationCode.Waitlisted, service.Register(LearnerId(2)).Code);
        Assert.Equal(RegistrationCode.Waitlisted, service.Register(LearnerId(3)).Code);
        var before = service.Snapshot();

        Assert.Equal(RegistrationCode.AlreadyEnrolled, service.Register(LearnerId(1)).Code);
        Assert.Equal(RegistrationCode.AlreadyWaitlisted, service.Register(LearnerId(2)).Code);

        Assert.Equal(before, service.Snapshot());
        Assert.Equal<Guid>([LearnerId(2), LearnerId(3)], before.Waitlist);
        AssertInvariant(before, 1);
    }

    [Theory]
    [InlineData(PrerequisiteStatus.NotCompleted, false)]
    [InlineData(PrerequisiteStatus.NotCompleted, true)]
    [InlineData(null, false)]
    [InlineData(null, true)]
    [InlineData((PrerequisiteStatus)99, false)]
    [InlineData((PrerequisiteStatus)99, true)]
    public void Register_WhenPrerequisiteIsNotExplicitlyCompleted_PreservesState(
        PrerequisiteStatus? status, bool full)
    {
        var service = Create();
        if (full)
        {
            Assert.Equal(RegistrationCode.Enrolled, service.Register(LearnerId(1)).Code);
        }

        service.SetPrerequisite(LearnerId(2), status);
        var before = service.Snapshot();

        Assert.Equal(RegistrationCode.PrerequisiteNotMet, service.Register(LearnerId(2)).Code);
        Assert.Equal(before, service.Snapshot());
    }

    [Fact]
    public void Register_WhenExistingMembersLoseEligibility_ReportsCurrentMembership()
    {
        var service = Create();
        service.Register(LearnerId(1));
        service.Register(LearnerId(2));
        service.SetPrerequisite(LearnerId(1), PrerequisiteStatus.NotCompleted);
        service.SetPrerequisite(LearnerId(2), null);
        var before = service.Snapshot();

        Assert.Equal(RegistrationCode.AlreadyEnrolled, service.Register(LearnerId(1)).Code);
        Assert.Equal(RegistrationCode.AlreadyWaitlisted, service.Register(LearnerId(2)).Code);
        Assert.Equal(before, service.Snapshot());
    }

    [Fact]
    public void Drop_WhenQueueHasSeveralEligibleLearners_PromotesInOrderAcrossDrops()
    {
        var service = Create();
        service.Register(LearnerId(1));
        service.Register(LearnerId(2));
        service.Register(LearnerId(3));

        Assert.Equal(new(RegistrationCode.Dropped, LearnerId(2)), service.Drop(LearnerId(1)));
        var afterFirst = service.Snapshot();
        Assert.Equal<Guid>([LearnerId(2)], afterFirst.Enrolled);
        Assert.Equal<Guid>([LearnerId(3)], afterFirst.Waitlist);

        Assert.Equal(new(RegistrationCode.Dropped, LearnerId(3)), service.Drop(LearnerId(2)));
        Assert.Equal(new(RegistrationCode.Dropped), service.Drop(LearnerId(3)));
        var afterLast = service.Snapshot();
        Assert.Equal(1, afterLast.AvailableSeats);
        Assert.Empty(afterLast.Enrolled);
        Assert.Empty(afterLast.Waitlist);
    }

    [Fact]
    public void Drop_WhenIneligibleLearnersPrecedeFirstEligibleCandidate_RemovesPrefixAndPreservesSuffix()
    {
        var service = Create();
        for (var number = 1; number <= 6; number++)
        {
            service.Register(LearnerId(number));
        }

        service.SetPrerequisite(LearnerId(2), null);
        service.SetPrerequisite(LearnerId(3), (PrerequisiteStatus)99);
        service.SetPrerequisite(LearnerId(5), PrerequisiteStatus.NotCompleted);

        Assert.Equal(new(RegistrationCode.Dropped, LearnerId(4)), service.Drop(LearnerId(1)));
        var afterDrop = service.Snapshot();
        Assert.Equal<Guid>([LearnerId(4)], afterDrop.Enrolled);
        Assert.Equal<Guid>([LearnerId(5), LearnerId(6)], afterDrop.Waitlist);
        AssertInvariant(afterDrop, 1);

        service.SetPrerequisite(LearnerId(2), PrerequisiteStatus.Completed);
        Assert.Equal(RegistrationCode.Waitlisted, service.Register(LearnerId(2)).Code);
        Assert.Equal<Guid>([LearnerId(5), LearnerId(6), LearnerId(2)], service.Snapshot().Waitlist);
        Assert.Equal(new(RegistrationCode.Dropped, LearnerId(6)), service.Drop(LearnerId(4)));
    }

    [Fact]
    public void Drop_WhenEveryCandidateIsIneligible_ClearsQueueAndFreesOneSeat()
    {
        var service = Create();
        for (var number = 1; number <= 3; number++)
        {
            service.Register(LearnerId(number));
        }

        service.SetPrerequisite(LearnerId(2), null);
        service.SetPrerequisite(LearnerId(3), PrerequisiteStatus.NotCompleted);

        Assert.Equal(new(RegistrationCode.Dropped), service.Drop(LearnerId(1)));
        var afterDrop = service.Snapshot();
        Assert.Equal(1, afterDrop.AvailableSeats);
        Assert.Empty(afterDrop.Enrolled);
        Assert.Empty(afterDrop.Waitlist);
        Assert.Equal(RegistrationCode.Enrolled, service.Register(LearnerId(4)).Code);
    }

    [Fact]
    public void Drop_WhenEligibilityReturnsBeforePromotion_UsesRestoredStatus()
    {
        var service = Create();
        service.Register(LearnerId(1));
        service.Register(LearnerId(2));
        service.SetPrerequisite(LearnerId(2), PrerequisiteStatus.NotCompleted);
        service.SetPrerequisite(LearnerId(2), PrerequisiteStatus.Completed);

        Assert.Equal(new(RegistrationCode.Dropped, LearnerId(2)), service.Drop(LearnerId(1)));
    }

    [Fact]
    public void RegisterAndDrop_WhenLearnerIdIsInvalid_PreserveState()
    {
        var service = Create();
        service.Register(LearnerId(1));
        service.Register(LearnerId(2));
        var before = service.Snapshot();

        foreach (var request in new (Guid Learner, RegistrationCode Expected)[]
        {
            (Guid.Empty, RegistrationCode.InvalidRequest),
            (UnknownId, RegistrationCode.LearnerNotFound)
        })
        {
            Assert.Equal(request.Expected, service.Register(request.Learner).Code);
            Assert.Equal(request.Expected, service.Drop(request.Learner).Code);
            Assert.Equal(before, service.Snapshot());
        }
    }

    [Fact]
    public void Drop_WhenLearnerIsWaitlistedNeverEnrolledOrAlreadyDropped_PreservesState()
    {
        var service = Create();
        service.Register(LearnerId(1));
        service.Register(LearnerId(2));
        service.Register(LearnerId(3));
        var before = service.Snapshot();

        Assert.Equal(RegistrationCode.NotEnrolled, service.Drop(LearnerId(2)).Code);
        Assert.Equal(RegistrationCode.NotEnrolled, service.Drop(LearnerId(4)).Code);
        Assert.Equal(before, service.Snapshot());

        Assert.Equal(new(RegistrationCode.Dropped, LearnerId(2)), service.Drop(LearnerId(1)));
        var afterDrop = service.Snapshot();
        Assert.Equal(RegistrationCode.NotEnrolled, service.Drop(LearnerId(1)).Code);
        Assert.Equal(afterDrop, service.Snapshot());
        Assert.Equal<Guid>([LearnerId(3)], afterDrop.Waitlist);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Register_WhenLearnerWasEnrolledAndDropped_RejectsRegardlessOfCapacity(
        bool initiallyPromoted, bool full)
    {
        var service = Create();
        var learner = LearnerId(2);
        if (initiallyPromoted)
        {
            service.Register(LearnerId(1));
            Assert.Equal(RegistrationCode.Waitlisted, service.Register(learner).Code);
            Assert.Equal(new(RegistrationCode.Dropped, learner), service.Drop(LearnerId(1)));
        }
        else
        {
            Assert.Equal(RegistrationCode.Enrolled, service.Register(learner).Code);
        }

        Assert.Equal(new(RegistrationCode.Dropped), service.Drop(learner));
        if (full)
        {
            Assert.Equal(RegistrationCode.Enrolled, service.Register(LearnerId(3)).Code);
        }

        var before = service.Snapshot();
        Assert.Contains(learner, before.Dropped);
        Assert.Equal(RegistrationCode.PreviouslyEnrolled, service.Register(learner).Code);
        Assert.Equal(before, service.Snapshot());
        AssertInvariant(before, 1);
    }

    [Fact]
    public void Snapshot_WhenRegistrationChanges_RetainsOriginalMembership()
    {
        var service = Create();
        service.Register(LearnerId(1));
        var captured = service.Snapshot();

        service.Register(LearnerId(2));
        service.Drop(LearnerId(1));

        Assert.Equal<Guid>([LearnerId(1)], captured.Enrolled);
        Assert.Empty(captured.Waitlist);
        Assert.Empty(captured.Dropped);
        Assert.Equal<Guid>([LearnerId(2)], service.Snapshot().Enrolled);
        Assert.Contains(LearnerId(1), service.Snapshot().Dropped);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_WhenCapacityIsNonpositive_RejectsConfiguration(int capacity) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new RegistrationService(capacity, []));
}
