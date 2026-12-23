using CourseRegistration.Api.Dto;
using CourseRegistration.Api.Models;
using CourseRegistration.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace CourseRegistration.Api.Controllers;

[ApiController]
[Route("registrations")]
public sealed class RegistrationController(RegistrationService registrationService) : ControllerBase
{
    [HttpPost]
    public ActionResult<RegistrationResponse> Register([FromBody] RegistrationRequest request)
    {
        var result = registrationService.Register(request.LearnerId);
        if (result.Code is RegistrationCode.Enrolled or RegistrationCode.Waitlisted)
        {
            return CreatedAtAction(nameof(Drop), new { request.LearnerId }, new RegistrationResponse(result.Code));
        }

        return ToResponse(result);
    }

    [HttpDelete("{learnerId}")]
    public ActionResult<RegistrationResponse> Drop(Guid learnerId) =>
        ToResponse(registrationService.Drop(learnerId));

    private ActionResult<RegistrationResponse> ToResponse(RegistrationResult result)
    {
        var response = new RegistrationResponse(result.Code, result.PromotedLearnerId);
        return result.Code switch
        {
            RegistrationCode.AlreadyEnrolled or RegistrationCode.AlreadyWaitlisted or RegistrationCode.Dropped => Ok(response),
            RegistrationCode.InvalidRequest => BadRequest(response),
            RegistrationCode.LearnerNotFound => NotFound(response),
            RegistrationCode.PrerequisiteNotMet => UnprocessableEntity(response),
            RegistrationCode.NotEnrolled or RegistrationCode.PreviouslyEnrolled => Conflict(response),
            _ => StatusCode(StatusCodes.Status500InternalServerError, new RegistrationResponse(RegistrationCode.UnexpectedError))
        };
    }
}
