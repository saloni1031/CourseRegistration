# Limitations and risks

- **Persistence and topology.** The offering, demo learners, memberships and drop history live in one process. Restart resets the fixture and its one-enrollment history. Independent API processes would have independent state.
- **Ordering.** Concurrent callers are ordered by successful insertion under the shared lock. Request arrival and thread scheduling can yield different eligible winners. The waitlist scan and immutable copies have a cost that grows with queue length.
- **Retries.** A client can lose the response after a commit. A repeat drop returns `NotEnrolled` once the original drop succeeds. The API reports the current outcome and supplies no idempotency token.
- **Eligibility changes.** Existing enrollees stay enrolled until they drop. Waitlisted learners are rechecked when reached during promotion. Prerequisite changes are exercised with service fixtures. Learner data and prerequisite administration are outside the public API.
- **Scope.** This is an assessment fixture with no identity integration, cancellation of waitlist entries, catalog, terms, deployment or background workflows.
- **Verification.** The .NET 10 build and all 42 cases passed. The developer's independent VSTest run produced a passing TRX. The separate scorecard named in the assessment was unavailable. [Verification evidence](VerificationEvidence.md#independent-developer-vstest-run)
