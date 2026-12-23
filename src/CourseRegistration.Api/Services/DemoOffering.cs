using CourseRegistration.Api.Models;

namespace CourseRegistration.Api.Services;

internal static class DemoOffering
{
    internal static Guid FirstLearner { get; } = Guid.Parse("20000000-0000-0000-0000-000000000001");
    internal static Guid SecondLearner { get; } = Guid.Parse("20000000-0000-0000-0000-000000000002");
    internal static Guid ThirdLearner { get; } = Guid.Parse("20000000-0000-0000-0000-000000000003");
    internal static Guid IneligibleLearner { get; } = Guid.Parse("20000000-0000-0000-0000-000000000004");

    internal static RegistrationService Create() =>
        new(1,
        [
            new(FirstLearner, PrerequisiteStatus.Completed),
            new(SecondLearner, PrerequisiteStatus.Completed),
            new(ThirdLearner, PrerequisiteStatus.Completed),
            new(IneligibleLearner, PrerequisiteStatus.NotCompleted)
        ]);
}
