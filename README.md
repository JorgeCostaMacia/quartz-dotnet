<p align="center">
  <img src="https://raw.githubusercontent.com/JorgeCostaMacia/quartz-dotnet/main/assets/social-preview.png" width="100%" alt="quartz-dotnet" />
</p>

# quartz-dotnet

> Extensions for [Quartz.NET](https://www.quartz-scheduler.net/) — job-execution trace correlation, the clustered Postgres store with its execution history and hosted-scheduler defaults, and Serilog job and trigger listeners — each scoped to a single concern and shipped independently under `JorgeCostaMacia.Quartz.*`.

[![License](https://img.shields.io/github/license/JorgeCostaMacia/quartz-dotnet.svg)](LICENSE.txt)
[![Release](https://github.com/JorgeCostaMacia/quartz-dotnet/actions/workflows/release.yml/badge.svg?branch=main)](https://github.com/JorgeCostaMacia/quartz-dotnet/actions/workflows/release.yml)

Part of the `JorgeCostaMacia.*` family, alongside [ddd-dotnet](https://github.com/JorgeCostaMacia/ddd-dotnet) (DDD building blocks), [serilog-dotnet](https://github.com/JorgeCostaMacia/serilog-dotnet) (the Serilog baseline), [bus-dotnet](https://github.com/JorgeCostaMacia/bus-dotnet) (messaging) and [http-dotnet](https://github.com/JorgeCostaMacia/http-dotnet) (ASP.NET Core).

An independent project: it builds on Quartz.NET through its own extension points (extension methods on the builders and options Quartz hands the host, and its listener interfaces) and is not affiliated with the Quartz.NET project.

## Requirements

A project on **.NET 10** or **.NET 11**. To build this repository, see [CONTRIBUTING.md](CONTRIBUTING.md).

## Packages

| Package | What it does |
| --- | --- |
| [JorgeCostaMacia.Quartz](https://www.nuget.org/packages/JorgeCostaMacia.Quartz/) | `JobTrace` — idempotent AggregateId/CorrelationId correlation on the Quartz execution context — plus `WithPostgresDefaults()`, a clustered Postgres store configuration, and `WithDefaults()` for its execution history and its hosted scheduler. |
| [JorgeCostaMacia.Quartz.Serilog](https://www.nuget.org/packages/JorgeCostaMacia.Quartz.Serilog/) | Quartz job/trigger log listeners — fixed low-cardinality messages, everything variable in the log context. |

## Upgrading

What each version asks of you, when it asks anything, and what it changes are in [CHANGELOG.md](CHANGELOG.md). Every run on `main` that makes no release also publishes a prerelease, `X.Y.Z-dev.<run>`, to try a change before its release; depend only on the stable versions. The runs go one at a time: after quick merges, only the last one publishes, and its prerelease has the changes of the ones before.

## Contact

- [LinkedIn](https://www.linkedin.com/in/jorge-costa-macia-842817164/)
- [GitHub](https://github.com/JorgeCostaMacia/)
- [Bitbucket](https://bitbucket.org/jorgecostamacia/)
