using System.Text.Json.Serialization;
using CourseRegistration.Api.Models;

namespace CourseRegistration.Api.Dto;

public sealed record RegistrationRequest(Guid LearnerId);

public sealed record RegistrationResponse(
    [property: JsonConverter(typeof(JsonStringEnumConverter<RegistrationCode>))] RegistrationCode Code,
    Guid? PromotedLearnerId = null);
