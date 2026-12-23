using System.Collections.Immutable;
using CourseRegistration.Api.Models;

namespace CourseRegistration.Api.Services;

public sealed class RegistrationService
{
    private readonly int _capacity;
    private readonly Dictionary<Guid, PrerequisiteStatus?> _prerequisites;
    private readonly Lock _stateLock = new();
    private OfferingState _state = new(
        ImmutableHashSet<Guid>.Empty, ImmutableArray<Guid>.Empty, ImmutableHashSet<Guid>.Empty);

    public RegistrationService(int capacity, IEnumerable<Learner> learners)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        ArgumentNullException.ThrowIfNull(learners);

        _capacity = capacity;
        _prerequisites = learners.ToDictionary(learner => learner.Id, learner => learner.Prerequisite);
        if (_prerequisites.ContainsKey(Guid.Empty))
        {
            throw new ArgumentException("Learner IDs must be non-empty.", nameof(learners));
        }
    }

    public RegistrationResult Register(Guid learnerId)
    {
        lock (_stateLock)
        {
            if (ValidateLearnerId(learnerId) is { } invalid)
            {
                return new(invalid);
            }

            if (_state.Enrolled.Contains(learnerId))
            {
                return new(RegistrationCode.AlreadyEnrolled);
            }

            if (_state.Waitlist.Contains(learnerId))
            {
                return new(RegistrationCode.AlreadyWaitlisted);
            }

            if (_state.Dropped.Contains(learnerId))
            {
                return new(RegistrationCode.PreviouslyEnrolled);
            }

            if (!IsEligible(learnerId))
            {
                return new(RegistrationCode.PrerequisiteNotMet);
            }

            if (_state.Enrolled.Count < _capacity)
            {
                var enrolled = new RegistrationResult(RegistrationCode.Enrolled);
                _state = _state with { Enrolled = _state.Enrolled.Add(learnerId) };
                return enrolled;
            }

            var waitlisted = new RegistrationResult(RegistrationCode.Waitlisted);
            _state = _state with { Waitlist = _state.Waitlist.Add(learnerId) };
            return waitlisted;
        }
    }

    public RegistrationResult Drop(Guid learnerId)
    {
        lock (_stateLock)
        {
            if (ValidateLearnerId(learnerId) is { } invalid)
            {
                return new(invalid);
            }

            if (!_state.Enrolled.Contains(learnerId))
            {
                return new(RegistrationCode.NotEnrolled);
            }

            var enrolled = _state.Enrolled.Remove(learnerId);
            var droppedLearners = _state.Dropped.Add(learnerId);
            var waitlist = _state.Waitlist;
            var candidateIndex = 0;
            while (candidateIndex < waitlist.Length && !IsEligible(waitlist[candidateIndex]))
            {
                candidateIndex++;
            }

            if (candidateIndex == waitlist.Length)
            {
                var dropped = new RegistrationResult(RegistrationCode.Dropped);
                _state = new(enrolled, ImmutableArray<Guid>.Empty, droppedLearners);
                return dropped;
            }

            var promotedLearner = waitlist[candidateIndex];
            var promoted = new RegistrationResult(RegistrationCode.Dropped, promotedLearner);
            _state = new(enrolled.Add(promotedLearner), waitlist.RemoveRange(0, candidateIndex + 1), droppedLearners);
            return promoted;
        }
    }

    internal void SetPrerequisite(Guid learnerId, PrerequisiteStatus? prerequisite)
    {
        lock (_stateLock)
        {
            if (!_prerequisites.ContainsKey(learnerId))
            {
                throw new ArgumentException("Learner does not exist.", nameof(learnerId));
            }

            _prerequisites[learnerId] = prerequisite;
        }
    }

    internal RegistrationSnapshot Snapshot()
    {
        lock (_stateLock)
        {
            return new(_capacity - _state.Enrolled.Count, _state.Enrolled, _state.Waitlist, _state.Dropped);
        }
    }

    private RegistrationCode? ValidateLearnerId(Guid learnerId)
    {
        if (learnerId == Guid.Empty)
        {
            return RegistrationCode.InvalidRequest;
        }

        return _prerequisites.ContainsKey(learnerId) ? null : RegistrationCode.LearnerNotFound;
    }

    private bool IsEligible(Guid learnerId) =>
        _prerequisites.TryGetValue(learnerId, out var prerequisite) && prerequisite == PrerequisiteStatus.Completed;

    private sealed record OfferingState(
        ImmutableHashSet<Guid> Enrolled, ImmutableArray<Guid> Waitlist, ImmutableHashSet<Guid> Dropped);
}

internal sealed record RegistrationSnapshot(
    int AvailableSeats, ImmutableHashSet<Guid> Enrolled, ImmutableArray<Guid> Waitlist, ImmutableHashSet<Guid> Dropped);
