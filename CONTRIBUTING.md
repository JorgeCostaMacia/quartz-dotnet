# Contributing

This repository follows the `git-workflow` skill of [agent-harness](https://github.com/JorgeCostaMacia/agent-harness). Every change enters `develop` or `main` through a pull request; nothing is committed or pushed to them directly, and the `main and develop` ruleset enforces it.

## Branches

| Branch | Starts from | Enters through | Merge method |
| --- | --- | --- | --- |
| `feature/<name>-<YYYYMMDDHHMM>` | `develop` | pull request to `develop` | squash |
| `bugfix/<name>-<YYYYMMDDHHMM>` | `develop` | pull request to `develop` | squash |
| `release/<version>` | `develop` | pull request to `develop` | squash |
| `develop` | | release pull request to `main` | merge commit |
| `hotfix/<name>-<YYYYMMDDHHMM>` | `main` | pull request to `main` | squash |
| `main` | | back-merge pull request to `develop` | merge commit |

- `main` is the default branch and holds what is released. Every pull request names its base (`gh pr create --base develop`).
- Branch names use lowercase letters, digits and `. _ - /`, and start with a letter or digit. Prefixes are only `feature`, `bugfix`, `release` and `hotfix`.
- A pull request title is a Conventional Commit (`feat: …`, `fix(scope): …`): the squash turns it into the commit on the base branch. CI checks it.
- A pull request to `main` comes only from `develop` or a `hotfix/*` branch. CI checks it.

Remote is always `origin`.

## Working on a change

```bash
git switch develop && git pull --ff-only
git switch -c feature/my-change-202606281530
git push -u origin feature/my-change-202606281530

# ... commit your work ...

gh pr create --base develop --title "feat: my change"
```

The checks pass and the pull request is squashed into `develop`. Then `git switch develop && git pull --ff-only`, and delete the local branch with `git branch -D` (after a squash, `-d` refuses it).

## Releasing

All packages share one version, the `VersionPrefix` in the root `Directory.Build.props`.

```bash
# 1. Prepare: the version bump, and the CHANGELOG.md entry when the version asks something of consumers
git switch develop && git pull --ff-only
git switch -c release/1.2.0
# bump VersionPrefix, write the entry, commit
git push -u origin release/1.2.0
gh pr create --base develop --title "chore(release): prepare v1.2.0"   # squash

# 2. Promote: develop to main, merged with a merge commit. The push to main publishes the packages to nuget.org.
gh pr create --base main --head develop --title "chore(release): v1.2.0"

# 3. Tag the merge commit on main. The tag creates the GitHub Release, its notes the tag's CHANGELOG.md section.
git switch main && git pull --ff-only
git tag -a v1.2.0 <merge-commit> --cleanup=verbatim -m "Release v1.2.0"
git push origin v1.2.0
```

A hotfix starts from `main` (`hotfix/<name>-<ts>`), bumps the patch version and enters `main` through a squashed pull request; its tag is `Hotfix v<version>`. A back-merge pull request from `main` to `develop`, merged with a merge commit, then brings it into `develop`.

## Building & testing

Packages target **.NET 10** and **.NET 11**. Build with the .NET 11 SDK, with the .NET 10 runtime installed for the `net10.0` tests.

```bash
dotnet build -c Release
dotnet test
```

Shared build settings live in the `Directory.Build.props` files: the root holds the target frameworks and the single lockstep `VersionPrefix`, and `src/` the package metadata, SourceLink and symbols; each project's `.csproj` only declares what is unique to it (`Description`, `PackageTags`).
