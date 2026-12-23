# Assumptions and tradeoffs

The user authorized proceeding through all phases following the Phase 1 review. The proposal supplies the policy choices below. Separate human reasoning and independent verification remain pending.

| Assumption or choice | Source and rationale | Alternative and risk |
| --- | --- | --- |
| One implicit offering with positive capacity | Assessment scope and user clarification. Routes identify the learner within the only offering. Capacity is validated when the service is created and seats are derived from membership. | An offering ID would be useful for choosing between offerings. |
| Explicit `Completed` is required | Master prompt fallback. Check the current value when registering and promoting. Missing and invalid values fail closed. | A rules engine or external prerequisite dependency adds policy and integration beyond the slice. |
| Remove ineligible candidates encountered in a drop | The assessment allows a documented skip or retain policy. Removal keeps the scanned prefix deterministic and lets restored learners register again. | Retention keeps original priority but can trigger repeated scans and requires a policy for existing vacancies. |
| Duplicate requests report current membership | Current membership takes precedence over changed eligibility for duplicates. Eligibility changes do not by themselves drop an enrollee or change order. | Re-evaluation on duplicates can make responses diverge from current membership or introduce implicit removal. |
| One in-memory Web API and shared lock | The master prompt favors the .NET 10 Web API fallback. Singleton ownership gives one serialization boundary for the compound operations. | A CLI is smaller. Database transactions and cross-process coordination require infrastructure outside the fallback. |
| Immutable successor state and FIFO by insertion order | The prior state stays intact through preparation. Immutable membership data can be captured without exposing live mutability. | In-place edits save allocations but would require careful failure recovery. A long queue makes drop scans and queue copies more expensive. |
| One enrollment per learner | User clarification. After a direct enrollee or promoted learner drops, registration conflicts for the life of the in-memory offering. Being skipped on the waitlist does not consume the enrollment. | Keeping drop history after restart would require persistent storage. |
| Drop is for whoever currently has a seat | The assessment requires dropping an enrolled learner. A waitlisted learner receives `NotEnrolled` and keeps their position. | Waitlist cancellation would need an explicit policy and operation. |
