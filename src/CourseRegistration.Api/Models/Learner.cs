namespace CourseRegistration.Api.Models;

public enum PrerequisiteStatus
{
    NotCompleted,
    Completed
}

public sealed record Learner(Guid Id, PrerequisiteStatus? Prerequisite);
