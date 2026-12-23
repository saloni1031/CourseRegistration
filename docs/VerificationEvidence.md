# Verification evidence

## Environment and target run

On 23 December 2026, `dotnet --info` and SDK listings showed macOS Arm64 with SDKs 8.0.403, 8.0.404 and 11.0.101. No starter project or baseline suite was present. The required .NET 10 SDK and runtime were absent. SDK and NuGet download hosts failed DNS resolution in the shell. No xUnit or ASP.NET Core test host packages surfaced in the local NuGet cache.

| Check | Exit | Observed result |
| --- | --- | --- |
| `git status --short --branch` | 128 | The workspace is outside a Git repository. There is no tracked baseline to diff against. |
| `dotnet restore CourseRegistration.slnx` | 155 | The host could not find SDK 10.0.405 or a compatible installed 10.0 SDK. |
| `dotnet build CourseRegistration.slnx --no-restore` | 155 | Same SDK blocker before compilation. |
| `dotnet test CourseRegistration.slnx --no-build --logger 'trx;LogFileName=CourseRegistration.trx' --results-directory docs/evidence/tests` | 155 | Same SDK blocker before test discovery. Target test count is unknown. No TRX was generated. |
| `dotnet sln /Users/harshitsoni/Downloads/CourseRegistration/CourseRegistration.slnx list` from the temporary workspace using SDK 11 | 0 | Found both intended projects in the solution. |
| JSON, XML, Markdown link and file whitespace checks | See result | SDK configuration and project XML parsed, all 46 local link targets existed, and the per-file `git diff --no-index --check` scan reported no whitespace diagnostics. |

## Offline execution

The submitted projects still target `net10.0`. For supplemental verification, a temporary project linked the exact application source files and built them against .NET 11 with C# 14. A second temporary project linked the exact authored test source files. It used a lightweight assertion and discovery adapter plus an in-memory ASP.NET Core `IServer` to drive the real application's entry point and MVC pipeline. The offline adapter, package substitutions and compatibility project exist outside the deliverable.

| Command or run | Exit | Observed result |
| --- | --- | --- |
| External-project build with `-p:TargetFramework=net11.0` | 1 | The first invocation could not write the .NET CLI first-use sentinel. Redirected CLI and NuGet caches to temporary storage. A retry still resolved the submitted project's .NET 10 reference and host packs and failed with `NU1101`. |
| `dotnet build ApiVerification.csproj --source <temporary-directory> -p:UseSharedCompilation=false --nologo` | 0 | Separate temporary project restored from an empty local source and compiled the application with 0 warnings and 0 errors. |
| `ASPNETCORE_URLS=http://127.0.0.1:0 dotnet bin/Debug/net11.0/CourseRegistration.Api.dll` | 1 | Kestrel reached socket bind and the sandbox denied it with error 13. |
| `dotnet build runner/OfflineVerification.csproj --source <temporary-directory> -p:UseSharedCompilation=false --nologo` | 0 | Linked test cases compiled, 0 warnings and 0 errors. |
| `dotnet runner/bin/Debug/net11.0/CourseRegistration.Tests.dll`, initial run | 1 | 32 cases passed. Six HTTP cases returned framework 404 because the temporary host used the runner assembly as the application name. |
| Rebuild of temporary runner with the API assembly name passed to the host, then rerun | 0 | 38 cases passed (19 functional, 13 concurrent and 6 HTTP), 0 failed. Only the temporary adapter needed correction. |
| `dotnet runner/bin/Debug/net11.0/CourseRegistration.Tests.dll 20` | 0 | 760 case executions across 20 repetitions, 0 failed. Each repetition used fresh fixtures. |
| `TRACE_REGISTRATION=1 dotnet runner/bin/Debug/net11.0/CourseRegistration.Tests.dll 1 Lifecycle` | 0 | Logged enrollment, two waitlist entries, unchanged duplicate position, two FIFO promotions and rejection of a repeated drop. Supplemental output is retained separately. |

The offline checks exercised real application logic and MVC routing, binding and serialization, with substitutes for official xUnit assertions, discovery and test hosting. They give no evidence about official runner/package integration, the .NET 10 target build, or a live TCP demonstration. Repetition checks outcome invariants over observed schedules.

## Phase 6 review

| Surface | Evidence and review result |
| --- | --- |
| [RegistrationService.Register and Drop](../src/CourseRegistration.Api/Services/RegistrationService.cs) | One state owner serializes eligibility, capacity, uniqueness and queue decisions. Each successful transition prepares all replacement data before the state assignment. No partial business update or queue bypass found in review. |
| [Snapshot and eligibility updates](../src/CourseRegistration.Api/Services/RegistrationService.cs) | Lock scope covers fixture writes and snapshot capture. Snapshot collections are immutable. The private lock is acquired once per operation and spans no external calls or serialization. |
| [DI and response handling](../src/CourseRegistration.Api/Program.cs) · [Controller](../src/CourseRegistration.Api/Controllers/RegistrationController.cs) | A single instance is registered per host. Offline HTTP cases covered real model binding, stable codes, location generation and cross-request state. Error responses avoid exception details. |
| [Concurrency assertions](../tests/CourseRegistration.Tests/UnitTests/RegistrationConcurrencyTests.cs) | Tests gate contenders, bound waits, and assert counts, whole snapshots, FIFO and legal serialized outcomes independent of the winning thread. No production fault-injection seam was introduced. Pre-commit failure isolation was reviewed in the code. |

Traceability from AC01–AC07 to implementation and specific tests is in [RequirementsAnalysis.md](RequirementsAnalysis.md#scope-and-acceptance-traceability). No separate rubric score was assigned. The later [developer VSTest run](#independent-developer-vstest-run) completes the recorded test execution.

## Run guide follow-up

The expanded README shell snippets passed `bash -n` and the local link targets in the README and AI usage record resolved. The SDK check still listed .NET 8 and 11. This follow-up changed documentation only.

## .NET 10 launch follow-up

The user's console reported that `dotnet run --no-build` could not find the API apphost. The repository's .NET 10 restore assets pointed to a private `dotnetup` SDK installation. The default diagnostic-shell `dotnet` still listed only .NET 8 and 11.

| Check | Observed result |
| --- | --- |
| Run `dotnet --version` with the user's `dotnetup` executable | Exit 0, SDK 10.0.405. |
| `dotnet build src/CourseRegistration.Api/CourseRegistration.Api.csproj --no-restore -p:UseSharedCompilation=false --nologo` with that SDK | Exit 0. The API built for `net10.0` with 0 warnings and 0 errors. The expected apphost exists and is executable. |
| Start the rebuilt API in the diagnostic sandbox | Startup attempts produced no listener confirmation and were interrupted. The local shell startup remains for the developer to verify. |
| Solution build and official tests | The solution build reached the API output, then produced no further output and was interrupted. The process reported exit 130 and no compiler warnings or errors before cancellation. The chained test command was not reached and no TRX was generated. |

The README's first-run command now builds the API automatically. The original `--no-build` command can reuse the compiled executable.

## Single offering and enrollment history follow-up

The user chose routes with an implicit offering and clarified that a learner can hold a seat only once. The update records successful drops in the same atomic state as enrollment and waitlist changes. Tests cover rejection after direct enrollment or promotion, with or without an available seat. The HTTP workflow also checks that a waitlisted drop returns `409` and that the same waiter is subsequently promoted.

| Check on the revised implementation | Exit | Observed result |
| --- | --- | --- |
| `dotnet build CourseRegistration.slnx --no-restore --disable-build-servers -m:1 -p:UseSharedCompilation=false --nologo` | 0 | SDK 10.0.405 built both projects with zero compiler warnings and errors. Used existing restored assets and disabled runtime diagnostics in the verification shell. |
| `dotnet tests/CourseRegistration.Tests/bin/Debug/net10.0/CourseRegistration.Tests.dll -parallel none -class 'CourseRegistration.Tests.UnitTests.*' -diagnostics -xml <temporary-output>` | 0 | Official in-process xUnit 3.2.2 runner on .NET 10.0.16 passed all 36 unit and concurrency cases. Generated XML counters confirmed 36 passed and zero failed or skipped. |
| `dotnet test CourseRegistration.slnx --no-build -m:1 --logger 'trx;LogFileName=CourseRegistration.trx' --results-directory docs/evidence/tests` | 1 | VSTest failed to bind its communication socket with permission error 13. The generated TRX reported failure before executing cases and was moved to temporary storage. The default parallel command also hit a sandbox-denied MSBuild pipe. |
| In-process xUnit run filtered to `RegistrationApiTests` | 1 | The runner reported discovery and startup, then exited without a summary or XML report. Official HTTP execution remains unconfirmed. |
| Temporary .NET 11/C# 14 source-linked harness, repeated 20 times | 0 | 42 cases per run, 840 passed and 0 failed. The HTTP trace used `/registrations`, returned `409 NotEnrolled` for the waitlisted drop, then promoted that learner on a valid drop, and returned `409 PreviouslyEnrolled` on the former enrollee's next registration request. |

The earlier offline trace documents the initial route contract. Later target-runtime results are recorded below.

## Full .NET 10 xUnit run

| Check | Exit | Observed result |
| --- | --- | --- |
| `dotnet build CourseRegistration.slnx --no-restore --disable-build-servers -m:1 -p:UseSharedCompilation=false --nologo` | 0 | Verified the API and test projects with SDK 10.0.405 and previously restored assets. Zero compiler warnings and errors. |
| `dotnet test CourseRegistration.slnx --no-build -m:1 --logger 'trx;LogFileName=CourseRegistration.trx' --results-directory <temporary-directory>` | 1 | Retried VSTest. The sandbox denied its loopback socket bind with error 13. The temporary TRX recorded `Failed` with zero cases executed. |
| In-process xUnit run filtered to the HTTP lifecycle case with an 8-second host initialization timeout | 1 | Confirmed that the earlier in-process HTTP attempt stalled at application host construction. |
| Rerun of the HTTP lifecycle case with `DOTNET_hostBuilder__reloadConfigOnChange=false` | 0 | The host started and the case passed without a code or test change. |
| Full in-process xUnit run with the same setting | 0 | xUnit 3.2.2 on .NET 10.0.16 ran all 42 cases, including six HTTP cases, with zero failures, errors, and skips. Verified the counts in the generated XML, which is retained separately. |

To reproduce the successful run after building, use a compatible .NET 10 SDK and run this from the project root. The host setting disables reload-on-change for this verification process. [ASP.NET Core host configuration](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/host/generic-host#reload-config-on-change)

```sh
mkdir -p TestResults
DOTNET_EnableDiagnostics=0 DOTNET_hostBuilder__reloadConfigOnChange=false Logging__LogLevel__Default=Warning \
  dotnet tests/CourseRegistration.Tests/bin/Debug/net10.0/CourseRegistration.Tests.dll \
  -xml TestResults/CourseRegistration.xunit.xml
```

Run VSTest from a terminal where it can bind a local socket if a successful TRX is required.

```sh
DOTNET_hostBuilder__reloadConfigOnChange=false dotnet test CourseRegistration.slnx --no-build -m:1 \
  --logger 'trx;LogFileName=CourseRegistration.trx' --results-directory TestResults
```

The in-process runner produced native xUnit XML. The developer ran VSTest separately and produced the TRX below.

## Independent developer VSTest run

On 23 December 2026, the developer ran VSTest from their Mac terminal with SDK-selected .NET 10. The console reported xUnit VSTest adapter 3.1.5 on runtime 10.0.16, a duration of 2.1 seconds, and 42 passed, zero failed, zero skipped. Codex parsed the resulting TRX and confirmed that the summary recorded `Completed`, all 42 cases executed, and each individual result was `Passed`. The report is retained separately from the source tree.

| Test category | Executed | Passed |
| --- | --- | --- |
| Functional service tests | 23 | 23 |
| Concurrent service tests | 13 | 13 |
| HTTP integration tests | 6 | 6 |

The developer executed the tests outside the agent sandbox. Codex verified the report artifact separately.

## Setup guide and test catalog review

The [README](../README.md) now uses the VSTest command from the passing developer run. [testcases.md](../testcases.md) documents every service, concurrency, and HTTP case and links each scenario to its test method. A static check matched all 26 method links and their input counts to the 42 passing TRX results. It also verified 53 local document links and checked the Bash syntax of the README and catalog command blocks. The earlier VSTest run supplies the test results for this documentation-only follow-up.

## Earlier submission ZIP validation

The submission uses an explicit file list for application and test sources, solution configuration, assessment and prompt references, project documentation, and test evidence. A draft ZIP was extracted to a separate temporary directory with no build outputs or restored project assets. From that extraction:

| Check | Result |
| --- | --- |
| Archive integrity and local links | The extraction passed the ZIP integrity check. All local Markdown links resolved inside the extracted project. |
| Restore | Both projects restored successfully to a fresh package directory. This check used an existing local NuGet package cache as the source because network access is restricted in the agent sandbox. |
| Build | SDK 10.0.405 built both projects with zero warnings and errors. |
| Full in-process xUnit suite | .NET 10.0.16 ran 42 cases, with 42 passed and zero failed or skipped. |
| Cleanup | `dotnet clean CourseRegistration.slnx` removed the API executable and preserved the developer's TRX. |

The archive check separately verified the extracted source, documentation, and setup.
