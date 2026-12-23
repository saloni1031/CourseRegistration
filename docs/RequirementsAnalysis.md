# Phase 1 requirements and review proposal

**Status** · The user authorized all phases after receiving the Phase 1 proposal. The current contract uses one implicit offering and one enrollment per learner, as clarified in review. The baseline section records the original environment. [Design specification](DesignSpecification.md)

## Sources and baseline

- Read both pages of the assessment PDF and the developer's working instructions. The PDF governs assessment scope and acceptance.
- The PDF names `Course-Registration-Rubric-Score.md`. Workspace searches found neither that scorecard nor an alternate rubric. Traceability below uses the PDF's seven numbered criteria. Rubric mapping remains pending.
- No assessment starter, solution, project, test suite, `global.json`, or applicable `AGENTS.md` surfaced in the workspace searches. The similarly named `DotNetAPICourse-main.zip` contains staged tutorial projects and showed no matching assessment materials. `git status --short --branch` exited 128 in `Downloads` because it is outside a Git repository. Models, interfaces, dependencies, persistence, DI lifetimes, tests and concurrency conventions therefore have no local starter baseline to inspect. Restore, build and test had no project to target.
- `dotnet --info` exited 0 on macOS Arm64. SDKs 8.0.403, 8.0.404 and 11.0.101 and ASP.NET Core/.NET runtimes for 8 and 11 are installed. The proposed .NET 10 SDK and runtimes are absent. Microsoft lists an Arm64 SDK 10.0.405 with runtime 10.0.16 and C# 14. [Microsoft .NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) · [.NET 10 SDK download and compatibility](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)
- Published compatibility supports an xUnit v3 candidate and a 10.x `Microsoft.AspNetCore.Mvc.Testing` candidate targeting `net10.0`. Verify exact pins, runner and transitive dependencies with restore, build and test in Phase 3. The current evidence is documentation and package metadata. [xUnit v3 package metadata](https://www.nuget.org/packages/xunit.v3/3.2.2) · [ASP.NET Core test package metadata](https://www.nuget.org/packages/Microsoft.AspNetCore.Mvc.Testing/10.0.16) · [ASP.NET Core integration testing](https://learn.microsoft.com/en-us/aspnet/core/test/integration-tests?view=aspnetcore-10.0)

**Source alignment.** The PDF permits either a small in-memory service or CLI when the starter is absent and leaves prerequisite details and skip/retain policy to the candidate. The master prompt supplies proposed defaults. The PDF calls for a focused concurrency test where practical when a concurrent starter exists. A web-service fallback introduces concurrent requests of its own, which warrants focused concurrency tests. No conflict surfaced between the available sources. An assessment starter or scorecard, if supplied, will trigger a review of this proposal before scaffolding.

## Scope and acceptance traceability

One offering with fixed capacity, learner registration, prerequisite validation, FIFO waitlisting, drop and promotion, with clear outcomes and consistent state. Exclusions include frontend, catalog, payments, identity, multiple terms, grade or prerequisite administration, waitlist cancellation, notifications, background work, deployment and new data infrastructure. Deliver one runnable service, focused tests, a proportionate design specification, setup instructions, limits and AI-use evidence.

The revised .NET 10 solution builds, and all 42 cases passed in both the in-process xUnit run and the independent developer VSTest run. [Verification evidence](VerificationEvidence.md#independent-developer-vstest-run)

| PDF criterion | Requirement | Implementation | Test evidence and status |
| --- | --- | --- | --- |
| AC01 | Enroll an eligible learner when a seat is available | [RegistrationService.Register](../src/CourseRegistration.Api/Services/RegistrationService.cs#L27) | `Register_WhenSeatsAreAvailable_EnrolsThroughLastSeat` passed with .NET 10 at capacities one and three. |
| AC02 | Waitlist an eligible learner once when full and allow at most one enrollment | [RegistrationService.Register](../src/CourseRegistration.Api/Services/RegistrationService.cs#L27) | Duplicate checks and `Register_WhenLearnerWasEnrolledAndDropped_RejectsRegardlessOfCapacity` passed with .NET 10. |
| AC03 | A valid drop promotes the earliest eligible waiting learner | [RegistrationService.Drop](../src/CourseRegistration.Api/Services/RegistrationService.cs#L69) | Sequential FIFO and ineligible-prefix removal tests passed with .NET 10. |
| AC04 | Ineligible learners neither enroll nor promote and the skip/retain policy is consistent | [RegistrationService.IsEligible](../src/CourseRegistration.Api/Services/RegistrationService.cs#L137) shared by registration and drop | Invalid prerequisite and all-waiters-ineligible tests passed with .NET 10. |
| AC05 | Invalid requests and repeated drops return clear results and preserve state | [RegistrationService](../src/CourseRegistration.Api/Services/RegistrationService.cs) and [RegistrationController](../src/CourseRegistration.Api/Controllers/RegistrationController.cs) | Service and HTTP tests for invalid requests and rejected drops passed with .NET 10. |
| AC06 | Cover required behaviors with focused tests and preserve applicable concurrency guarantees | [Unit](../tests/CourseRegistration.Tests/UnitTests/RegistrationServiceTests.cs), [concurrent](../tests/CourseRegistration.Tests/UnitTests/RegistrationConcurrencyTests.cs) and [HTTP](../tests/CourseRegistration.Tests/IntegrationTests/RegistrationApiTests.cs) tests | All 23 functional, 13 concurrency, and six HTTP cases passed on .NET 10. [Verification results](VerificationEvidence.md#independent-developer-vstest-run) |
| AC07 | Record real AI prompts, suggestions, human decisions and verification | [Developer-supplied conversation notes](AIUsageRecord.md) and [verification evidence](VerificationEvidence.md). The original development record is retained separately. | The conversation notes preserve the supplied prompts and replies. The verification evidence documents the developer’s test run. |

## Architecture and API

An ASP.NET Core Web API on .NET 10 LTS and C# 14 uses built-in DI. One thin registration controller uses a singleton `RegistrationService` that owns the only offering's in-memory state and synchronization. Each test or test host starts with fresh, fixed fixtures. The controller validates input shape and maps typed outcomes to HTTP. The state owner validates existence and enforces eligibility, membership, capacity and queue rules.

- The layout under `CourseRegistration/` has `CourseRegistration.slnx`, `global.json`, `README.md`, `.gitignore`, `src/CourseRegistration.Api`, `tests/CourseRegistration.Tests` and `docs`. The singleton service doubles as the in-memory state owner, so a separate repository layer is unnecessary for this design.
- A learner has a stable ID and current prerequisite status. The implicit offering has positive capacity, an enrollment set, an ordered waitlist and a set of former enrollees who dropped. Queue position follows collection order. Available seats equal capacity minus enrollment count.
- `POST /registrations` accepts a learner ID. New enrollment or waitlist membership returns `201` with a registration URI. Existing membership returns `200 AlreadyEnrolled` or `200 AlreadyWaitlisted`. A former enrollee returns `409 PreviouslyEnrolled`.
- `DELETE /registrations/{learnerId}` drops an enrolled learner and returns `200 Dropped` with the promoted learner ID when applicable. A known learner without a seat returns `409 NotEnrolled`, preserving any waitlist position. Use `400 InvalidRequest` for malformed or empty IDs/body, `404 LearnerNotFound` for a well-formed unknown ID, `422 PrerequisiteNotMet` for a new ineligible registration, and sanitized `500 UnexpectedError` for unexpected failures.

## Eligibility and lifecycle

| Decision | Recommendation and rationale | Alternative and tradeoff |
| --- | --- | --- |
| Eligibility | Only an explicit current `Completed` prerequisite grants eligibility. `NotCompleted`, missing, and invalid values fail closed. Check at initial registration and promotion against the same authoritative data. Use controlled test fixtures for status changes. | External lookup or a production edit endpoint adds failure modes and scope. |
| Ineligible waitlist entries | Remove each encountered ineligible entry as part of a successful drop. Stop at the first eligible candidate and preserve the untouched suffix. A removed learner who becomes eligible can register again at the tail if full. | Retaining skipped entries preserves original position if eligibility returns but needs repeated scans and a future-promotion policy. The PDF permits either documented choice. |
| Duplicates and changed eligibility | After ID validation, report current membership before rechecking eligibility for a registration request. An enrolled learner stays enrolled until drop. A waitlisted learner keeps position until promotion evaluation. | Rejecting duplicates based on new status makes the response diverge from current membership. Automatic withdrawal would introduce a new state transition. |
| Prior enrollment and capacity | A learner who held a seat and dropped cannot register again. A waiter who never held a seat can reapply if removed and later eligible. Capacity must be positive. | In-memory history resets with the offering at restart. |

An unregistered learner who passes validation and eligibility enrolls if a seat is available or joins the FIFO tail if full. Waitlisted learners can be promoted or skipped during another learner's drop. Invalid or repeated requests preserve state. A successful drop records the former enrollee and checks waiters one at a time, stopping at the first eligible candidate or queue exhaustion. It removes only the ineligible prefix and the promoted learner, preserving the unevaluated suffix.

The main invariants are bounded capacity, unique membership per learner, no overlap between enrollment and waitlist, eligibility at admission or promotion, preserved FIFO order, and no intermediate or partial updates visible to readers. With positive fixed capacity and an initially empty queue, a nonempty queue implies a full offering. Registration adds queue entries only at capacity, and drop either fills the freed seat or exhausts the queue. This is how enrolling into an available seat preserves waitlist priority.

## Proposed concurrency and failure handling

Use one private `System.Threading.Lock` on the singleton state owner. It covers existence checks against mutable data, duplicate checks, authoritative eligibility reads and test-only fixture updates, capacity, enqueue order, the entire drop/promotion and snapshot capture. Parse input before taking the lock. Construct a complete next state and result before publishing the new state reference within the lock. Either enrollment or drop can fail during preparation with the prior state intact. A synchronous eligibility evaluation error aborts the operation and preserves the queue, including any ineligible entries inspected earlier in that operation. The lock releases on exceptions. Serialize responses after releasing it. [C# lock semantics](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/statements/lock)

Copying affected collections before publication is simple to verify for a bounded in-memory feature and costs time and memory proportional to the affected state. A lock with in-place mutations would need explicit rollback or proof that each commit step cannot fail. Per-request locks, concurrent collections alone and separate locks per collection leave the cross-collection invariants unprotected. The lock protects only one process. All state resets on restart.

FIFO is successful insertion order inside the shared lock. Tests that require exact order arrange the order explicitly. Competing requests can legitimately produce different winners. A caller can lose a response after commit. A retry observes current membership and drop history. The synchronous commit completes once dispatched and has no mid-commit cancellation.

| Master scenarios | Interleaving and shared state | Protection and valid outcome | Planned verification |
| --- | --- | --- | --- |
| C01, C04, C06 | Concurrent admissions see the same seat count, including mixed eligibility | The lock serializes count and eligibility with the commit. One winner for the last seat, eligible remainder waitlisted, capacity respected and ineligible learners unchanged. | Gate last-seat contenders and several-seat/mixed-status inputs. Assert cardinality and invariants. |
| C02, C03, C05 | Requests repeat a learner or contend for queue positions | Check both memberships before appending, serialize insertion, leave the original position intact. | Duplicate enrollment and waitlist races. Waitlist contenders are unique and later promotion follows captured queue order. |
| C07–C11 | Drops compete for the same enrollment, candidates or free seats | Validate enrolled membership and scan/publish together. A duplicate or invalid drop changes nothing. Each valid drop promotes up to one learner exactly once. | Coordinate same/different learner drops. Cover one waiting learner, empty queue and an invalid competing drop. |
| C12–C16 | Registration or retries race with drop, queue cleanup or promotion | Operations observe whole states. The earliest eligible waiter retains priority. Registration racing with the same learner's drop cannot create another enrollment. | Race a newcomer, a promoted learner's retry and an enrolled learner's retry against drops. |
| C17–C18 | Eligibility changes or reads overlap a commit | Fixture changes use the same lock. A read sees one complete snapshot and cannot mutate owned state. | Exercise status changes around the promotion boundary and immutable snapshots at service level. Reassess if a new read surface appears. |
| C19–C20 | Failure or cancellation interrupts a request | Prepare before publication. Operational failure differs from a valid ineligibility decision. Once dispatched, a synchronous commit completes atomically. | Verify pre-commit failure if a natural seam exists without a test-only abstraction in production. Verify cancellation at the dispatch boundary if exposed. |
| C21–C22 | A timed-out client retries after a successful drop | The result reflects current membership. A later registration cannot create a new enrollment, so the older drop cannot target a second enrollment within the in-memory offering. | Test repeated drops and enforce the no-repeat enrollment rule under races. |

## Test, documentation and implementation plan

- Functional cases include available, last and full capacity, invalid capacity, every prerequisite status, duplicate position, invalid learner IDs and rejection of a second enrollment. Drop cases include waitlisted callers, repeated drops, direct and promoted enrollees dropping, and ineligible waitlist prefixes. Check unchanged state on failure and preserved suffix entries after promotion.
- Use fresh xUnit fixtures, explicit assertions on results and state, and gate-based concurrency tests with bounded timeouts and no arbitrary sleeps. Assert outcomes permitted by serialization when a race winner is unspecified. Use focused `WebApplicationFactory` tests for binding, HTTP mappings, singleton behavior and a multi-request promotion workflow. Repeated race tests provide evidence alongside code and invariant review.
- Keep the requirements, design, assumptions, verification summary, limitations, and a concise `README.md` with reproducible setup and an example. Test commands write generated reports to the ignored `TestResults/` directory. The verification summary records test names and actual results.

| Phase | Planned work and exit check | Budget |
| --- | --- | --- |
| 1 | Inspect materials and environment. Produce traceability, review proposals and AI usage record. | 45 min |
| 2 | Resolve policy and API decisions. Formalize architecture, lifecycle, failure behavior and diagrams. Obtain design approval. | 45 min |
| 3 | Confirm SDK availability. Set up the approved solution, dependencies, DI and fixtures. Restore and build. | 30 min |
| 4 | Implement registration, drop, atomic promotion and result mapping. | 90 min |
| 5 | Add and run functional, invariant, concurrency and HTTP tests. Investigate failures. | 105 min |
| 6 | Review logic, atomicity, DI, stale eligibility, mutable state exposure and test quality. Escalate material changes. | 40 min |
| 7 | Clean restore/build/test, TRX, demo, review diff and close traceability gaps. | 45 min |
| 8 | Finalize reproducible deliverables, risks and human verification status. | 45 min |

Total planned effort is 7 hours 25 minutes. SDK provisioning and review wait time may affect the schedule. Future evidence will record commands, exits, warnings, failures, fixes and test counts. The developer's independent verification and final sign-off require their own evidence.

## Phase 1 review questions

1. Is there a starter project or a copy of `Course-Registration-Rubric-Score.md` outside this workspace? If so, supply it so the proposal can be checked against the authoritative materials.
2. Do you approve the proposed `Completed`-only rule, removal of ineligible candidates encountered during promotion, tail re-entry and duplicate responses based on current membership?
3. Do you approve the .NET 10 Web API fallback in `CourseRegistration/`, the single-process in-memory constraint, singleton lock and atomic publication strategy, the proposed HTTP contract and the implementation sequence? The approved stack requires an Arm64 .NET 10 SDK before its local build can be verified.
