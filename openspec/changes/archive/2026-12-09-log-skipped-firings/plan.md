---
name: "log-skipped-firings"
description: "The trigger listener logs a firing that OverlapPolicy.Skip drops, as TriggerSkipped at Warning."
created_at: "2026-12-09T13:48:02Z"
story: "none"

created_by:
  tool: "Claude Code"
  model:
    name: "Claude Opus"
    version: "5.5"
    reasoning_effort: "medium"

implemented_by:
  tool: "Claude Code"
  model:
    name: "Claude Opus"
    version: "5.5"
    reasoning_effort: "medium"
last_implementation_at: "2026-12-09T14:55:19Z"
---

# Log the firings that the overlap policy skips

## Goal

Quartz 4 drops a firing of a trigger with `OverlapPolicy.Skip` when an earlier firing still runs, and tells the trigger listeners through `TriggerSkipped`. `TriggerLoggerListener` does not implement it, so a firing that never ran leaves no event, although its summary says that it logs every trigger transition. An operator who looks for why a job did not run finds the answer in the log.

## Decisions

- Warning, not Error: the application chose `Skip`, so a dropped firing is expected, but it says that the job runs longer than its interval. A misfire stays at Error.
- The event carries the same data as `TriggerMisfired` (the scheduler, trigger, job, merged data and trace), and `ScheduleTime` is the trigger's `NextFireTimeUtc`, the firing that did not run, which Quartz documents for this call. The property names are those that a firing already uses.
- The misfire and the skip share one private method for the data and the push, so the two events cannot drift.
- Out of scope: the job listener (Quartz calls no job listener for a skipped firing) and any change to the other events.

## Phases

### Phase 1: Log TriggerSkipped

The listener logs every dropped firing, and the README and the class summary list the event.

**Contracts**

```csharp
// JorgeCostaMacia.Quartz.Serilog.Infrastructure.TriggerLoggerListener (public, already exists)
public ValueTask TriggerSkipped(ITrigger trigger, IScheduler scheduler, CancellationToken cancellationToken = default);
```

```text
// log event
TriggerSkipped (Warning): Scheduler, Trigger, TriggerGroup, Job, JobGroup, JobData, ScheduleTime, AggregateId, CorrelationId
```

**Tests**

- `TriggerLoggerListenerTests` (unit): the event, its level and its data; a trace seeded on the job.
- `TriggerLoggerListenerIntegrationTests` (in-memory scheduler): a real overlap with `OverlapPolicy.Skip` logs `TriggerSkipped`, and not `TriggerMisfired`.

- [x] Implement `TriggerSkipped` in `TriggerLoggerListener`, with the misfire's data in one shared method (copy the pattern of `TriggerMisfired`).
- [x] Add the unit tests, after `TriggerMisfired_WithATraceOnTheJob_LogsThatTrace` in `TriggerLoggerListenerTests`.
- [x] Add the integration test, after the misfire test in `TriggerLoggerListenerIntegrationTests`.
- [x] List `TriggerSkipped` in the class summary and the Quartz.Serilog README (`AGENTS.md` lists no events, so it does not change).
- [x] Run the build, the format check and the tests, and fix what fails.

## Next step

None: phase 1 is the last phase, and the change is archived.
