# Test cases and coverage

The suite exercises the one-offering workflow at three levels. The developer's .NET 10 VSTest run passed all 42 cases with zero failures and zero skips. Each row below links to its test method. The **Cases** column counts parameterized inputs separately, as VSTest does. A single case can send several requests or check several outcomes. [Verification details](docs/VerificationEvidence.md#independent-developer-vstest-run)

| Category | Cases | What it verifies |
| --- | ---: | --- |
| [Functional service tests](#functional-service-tests) | 23 | Capacity, validation, eligibility, duplicate prevention, FIFO promotion, one enrollment per learner, and state preservation. |
| [Concurrency tests](#concurrency-tests) | 13 | Capacity and membership invariants when registration, drop, eligibility updates, and state reads overlap. |
| [HTTP integration tests](#http-integration-tests) | 6 | Routes, request binding, status and JSON response codes, the `Location` header, and state carried between requests. |
| **Total** | **42** | |

## Run the tests

Follow [Build and test](README.md#build-and-test) for the full suite and TRX report. After a successful build, run the following command from the project directory to select only the concurrency cases.

```sh
DOTNET_hostBuilder__reloadConfigOnChange=false dotnet test CourseRegistration.slnx --no-build -m:1 \
  --filter 'FullyQualifiedName~RegistrationConcurrencyTests'
```

Use `RegistrationServiceTests` or `RegistrationApiTests` in the filter to select the other categories. Service cases start with a fresh in-memory fixture. HTTP cases use `WebApplicationFactory` to start a fresh application host inside the test process. The suite starts its own hosts where needed. [Service fixture](tests/CourseRegistration.Tests/RegistrationFixture.cs#L12) · [HTTP test host](tests/CourseRegistration.Tests/IntegrationTests/RegistrationApiTests.cs#L19)

## Functional service tests

These tests call the service directly and inspect both the operation result and stored state where relevant.

| Test | Cases | Scenario and expected result |
| --- | ---: | --- |
| [Fill available seats through the last seat](tests/CourseRegistration.Tests/UnitTests/RegistrationServiceTests.cs#L12) | 2 | Capacities 1 and 3. Every eligible learner enrolls until the limit, the free-seat count falls correctly, and the waitlist stays empty. |
| [Full offering and duplicate requests](tests/CourseRegistration.Tests/UnitTests/RegistrationServiceTests.cs#L26) | 1 | A full offering appends two eligible waiters. Retrying an enrolled learner or a waiter returns the existing-membership code and preserves enrollment and queue order. |
| [Incomplete, missing, or invalid prerequisite](tests/CourseRegistration.Tests/UnitTests/RegistrationServiceTests.cs#L49) | 6 | Each of `NotCompleted`, `null`, and an undefined value is tried with a seat open and with the offering full. All return `PrerequisiteNotMet` and leave state unchanged. |
| [Duplicate after eligibility changes](tests/CourseRegistration.Tests/UnitTests/RegistrationServiceTests.cs#L66) | 1 | An enrollee and a waiter lose eligibility. Their duplicate requests still return `AlreadyEnrolled` and `AlreadyWaitlisted`, with no state change. |
| [FIFO across sequential drops](tests/CourseRegistration.Tests/UnitTests/RegistrationServiceTests.cs#L81) | 1 | Two waiters are promoted in order across two drops. The last enrollee can then drop with an empty queue, freeing one seat. |
| [Skip ineligible waiters and preserve the suffix](tests/CourseRegistration.Tests/UnitTests/RegistrationServiceTests.cs#L102) | 1 | Two ineligible waiters precede the first eligible candidate. The drop removes that prefix, promotes the eligible candidate, and preserves later positions, including a later ineligible waiter. A skipped learner who regains eligibility rejoins at the tail. |
| [All waiters are ineligible](tests/CourseRegistration.Tests/UnitTests/RegistrationServiceTests.cs#L127) | 1 | A drop empties the ineligible queue, reports no promotion, and frees one seat. Another eligible learner can take it. |
| [Eligibility restored before promotion](tests/CourseRegistration.Tests/UnitTests/RegistrationServiceTests.cs#L147) | 1 | A learner who became ineligible while waiting is promoted when they regain eligibility before the drop. |
| [Invalid or unknown learner ID](tests/CourseRegistration.Tests/UnitTests/RegistrationServiceTests.cs#L159) | 1 | Both operations reject an empty GUID and a well-formed unknown GUID with distinct results. Neither changes state. |
| [Waitlisted, never enrolled, or already dropped caller](tests/CourseRegistration.Tests/UnitTests/RegistrationServiceTests.cs#L179) | 1 | Each invalid drop returns `NotEnrolled`. A waiter keeps their position, and retrying a successful drop makes no second promotion. |
| [Second enrollment is rejected](tests/CourseRegistration.Tests/UnitTests/RegistrationServiceTests.cs#L203) | 4 | A former enrollee tries again after direct enrollment or promotion, each with an open seat and with a full offering. All return `PreviouslyEnrolled`, preserving the current state and drop history. |
| [Snapshot remains stable after a drop](tests/CourseRegistration.Tests/UnitTests/RegistrationServiceTests.cs#L233) | 1 | A captured snapshot retains its original enrollment, queue, and history after later operations cause a promotion. A new snapshot reflects the changes. |
| [Invalid capacity](tests/CourseRegistration.Tests/UnitTests/RegistrationServiceTests.cs#L252) | 2 | Capacities zero and negative one are rejected at service construction. |
| **Total** | **23** | |

## Concurrency tests

Each race uses the same service instance for its participants. [`RaceAsync`](tests/CourseRegistration.Tests/UnitTests/RegistrationConcurrencyTests.cs#L247) puts the operations behind a `TaskCompletionSource` start gate, releases the gate with asynchronous continuations, and waits for completion with a 10-second timeout. A gated start lets operations contend for the shared lock. The assertions accept either valid ordering where the winner depends on scheduling.

The shared invariant checks verify that enrollment stays within capacity, free seats match the enrollment count, waitlist IDs stay unique, and the enrollment, waitlist, and drop-history sets do not overlap. A nonempty waitlist also implies a full offering. [Fixture invariants](tests/CourseRegistration.Tests/RegistrationFixture.cs#L16) · [How the lock works](docs/DesignSpecification.md#atomicity-and-fifo)

| Test | Cases | Race and expected result |
| --- | ---: | --- |
| [Two learners compete for the last seat](tests/CourseRegistration.Tests/UnitTests/RegistrationConcurrencyTests.cs#L10) | 1 | Exactly one enrolls and the other waits. State agrees with both results, whichever learner wins. |
| [Duplicate registration under contention](tests/CourseRegistration.Tests/UnitTests/RegistrationConcurrencyTests.cs#L28) | 2 | Two requests for one learner race with a seat open and with the offering full. Only one creates membership. In the full case an existing waiter keeps priority. |
| [Mixed-eligibility requests for several seats](tests/CourseRegistration.Tests/UnitTests/RegistrationConcurrencyTests.cs#L58) | 1 | Eight eligible learners and one ineligible learner compete for three seats. Three enroll, five wait, and the ineligible learner is rejected. Later drops promote according to the captured waitlist order. |
| [Two drops for the same enrollee](tests/CourseRegistration.Tests/UnitTests/RegistrationConcurrencyTests.cs#L87) | 1 | One drop promotes the first waiter. The other returns `NotEnrolled`. The later waiter stays queued. |
| [Two valid drops race alongside an invalid drop](tests/CourseRegistration.Tests/UnitTests/RegistrationConcurrencyTests.cs#L106) | 3 | There are 0, 1, or 3 waiters. The valid drops promote as many distinct earliest candidates as possible, up to two. The unknown learner's drop has no effect and any unpromoted suffix is preserved. |
| [New registration races with promotion](tests/CourseRegistration.Tests/UnitTests/RegistrationConcurrencyTests.cs#L128) | 1 | A drop skips an ineligible waiter at the front and promotes the next eligible waiter. The newcomer joins the waitlist without taking the freed seat. |
| [Waiter's retry races with their promotion](tests/CourseRegistration.Tests/UnitTests/RegistrationConcurrencyTests.cs#L146) | 1 | The retry returns `AlreadyWaitlisted` or `AlreadyEnrolled` depending on order. The final state has one enrollment and no duplicate queue entry. |
| [An enrollee's retry races with their drop](tests/CourseRegistration.Tests/UnitTests/RegistrationConcurrencyTests.cs#L162) | 1 | The retry returns `AlreadyEnrolled` or `PreviouslyEnrolled`. The learner ends up in drop history with no seat. |
| [Prerequisite update races with promotion](tests/CourseRegistration.Tests/UnitTests/RegistrationConcurrencyTests.cs#L179) | 1 | If eligibility is removed first, the candidate is skipped and the seat remains open. If the drop runs first, the candidate is promoted and stays enrolled. |
| [State read races with a drop](tests/CourseRegistration.Tests/UnitTests/RegistrationConcurrencyTests.cs#L209) | 1 | The captured snapshot shows the complete membership before the drop or the complete membership after promotion. |
| **Total** | **13** | |

## HTTP integration tests

These cases send requests through the ASP.NET Core pipeline. The shared response assertion checks the HTTP status, JSON `code`, and `promotedLearnerId`, which is null when no promotion occurs.

| Test | Cases | Scenario and expected result |
| --- | ---: | --- |
| [Registration and promotion lifecycle](tests/CourseRegistration.Tests/IntegrationTests/RegistrationApiTests.cs#L17) | 1 | Enroll the first learner and waitlist two others. Check the registration URI in `Location`, duplicate waitlist handling, and rejection of a waitlisted learner's drop. Drop the enrollee and check promotion of the first waiter. Verify repeat drop rejection, rejection of re-enrollment, and promotion of the remaining waiter on the next drop. |
| [Invalid POST body](tests/CourseRegistration.Tests/IntegrationTests/RegistrationApiTests.cs#L63) | 4 | Malformed JSON, an empty object, JSON `null`, and an invalid learner GUID each return `400 InvalidRequest`. An eligible learner can still take the seat after each rejected request. |
| [Invalid register and drop requests](tests/CourseRegistration.Tests/IntegrationTests/RegistrationApiTests.cs#L78) | 1 | A malformed DELETE learner ID returns `400`, an unknown learner returns `404` for POST and DELETE, an ineligible learner returns `422`, and drop before enrollment returns `409`. A subsequent eligible request still enrolls. |
| **Total** | **6** | |

## Coverage scope

The concurrency cases check service behavior within one process. HTTP cases exercise routing, binding, and response behavior separately. The race tests check invariants for the schedules that execute. Multi-process coordination, persistence across restarts, and load or throughput benchmarks are outside this assessment slice. [Acceptance criteria mapping](docs/RequirementsAnalysis.md#scope-and-acceptance-traceability) · [Limitations](docs/LimitationsAndRisks.md)
