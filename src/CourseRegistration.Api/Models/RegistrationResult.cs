namespace CourseRegistration.Api.Models;

public enum RegistrationCode
{
    InvalidRequest,
    LearnerNotFound,
    AlreadyEnrolled,
    AlreadyWaitlisted,
    PreviouslyEnrolled,
    PrerequisiteNotMet,
    Enrolled,
    Waitlisted,
    Dropped,
    NotEnrolled,
    UnexpectedError
}

public readonly record struct RegistrationResult(RegistrationCode Code, Guid? PromotedLearnerId = null);
