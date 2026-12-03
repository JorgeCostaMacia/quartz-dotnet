# Changelog

Every released version, newest first. Each entry starts with what a consumer of these packages has to do, when there is something, then lists every change that reaches them. Changes to the docs, CI, tests or build alone are not listed. Up to 10.5.0, an entry listed only what to act on, and versions with nothing to act on were not listed.

## [10.6.0](https://github.com/JorgeCostaMacia/quartz-dotnet/compare/v10.5.0...v10.6.0) (2026-12-03)


### Added

* build on Quartz 4.9.2, with its net11.0 assembly ([#4](https://github.com/JorgeCostaMacia/quartz-dotnet/issues/4)) ([c20e028](https://github.com/JorgeCostaMacia/quartz-dotnet/commit/c20e0288af21940e963afdb48e1e1dddbe26334d))
* move to git-workflow, target .NET 11 as well as .NET 10, and bring the CI to the ddd-dotnet set ([#1](https://github.com/JorgeCostaMacia/quartz-dotnet/issues/1)) ([3165d53](https://github.com/JorgeCostaMacia/quartz-dotnet/commit/3165d534ff1c8f2a2f226d684dfe3b9e8b91378e))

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
