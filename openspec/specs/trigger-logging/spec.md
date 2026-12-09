# trigger-logging Specification

## Purpose

Defines the events that the trigger listener of JorgeCostaMacia.Quartz.Serilog logs for the transitions of a trigger, so an operator can see every firing that ran, missed or was dropped.

## Requirements

### Requirement: A skipped firing is logged
`TriggerLoggerListener` SHALL log the fixed message `TriggerSkipped` at Warning when a firing of a trigger with `OverlapPolicy.Skip` is dropped because an earlier firing still runs. The event SHALL carry `Scheduler`, `Trigger`, `TriggerGroup`, `Job`, `JobGroup`, `JobData` (the job's data with the trigger's on top), `ScheduleTime` (the firing that did not run) and the trace identifiers `AggregateId` and `CorrelationId`, read from that data as for a misfire.

#### Scenario: A dropped firing
- GIVEN the trigger `trigger-1` of the job `job-1` with its next fire time at 2026-12-09T10:00:00Z, WHEN Quartz calls `TriggerSkipped` for it, THEN one event `TriggerSkipped` is logged at Warning, with `Trigger` `trigger-1`, `Job` `job-1` and `ScheduleTime` 2026-12-09T10:00:00Z

#### Scenario: A trace seeded on the job
- GIVEN a job whose data holds a trace with a known `AggregateId` and `CorrelationId`, WHEN Quartz calls `TriggerSkipped` for its trigger, THEN the event carries that `AggregateId` and `CorrelationId`

#### Scenario: A live scheduler with an overlap
- GIVEN an in-memory scheduler with the listener attached and a job that runs 3 seconds under a trigger with `OverlapPolicy.Skip` that repeats every second, WHEN the scheduler runs for 2.5 seconds, THEN at least one `TriggerSkipped` event is logged and no `TriggerMisfired` event is logged for that trigger
