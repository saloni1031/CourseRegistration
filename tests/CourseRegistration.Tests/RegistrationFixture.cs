using CourseRegistration.Api.Models;
using CourseRegistration.Api.Services;

namespace CourseRegistration.Tests;

internal static class RegistrationFixture
{
    internal static Guid UnknownId { get; } = LearnerId(101);

    internal static Guid LearnerId(int number) => new(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    internal static RegistrationService Create(int capacity = 1) =>
        new(capacity, Enumerable.Range(1, 12).Select(number =>
            new Learner(LearnerId(number), PrerequisiteStatus.Completed)));

    internal static void AssertInvariant(RegistrationSnapshot snapshot, int capacity)
    {
        Assert.InRange(snapshot.Enrolled.Count, 0, capacity);
        Assert.Equal(capacity - snapshot.Enrolled.Count, snapshot.AvailableSeats);
        Assert.Equal(snapshot.Waitlist.Length, snapshot.Waitlist.Distinct().Count());
        Assert.False(snapshot.Enrolled.Overlaps(snapshot.Waitlist));
        Assert.False(snapshot.Dropped.Overlaps(snapshot.Enrolled));
        Assert.False(snapshot.Dropped.Overlaps(snapshot.Waitlist));
        if (!snapshot.Waitlist.IsEmpty)
        {
            Assert.Equal(0, snapshot.AvailableSeats);
        }
    }
}
