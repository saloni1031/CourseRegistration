using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CourseRegistration.Api.Dto;
using CourseRegistration.Api.Models;
using CourseRegistration.Api.Services;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CourseRegistration.Tests.IntegrationTests;

public sealed class RegistrationApiTests
{
    private const string Registrations = "/registrations";

    [Fact]
    public async Task Lifecycle_PreservesWaitlistAndReturnsPromotionAcrossRequests()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var cancellationToken = TestContext.Current.CancellationToken;

        using var enrolled = await RegisterAsync(client, DemoOffering.FirstLearner, cancellationToken);
        await AssertResponseAsync(enrolled, HttpStatusCode.Created, RegistrationCode.Enrolled, cancellationToken);
        Assert.Equal($"{Registrations}/{DemoOffering.FirstLearner}", enrolled.Headers.Location?.AbsolutePath);

        using var waiting = await RegisterAsync(client, DemoOffering.SecondLearner, cancellationToken);
        await AssertResponseAsync(waiting, HttpStatusCode.Created, RegistrationCode.Waitlisted, cancellationToken);
        Assert.Equal($"{Registrations}/{DemoOffering.SecondLearner}", waiting.Headers.Location?.AbsolutePath);

        using var third = await RegisterAsync(client, DemoOffering.ThirdLearner, cancellationToken);
        await AssertResponseAsync(third, HttpStatusCode.Created, RegistrationCode.Waitlisted, cancellationToken);

        using var duplicate = await RegisterAsync(client, DemoOffering.SecondLearner, cancellationToken);
        await AssertResponseAsync(duplicate, HttpStatusCode.OK, RegistrationCode.AlreadyWaitlisted, cancellationToken);

        using var waitingDrop = await client.DeleteAsync(waiting.Headers.Location, cancellationToken);
        await AssertResponseAsync(waitingDrop, HttpStatusCode.Conflict, RegistrationCode.NotEnrolled, cancellationToken);

        using var dropped = await client.DeleteAsync(enrolled.Headers.Location, cancellationToken);
        await AssertResponseAsync(dropped, HttpStatusCode.OK, RegistrationCode.Dropped, cancellationToken,
            DemoOffering.SecondLearner);

        using var repeat = await client.DeleteAsync(enrolled.Headers.Location, cancellationToken);
        await AssertResponseAsync(repeat, HttpStatusCode.Conflict, RegistrationCode.NotEnrolled, cancellationToken);

        using var previousEnrollee = await RegisterAsync(client, DemoOffering.FirstLearner, cancellationToken);
        await AssertResponseAsync(previousEnrollee, HttpStatusCode.Conflict, RegistrationCode.PreviouslyEnrolled, cancellationToken);

        using var promoted = await RegisterAsync(client, DemoOffering.SecondLearner, cancellationToken);
        await AssertResponseAsync(promoted, HttpStatusCode.OK, RegistrationCode.AlreadyEnrolled, cancellationToken);

        using var secondDrop = await client.DeleteAsync(waiting.Headers.Location, cancellationToken);
        await AssertResponseAsync(secondDrop, HttpStatusCode.OK, RegistrationCode.Dropped, cancellationToken,
            DemoOffering.ThirdLearner);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("{\"learnerId\":\"invalid\"}")]
    public async Task Register_WhenBodyIsInvalid_ReturnsStableBadRequest(string body)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var cancellationToken = TestContext.Current.CancellationToken;
        using var request = new StringContent(body, Encoding.UTF8, "application/json");

        using var response = await client.PostAsync(Registrations, request, cancellationToken);
        await AssertResponseAsync(response, HttpStatusCode.BadRequest, RegistrationCode.InvalidRequest, cancellationToken);

        using var subsequent = await RegisterAsync(client, DemoOffering.FirstLearner, cancellationToken);
        await AssertResponseAsync(subsequent, HttpStatusCode.Created, RegistrationCode.Enrolled, cancellationToken);
    }

    [Fact]
    public async Task RegistrationAndDrop_WhenInvalid_ReturnClearResults()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var cancellationToken = TestContext.Current.CancellationToken;

        using var badRoute = await client.DeleteAsync($"{Registrations}/invalid", cancellationToken);
        await AssertResponseAsync(badRoute, HttpStatusCode.BadRequest, RegistrationCode.InvalidRequest, cancellationToken);

        using var missingLearner = await RegisterAsync(client, RegistrationFixture.UnknownId, cancellationToken);
        await AssertResponseAsync(missingLearner, HttpStatusCode.NotFound, RegistrationCode.LearnerNotFound, cancellationToken);

        using var missingDropLearner = await client.DeleteAsync($"{Registrations}/{RegistrationFixture.UnknownId}", cancellationToken);
        await AssertResponseAsync(missingDropLearner, HttpStatusCode.NotFound, RegistrationCode.LearnerNotFound, cancellationToken);

        using var ineligible = await RegisterAsync(client, DemoOffering.IneligibleLearner, cancellationToken);
        await AssertResponseAsync(ineligible, HttpStatusCode.UnprocessableEntity, RegistrationCode.PrerequisiteNotMet, cancellationToken);

        using var neverEnrolled = await client.DeleteAsync($"{Registrations}/{DemoOffering.FirstLearner}", cancellationToken);
        await AssertResponseAsync(neverEnrolled, HttpStatusCode.Conflict, RegistrationCode.NotEnrolled, cancellationToken);

        using var eligible = await RegisterAsync(client, DemoOffering.FirstLearner, cancellationToken);
        await AssertResponseAsync(eligible, HttpStatusCode.Created, RegistrationCode.Enrolled, cancellationToken);
    }

    private static Task<HttpResponseMessage> RegisterAsync(HttpClient client, Guid learnerId, CancellationToken cancellationToken) =>
        client.PostAsJsonAsync(Registrations, new RegistrationRequest(learnerId), cancellationToken);

    private static async Task AssertResponseAsync(
        HttpResponseMessage response, HttpStatusCode expectedStatus, RegistrationCode expectedCode,
        CancellationToken cancellationToken, Guid? expectedPromotion = null)
    {
        Assert.Equal(expectedStatus, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.Equal(expectedCode.ToString(), payload.GetProperty("code").GetString());

        var promotion = payload.GetProperty("promotedLearnerId");
        if (expectedPromotion.HasValue)
        {
            Assert.Equal(expectedPromotion.Value, promotion.GetGuid());
        }
        else
        {
            Assert.Equal(JsonValueKind.Null, promotion.ValueKind);
        }
    }
}
