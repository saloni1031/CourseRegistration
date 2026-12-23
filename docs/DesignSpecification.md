# Design specification

## Service boundary

One ASP.NET Core Web API hosts a fixed offering and a small deterministic learner fixture. The two operations are registration and drop. Controllers translate HTTP input and service outcomes. A singleton registration service owns the offering and prerequisite data for the life of the process.

```mermaid
flowchart LR
    Client --> Controller[RegistrationController]
    Controller --> Service[Singleton RegistrationService]
    Service --> State[Offering state and learner prerequisite data]
```

## Data and lifecycle

The single offering is implicit in the API and has positive fixed capacity. Each known learner has a GUID and a nullable prerequisite status. An immutable offering state contains an enrolled ID set, an ordered waitlist of IDs, and a set of learners who enrolled and subsequently dropped. The available-seat count is capacity minus enrolled count.

```mermaid
stateDiagram-v2
    state "Unregistered" as Unregistered
    state "Enrolled" as Enrolled
    state "Waitlisted" as Waitlisted
    state "Previously enrolled" as PreviouslyEnrolled
    [*] --> Unregistered
    Unregistered --> Enrolled: Eligible and seat available
    Unregistered --> Waitlisted: Eligible and full
    Waitlisted --> Enrolled: Earliest currently eligible candidate
    Waitlisted --> Unregistered: Ineligible when reached during drop
    Enrolled --> PreviouslyEnrolled: Successful drop
```

Learner GUID validation and existence precede membership checks. A duplicate registration returns existing membership without changing position or re-evaluating it. A successful drop records that this learner used their enrollment, whether they took a seat directly or through promotion. Subsequent registration conflicts. A waiter removed before ever enrolling can register again if eligible. A new registration requires an explicit `Completed` prerequisite. Incomplete, absent and invalid status values are ineligible.

## Operations and HTTP

| Operation | Successful results | Invalid or rejected results |
| --- | --- | --- |
| `POST /registrations` with a JSON `learnerId` | `201 Enrolled` or `201 Waitlisted` with a `Location` identifying the learner's registration. `200 AlreadyEnrolled` or `200 AlreadyWaitlisted` for duplicates. | `409 PreviouslyEnrolled` after an enrolled learner dropped. `422 PrerequisiteNotMet` for an ineligible new registration. |
| `DELETE /registrations/{learnerId}` | `200 Dropped` with the promoted learner ID when a promotion occurs. | `409 NotEnrolled` for a known learner without a seat. A waitlisted learner retains their position. |

Both operations return `400 InvalidRequest` for malformed matched inputs and empty IDs, `404 LearnerNotFound` for well-formed unknown IDs and a sanitized `500 UnexpectedError` for unexpected exceptions. Response bodies carry a stable string `code` and nullable `promotedLearnerId`. Unmatched routes and unsupported media types use the framework's transport handling. The registration URI identifies the member operated on by DELETE.

## Atomicity and FIFO

Registration and drop share one private `System.Threading.Lock`. Inside it the service checks existence, membership, drop history, and eligibility, makes capacity or promotion decisions, and publishes a successor state. A drop checks one waiter at a time from the head and stops at the first eligible candidate or the end. It records the drop, removes the departing learner, and commits any promotion and queue changes together. The queue suffix after a promotion is preserved and its eligibility is left for future drops. On exhaustion, publish an empty waitlist and one vacant seat. The service constructs the successor state and result before the reference assignment. Preparation failures leave the prior state in place. Exceptions release the lock and propagate to HTTP error handling.

The service lock also guards the internal eligibility update and captures immutable state for inspection. Encoding HTTP responses occurs after the service call. The process can lose a reply after the commit. Repeating a request uses current membership and drop history. A repeated drop after a commit returns `NotEnrolled`.

The initial offering has an empty waitlist. Only full offerings add to it. A drop from a full offering with waiters either promotes one candidate and remains full or exhausts the queue. As a result, a free seat and a nonempty queue cannot coexist under these transitions. Enrollment, waitlist and drop history are disjoint. Each waitlist position is unique, and admission and promotion require eligibility at the decision. FIFO follows serialized insertion order. Simultaneous calls have no promised winner or HTTP arrival ordering.

## Verification

Unit tests isolate the state owner with fresh fixtures. Concurrent tests release callers together and assert capacity, uniqueness, priority and allowed serial outcomes. HTTP tests exercise request binding, result serialization, resource location and the shared state across calls. [Requirements traceability](RequirementsAnalysis.md#scope-and-acceptance-traceability) and [verification evidence](VerificationEvidence.md) track execution separately.
