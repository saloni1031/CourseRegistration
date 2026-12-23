# Course registration and waitlist

A .NET 10 Web API for one fixed-capacity offering. Eligible learners enroll when a seat is free and join a FIFO waitlist when full. Dropping an enrollee promotes the earliest currently eligible waiter. The sample offering has one seat and deterministic learner IDs.

Use this README to set up, run, and test the solution. Read the [design specification](docs/DesignSpecification.md) for the implementation approach or [testcases.md](testcases.md) for the complete test catalog.

## Prerequisites

- Install the [.NET 10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) for your operating system and architecture. The solution selects SDK 10.0.405 or a later compatible 10.0 SDK through `global.json`. On Apple Silicon, choose the macOS Arm64 SDK.
- Use a terminal with access to NuGet for the test package restore. The sample requests use `curl` in Bash or Zsh.
- Extract the submission ZIP and open a terminal in the extracted `CourseRegistration` directory, where `CourseRegistration.slnx` and `global.json` are located.

The project uses a built-in in-memory fixture with fixed learner IDs. Prepare the full solution by installing the SDK and restoring packages.

## Build and test

```sh
dotnet --version
dotnet restore CourseRegistration.slnx
dotnet build CourseRegistration.slnx --no-restore
DOTNET_hostBuilder__reloadConfigOnChange=false dotnet test CourseRegistration.slnx --no-build -m:1 \
  --logger 'trx;LogFileName=CourseRegistration.trx' --results-directory TestResults
```

Run these commands in order. The test command reuses the Debug build and disables configuration reload for the test process. The HTTP tests start their own in-memory test hosts. The TRX report goes into the Git-ignored `TestResults/` directory.

| Test category | Cases | Main focus |
| --- | ---: | --- |
| [Functional service tests](testcases.md#functional-service-tests) | 23 | Capacity, prerequisites, duplicates, FIFO promotion, invalid drops, and enrollment history. |
| [Concurrency tests](testcases.md#concurrency-tests) | 13 | Competing registrations, repeated drops, FIFO priority under contention, and consistent state. |
| [HTTP integration tests](testcases.md#http-integration-tests) | 6 | Request validation, HTTP responses, registration URIs, and the workflow across requests. |

See [testcases.md](testcases.md) for each scenario, its expected result, and commands for running individual categories.

## Run the API

Start the API in one terminal and wait for it to report that it is listening on port `5080`. This command builds the API project as needed.

```sh
dotnet run --project src/CourseRegistration.Api -- --urls http://127.0.0.1:5080
```

## Try registration and promotion

Open a second terminal. The example assumes a fresh API process with an empty offering and one seat.

```sh
registrations=http://127.0.0.1:5080/registrations
first_learner=20000000-0000-0000-0000-000000000001
second_learner=20000000-0000-0000-0000-000000000002
ineligible_learner=20000000-0000-0000-0000-000000000004

register() {
  curl -sSi -H 'Content-Type: application/json' \
    --data "{\"learnerId\":\"$1\"}" "$registrations"
}

register "$first_learner"
register "$second_learner"
register "$second_learner"
curl -sSi -X DELETE "$registrations/$second_learner"
curl -sSi -X DELETE "$registrations/$first_learner"
curl -sSi -X DELETE "$registrations/$first_learner"
register "$first_learner"
register "$ineligible_learner"
```

| Request | Expected status and response `code` |
| --- | --- |
| Register the first learner | `201 Enrolled` |
| Register the second learner | `201 Waitlisted` |
| Register the second learner again | `200 AlreadyWaitlisted` |
| Drop the second learner while still waiting | `409 NotEnrolled`, with their waitlist position preserved |
| Drop the first learner | `200 Dropped`, with the second learner's ID in `promotedLearnerId` |
| Drop the first learner again | `409 NotEnrolled` |
| Register the first learner again after dropping | `409 PreviouslyEnrolled` |
| Register the learner with an incomplete prerequisite | `422 PrerequisiteNotMet` |

## Stop and clean up

Press `Ctrl+C` in the API terminal to stop the server and release port `5080`. Restart the API to replay the example. Each restart resets enrollment, waitlist, and drop history.

To clear the Debug build outputs, run the following command from the solution directory.

```sh
dotnet clean CourseRegistration.slnx
```

Build and test again after cleaning to generate fresh outputs. Local test reports are available in `TestResults/`.

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| No compatible SDK found | Run `dotnet --list-sdks` and check for a compatible .NET 10 SDK. |
| Restore cannot reach NuGet | Check access to `https://api.nuget.org/v3/index.json` from the machine running the restore. |
| Run reports `No such file or directory` for the executable after using `--no-build` | Use the run command above to build the API, or build successfully before reusing `--no-build`. |
| VSTest reports a communication socket permission error | Run the build and test commands in your regular terminal, where VSTest can bind a local loopback socket. |
| Port `5080` is already in use | Change the port in both the `dotnet run` command and the `registrations` URL. |
| The example returns different membership results | Restart the API before replaying the entire sequence. |

## Verification status

The .NET 10 solution built successfully. The developer ran the full .NET 10 VSTest suite and all 42 cases passed, including 23 functional, 13 concurrency, and six HTTP cases. [Verification results](docs/VerificationEvidence.md#independent-developer-vstest-run)

## Policies and evidence

The API serves one offering implicitly. Only an explicit current `Completed` prerequisite qualifies. Promotion checks waiters one at a time until the first eligible candidate and removes ineligible entries it encountered. A learner skipped before ever enrolling can register again once eligible. A former enrollee cannot enroll or waitlist again. Existing registration retries preserve current membership and queue position. The service owns state in a single process, including drop history, and resets on restart.

## Repository contents

| Category | Files |
| --- | --- |
| Application | `src/CourseRegistration.Api/` contains the API and registration service. |
| Automated tests | `tests/CourseRegistration.Tests/` contains xUnit functional, concurrency, and HTTP tests. [Test catalog](testcases.md) |
| Build configuration | `CourseRegistration.slnx`, `global.json`, the project files, and `.gitignore`. |
| Requirements and design | [Acceptance criteria](docs/RequirementsAnalysis.md), [design and API contract](docs/DesignSpecification.md), [assumptions](docs/AssumptionsAndTradeoffs.md), and [limitations](docs/LimitationsAndRisks.md). |
| Test documentation | [Test catalog](testcases.md) and [verification summary](docs/VerificationEvidence.md). |
| AI usage | [Developer-supplied AI usage record](docs/AIUsageRecord.md). |

Restore and build regenerate the Git-ignored `bin/` and `obj/` directories.
