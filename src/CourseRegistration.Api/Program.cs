using CourseRegistration.Api.Dto;
using CourseRegistration.Api.Models;
using CourseRegistration.Api.Services;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton(DemoOffering.Create());
builder.Services.AddControllers().ConfigureApiBehaviorOptions(options =>
{
    options.InvalidModelStateResponseFactory = context =>
        new BadRequestObjectResult(new RegistrationResponse(RegistrationCode.InvalidRequest));
});

var app = builder.Build();

app.UseExceptionHandler(handler => handler.Run(context =>
{
    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
    return context.Response.WriteAsJsonAsync(new RegistrationResponse(RegistrationCode.UnexpectedError));
}));
app.MapControllers();
app.Run();

public partial class Program
{
}
