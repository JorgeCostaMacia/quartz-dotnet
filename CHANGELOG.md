# Changelog

Every released version, newest first. Each entry starts with what a consumer of these packages has to do, when there is something, then lists every change that reaches them. Changes to the docs, CI, tests or build alone are not listed. Up to 10.5.0, an entry listed only what to act on, and versions with nothing to act on were not listed.

## [10.7.1](https://github.com/JorgeCostaMacia/quartz-dotnet/compare/v10.7.0...v10.7.1) (2026-12-09)


### Fixed

* **deps:** bump Serilog to 4.4.2, Serilog.Extensions.Logging to 11.0.1 and Microsoft.Extensions.* to 11.0.1 and 10.0.16 ([#25](https://github.com/JorgeCostaMacia/quartz-dotnet/issues/25)) ([b597113](https://github.com/JorgeCostaMacia/quartz-dotnet/commit/b597113cffcc66c0dd949e087e8031e1cbd34d5f))

## [10.7.0](https://github.com/JorgeCostaMacia/quartz-dotnet/compare/v10.6.0...v10.7.0) (2026-12-09)


### Added

* log a firing that the overlap policy skips, as TriggerSkipped ([a84a417](https://github.com/JorgeCostaMacia/quartz-dotnet/commit/a84a4178aa3f6064ebd003eb97e5b42e595f9bec))


### Fixed

* correct the JobTrace docs on where a trace is minted ([a84a417](https://github.com/JorgeCostaMacia/quartz-dotnet/commit/a84a4178aa3f6064ebd003eb97e5b42e595f9bec))

## [10.6.0](https://github.com/JorgeCostaMacia/quartz-dotnet/compare/v10.5.1...v10.6.0) (2026-12-05)

`JobData` in the log events of the listeners is now an object, one property per key, where it was a list of `{Key, Value}` pairs. A query, a dashboard or an alert that read the list reads `JobData.<key>` now.

The trace identifiers that the listeners add to the data of a firing are now text. A job that read them with a cast reads them with `JobTrace.GetOrCreate(context)`, `Get<Guid>` or `GetString`.

`AddSerilogContext()` is obsolete and goes in the next major. Replace it, with the `q.AddJobListener<JobsLoggerListener>()` and `q.AddTriggerListener<TriggerLoggerListener>()` calls, by `q.AddSerilogListeners()` inside `AddQuartz`.


### Added

* attach the Serilog listeners with AddSerilogListeners on the Quartz builder, and make AddSerilogContext obsolete ([aca41ca](https://github.com/JorgeCostaMacia/quartz-dotnet/commit/aca41ca477ff54a7af0e9b564c82ed6965935354))
* make the trace keys public, and add JobTrace.Read and JobTrace.Put ([aca41ca](https://github.com/JorgeCostaMacia/quartz-dotnet/commit/aca41ca477ff54a7af0e9b564c82ed6965935354))


### Fixed

* keep the trace identifiers as text and never replace a value in the job data ([aca41ca](https://github.com/JorgeCostaMacia/quartz-dotnet/commit/aca41ca477ff54a7af0e9b564c82ed6965935354))
* log the trace of a misfired trigger with the job's data ([aca41ca](https://github.com/JorgeCostaMacia/quartz-dotnet/commit/aca41ca477ff54a7af0e9b564c82ed6965935354))
* reject a blank argument or a schema with a trailing dot in WithPostgresDefaults ([aca41ca](https://github.com/JorgeCostaMacia/quartz-dotnet/commit/aca41ca477ff54a7af0e9b564c82ed6965935354))
* write JobData as an object, one property per key, so a search can filter on it ([aca41ca](https://github.com/JorgeCostaMacia/quartz-dotnet/commit/aca41ca477ff54a7af0e9b564c82ed6965935354))

## [10.5.1](https://github.com/JorgeCostaMacia/quartz-dotnet/compare/v10.5.0...v10.5.1) (2026-12-03)


### Fixed

* **deps:** reference the packages of each target's own .NET ([#12](https://github.com/JorgeCostaMacia/quartz-dotnet/issues/12)) ([062ef62](https://github.com/JorgeCostaMacia/quartz-dotnet/commit/062ef6222cc44de10f2e153b5a7eb5c523f665ef))

## 10.5.0

Built on Quartz 4.9, with Quartz's own .NET 11 assembly for the `net11.0` target. The API of these packages does not change.

Run Quartz's `database/migrations/4.9/add_fired_trigger_occurrence_postgres.sql` on every store before the first 4.9 node starts its scheduler: a 4.9 node refuses to start without it. Run it while the old nodes are up, because they never use its columns, and then roll the nodes. `WithPostgresDefaults` turns the execution history on, so also run `add_trigger_status_postgres.sql` and `add_execution_due_delay_origin_postgres.sql`: without them the start fails too. `add_misfire_history_trigger_index_postgres.sql` is recommended. A store created from Quartz 4.9's `database/tables` script already has all of them.

Check the behaviour changes of Quartz 4.8 and 4.9: a clustered node that shuts down cleanly deletes its scheduler-state row; a firing recovered after a crash or a shutdown runs at its original time and is never a misfire; disposing a container, `ServiceProvider.Dispose()` included, shuts down every scheduler it built; an execution history store that cannot be built stops the application from starting; a continuation whose chain of parents leads back to it is refused at the call with `JobPersistenceException`; and two calendars that differ only in their time zone are no longer equal. Quartz's migration guide has each one, from 4.7 to 4.8 and from 4.8 to 4.9.

## 10.4.0

Every package now targets .NET 11 as well as .NET 10. Nothing to change: NuGet picks the assembly of your runtime. Quartz stays at 4.7.2.

## 10.3.0

Built on Quartz 4.7, which validates one more column on start, `triggers.fixed_delay`. Run Quartz's `database/migrations/4.7/add_trigger_fixed_delay` on every store before the first 4.7 node starts its scheduler; a node still on 4.6 keeps running on a migrated store.

## 10.2.0

`JorgeCostaMacia.Quartz` and `JorgeCostaMacia.Quartz.Serilog` continue here from shared-net, with the same ids and namespaces and the code of 10.1.5: bump the version, nothing else changes.
