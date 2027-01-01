# NuVersions (formerly PreReleaseDelist)

A CLI to show how a NuGet package's versions are listed on a NuGet server, and to unlist versions of the package.

[![NuGet latest version](https://img.shields.io/nuget/v/NuVersions.svg)][nuget]
[![NuGet downloads](https://img.shields.io/nuget/dt/NuVersions.svg)][nuget]
[![GitHub license](https://img.shields.io/github/license/alastairlundy/NuVersions.svg)][license]
[![OpenSSF Scorecard](https://api.scorecard.dev/projects/github.com/alastairlundy/NuVersions/badge)][scorecard]
[![OpenSSF Best Practices](https://www.bestpractices.dev/projects/15971/badge)](https://www.bestpractices.dev/projects/15971)

[nuget]: https://www.nuget.org/packages/NuVersions/
[license]: LICENSE
[scorecard]: https://api.scorecard.dev/projects/github.com/alastairlundy/NuVersions

## Features

- Show every version of a NuGet package together with whether each one is listed or unlisted, and whether it is deprecated and why (`show`).
- Unlist specific versions of a NuGet package by name, pre-release and stable versions alike (`unlist`).
- Unlist all pre-release versions of a package in one go (`unlist --unlist-all`).
- Distinguishes a version that is already unlisted from a version the server has never heard of, so a mistyped version string is reported as a failure rather than a silent success.
- Preview an unlist with `--dry-run`. No delete request is sent and no API key is required.
- Machine-readable stdout with `--output json`, plus a small documented exit-code contract for CI.
- Reports why an unlist attempt failed, with a closed failure type in text and JSON output and the verbatim server or SDK detail on stderr; `--verbose` lifts the truncation caps so bounded text prints in full.
- Configure NuGet API Key and Server URL via environment variables.

> **Renamed from PrereleaseDelist:** the `prerelease-delist` tool is now `nuversions`, with today's unlist behaviour available as `nuversions unlist`. The environment variable prefix is now `NUVERSIONS_`, the old `NUGET_*` generic fallbacks are unchanged, and `show` is the first sibling command. See the `0.3.0` entry in the [changelog](CHANGELOG.md).

## Installation

NuVersions ships through two distribution channels.

### The `dotnet tool` package (primary)

The primary distribution is the `dotnet tool` package on NuGet:

```bash
dotnet tool install --global NuVersions
```

After installing, the `nuversions` command will be available on your PATH.

#### Prerequisites
- The [.NET 10 Runtime](https://dotnet.microsoft.com/download/dotnet/10.0), required by the `dotnet tool` channel.
- A .NET SDK on the host, but only for the `sdk` backend (`--backend sdk`), which drives SDK tooling that packaging cannot bundle. The standalone binaries below cannot remove this requirement.

This channel runs both backends (`http` and `sdk`) and serves musl/Alpine users, since no standalone `linux-musl-*` binary is published.

### Standalone binaries (GitHub Releases)

Self-contained, single-file binaries are attached to each GitHub Release for exactly six RIDs:

`win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, `osx-x64`, `osx-arm64`

- **No .NET installation is required.** These binaries run the HTTP backend out of the box.
- The `sdk` backend still requires a host .NET SDK installation, which packaging cannot change; use the `dotnet tool` channel with an SDK installed if you need `--backend sdk`.
- Each release ships SHA-256 checksums: one checksum file per artefact plus a combined `sha256.txt` listing every pair, verifiable with `sha256sum -c`.
- musl/Alpine users are served by the `dotnet tool` channel; no `linux-musl-*` RID is built.

### Build

```bash
dotnet build -c Release
```

### Trim and Native AOT compatibility

NuVersions is **not trimming-safe or Native AOT compatible**, due to its use of
[NuGet.Protocol](https://learn.microsoft.com/en-us/nuget/reference/nuget-client-sdk):

- NuGet.Protocol marks several code paths this tool exercises (V3 service index parsing, repository signature resources, plugin serialization) with `[RequiresUnreferencedCode]`, because they deserialize JSON via the reflection-based Newtonsoft.Json library. The reflection makes the code paths unverifiable for the trimmer and the Native AOT compiler, so trimmed or AOT-published builds produce IL2026/IL2104/IL3053 warnings and may fail at runtime.
- NuVersions' own code avoids reflection-based serialization (the `--output json` NDJSON (Newline delimited JSON) output uses System.Text.Json source generation), so nothing on the tool's side contributes to these warnings.

Both distribution channels avoid the problem by design. The `dotnet tool` package is framework-dependent (never trimmed), and the standalone GitHub Release binaries are self-contained, untrimmed JIT builds. This may be revisited if a future NuGet.Protocol release removes the Newtonsoft.Json dependency.

## Usage

The `nuversions` command has subcommands, one per operation.

```text
nuversions [subcommand] [options]
```

| Subcommand | Reads or writes | What it does                                                                               |
|------------|-----------------|--------------------------------------------------------------------------------------------|
| `show`     | read-only       | Print every version of a package with whether it is listed or unlisted, plus its deprecation verdict. No API key needed. |
| `unlist`   | write           | Unlist specified versions, or all pre-release versions, of a package.                      |

Running `nuversions` with no subcommand prints the command hierarchy.

### Shared options

| Name           | Type             | Required | Default                               | Description                                                                                                                                                               |
|----------------|------------------|----------|---------------------------------------|---------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| `--package-id` | string           | yes      | none                                  | The ID of the package, e.g. `MyPackage`.                                                                                                                                  |
| `--server-url` | string           | no       | `https://api.nuget.org/v3/index.json` | The NuGet server's V3 service index URL. Useful for third-party NuGet servers. Falls back to the `NUVERSIONS_NuGetServerUrl` or `NUGET_SERVER_URL` environment variables. |
| `--output`     | `text` \| `json` | no       | `text`                                | Output format for stdout: human-readable text, or newline-delimited JSON (one object per version). `show` in text mode may also print one deprecation hint line on stderr (see [`show`](#show)).  |
| `--verbose`    | boolean          | no       | `false`                               | Lifts both truncation caps, so bounded text prints in full and the `...` marker never appears. Output formats and exit codes are unchanged. See [Truncation](#truncation). |

### `show`

Prints every version the server knows for the package, including unlisted versions, with one status word per version and a trailing deprecation segment where the server records one:

```text
Version=1.0.0 Status=listed
Version=1.0.1 Status=unlisted Deprecation=legacy,critical-bugs
Version=1.0.2 Status=listed Deprecation=unspecified
```

- `listed`: the server lists the version in search results.
- `unlisted`: the server knows the version but does not list it.
- `Deprecation=<reasons>`: the version is deprecated. The value is the server's reason words, verbatim and comma-joined in served order. nuget.org records three: `legacy` (the package version is no longer maintained), `critical-bugs`, and `other`. A not-deprecated version gets no `Deprecation=` segment at all, so its line is byte-identical to what earlier releases printed.
- `Deprecation=unspecified`: the server serves a deprecation object that carries no reasons. The version is deprecated and the reason is unstated.

> The nuget.org reason words are not a closed set. Another feed may serve different words, and `show` quotes whatever it gets without validating any of them. `unspecified` is the one NuVersions render token, not a server word; a not-deprecated version carries no `Deprecation=` segment rather than a placeholder word.

The output is sorted by version, ascending. `show` is a pure read. It sends no delete request
and needs no API key. It exits `0` when the package exists, `1` when a feed-side error occurs,
and `2` when the package does not exist on the server.

Deprecation arrives on a second pass. After the version enumeration, `show` reads deprecation
metadata for exactly those versions through NuGet.Protocol's metadata resource, served from the
registration catalog pages with NuGet.Protocol's own page batching. NuVersions adds no retry and
does not reduce the request count. A failure on either pass reports the same way: one diagnostic
on stderr, exit `1`, and no version lines.

When a deprecated version carries a custom deprecation message, text mode finishes with one hint
line on stderr, never on stdout:

```text
A deprecated version has a custom deprecation message; rerun with --output json --verbose for the full deprecation record.
```

The message and the alternate package never render in text; `--output json` carries both, with the message bounded at 5000 characters unless `--verbose` is set (see [Truncation](#truncation)).

To unlist a version, use `unlist` with that version. The `show` statuses are deliberately
different from the `unlist` statuses: `show` describes the current state; `unlist` describes the
attempt it just made.

### `unlist`

```bash
nuversions unlist --package-id "MyPackage" --api-key "myApiKey" "1.0.0-alpha.1" "1.0.0-alpha.2"
```

| Name                   | Type             | Required                            | Default                               | Description                                                                                                                                                                                                                                                                                                                                                                                                         |
|------------------------|------------------|-------------------------------------|---------------------------------------|---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| `versions` (argument)  | string[]         | Yes (unless `--unlist-all` is used) | none                                  | One or more version strings to unlist, passed positionally. There is no `--versions` option. Only version strings starting with a digit are considered; others are ignored, except a token starting with `-`, which is rejected as an unknown option (see [Exit codes](#exit-codes)). Pre-release and stable versions are both accepted; to unlist every pre-release version at once, see `--unlist-all`. |
| `--package-id`         | string           | Yes                                 | none                                  | The ID of the package to unlist versions of, e.g. `MyPackage`.                                                                                                                                                                                                                                                                                                                                                      |
| `--api-key`            | string           | Yes*                                | none                                  | The NuGet API key to authenticate with. If omitted, the CLI falls back to the `NUVERSIONS_NuGetApiKey` or `NUGET_API_KEY` environment variables.                                                                                                                                                                                                                                                                    |
| `--server-url`         | string           | No                                  | `https://api.nuget.org/v3/index.json` | The NuGet server's V3 service index URL. Useful for third-party NuGet servers. Falls back to the `NUVERSIONS_NuGetServerUrl` or `NUGET_SERVER_URL` environment variables.                                                                                                                                                                                                                                           |
| `--unlist-all`         | boolean          | No                                  | `false`                               | Unlist all pre-release versions of the package instead of the explicitly listed `versions`. Pre-release means any version with a release label (`1.0.0-beta`) **or** any stable `0.x` version (Major == 0), matching semver's initial-development range.                                                                                                                                                           |
| `--use-strict-parsing` | boolean          | No                                  | `true`                                | When `true`, an invalid version string causes an error. When `false`, invalid version strings are silently skipped.                                                                                                                                                                                                                                                                                                 |
| `--backend`            | `http` \| `sdk`  | No                                  | `http`                                | Which unlisting backend to use: the V3 `http` API, or the .NET SDK's package deprecation/unlist support (`sdk`).                                                                                                                                                                                                                                                                                                    |
| `--non-interactive`    | boolean          | No                                  | `false`                               | Print one machine-friendly `Version=<version> Status=<kebab-case>` line per version on stdout, with `FailureType=<type>` appended on failed and rate-limited lines, and exit non-zero if any version failed. Useful in CI.                                                                                                                                                                                                                                                                |
| `--dry-run`            | boolean          | No                                  | `false`                               | Print the unlist plan without sending any delete request. Works without an API key. Exits only with `0`, `1`, or `2`. See [Dry runs](#dry-runs).                                                                                                                                                                                                                                                                   |
| `--output`             | `text` \| `json` | No                                  | `text`                                | Output format for stdout: human-readable text, or newline-delimited JSON (one object per version). stderr is unaffected in both modes.                                                                                                                                                                                                                                                                              |
| `--verbose`           | boolean          | No                                  | `false`                               | Lifts both truncation caps, so bounded text prints in full and the `...` marker never appears. Output formats and exit codes are unchanged. See [Truncation](#truncation).                                                                                                                                                                                                                                                                                                            |

\* Required either on the command line or via environment variable (see [Configuration](#configuration) below), except under `--dry-run`, where no API key is needed at all.

### Unlisting backends: `http` vs `sdk`

| Aspect                    | `http` (default)                                                                                                                                                                                                                                                                                                                                    | `sdk`                                                                                                                                                                                                                                                                                                                                                            |
|---------------------------|-----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| Mechanism                 | HTTP `DELETE` on the server's resolved PackagePublish endpoint (`X-NuGet-ApiKey` header).                                                                                                                                                                                                                                                           | One `dotnet nuget delete` process per version.                                                                                                                                                                                                                                                                                                                                   |
| Host .NET SDK             | Not required.                                                                                                                                                                                                                                                                                                                                       | Required: the backend drives SDK tooling that packaging cannot bundle. The standalone binaries therefore can only run this backend if a .NET SDK is installed on the host; otherwise use the `dotnet tool` channel.                                                                                                                                                               |
| API key handling          | Sent only in the HTTP request header.                                                                                                                                                                                                                                                                                                               | Passed to `dotnet nuget delete` through the child process's `NUGET_API_KEY` environment variable, which the NuGet CLI reads when `--api-key` is omitted, so the key never appears on the command line and is invisible in process listings.                                                                                        |
| Rate-limit detection      | Authoritative, by HTTP status code (`429`).                                                                                                                                                                                                                                                                                                         | Best-effort: a non-zero exit whose output matches a rate-limit pattern. Wording varies between servers and SDK versions, so detection is inherently unreliable; numeric status codes are matched only in HTTP-status contexts, so version numbers and URL ports are not misread.                                                                                                         |
| Distinguishing outcomes   | A `404` counts as `already-unlisted` only when the service index advertised the `PackagePublish/2.0.0` endpoint the request actually went to; a `404` from the fallback route stays `failed`.                                                                                                                                                        | Unclassifiable outcomes report `failed` rather than guessing. Server and SDK wording varies, so confidence is limited overall.                                                                                                                                                                                                                                                    |
| Shared behavior           | Argument validation, the package-existence and listed-state checks, `--unlist-all` and `--dry-run` behavior, the fail-fast rule on rate limiting, the status vocabulary, exit codes, and `--non-interactive`/`--output` rendering are identical for both backends: differences exist only in the per-version transport.                                 | Both backends share one run body, so everything not listed above behaves identically.                                                                                                                                                                                                                                                                                    |

Failure-type detection differs by backend. The `http` backend derives failure types from the status code it receives (401 and 403 as `auth-failed`, 5xx as `server-error`, 429 as `rate-limited`) and from transport faults (`unavailable`). The `sdk` backend has no status code to read, so it matches wording in the child process output instead. That matching is best-effort for every failure type. Wording varies between servers and SDK versions, so a cause the patterns do not match reports `unknown`. The [failure types](#failure-types) table carries no confidence column, and exit codes stay keyed to the version's status rather than its failure type.

### Unlist version states

Every `unlist` run resolves each requested version to exactly one member of a closed status vocabulary. The same kebab-case word appears in `--non-interactive` lines, in `--output json` payloads, and in the exit-code mapping:

| State                                   | `--non-interactive` output | JSON `status`      | Exit code contribution |
|-----------------------------------------|----------------------------|--------------------|------------------------|
| Listed on the server (now unlisted)     | `Status=unlisted`          | `unlisted`         | 0                      |
| On the server but already unlisted      | `Status=already-unlisted`  | `already-unlisted` | 0                      |
| Not known to the server at all          | `Status=not-on-server`     | `not-on-server`    | 1                      |
| Unlist attempt failed                   | `Status=failed FailureType=<type>` | `failed`           | 1                      |
| Server rate-limited the run             | `Status=rate-limited FailureType=rate-limited` | `rate-limited`     | 3                      |
| Not attempted; the run stopped first   | `Status=not-attempted`     | `not-attempted`    | 4                      |

> **Status renames:** the unlist vocabulary was `delisted`/`already-delisted` under the
> `prerelease-delist` name; the same two states are `unlisted`/`already-unlisted` now, matching
> nuget.org's terminology. The all-pre-release option is now `--unlist-all` (was `--delist-all`).

A version the server has never heard of, a typo or a version that was never published, is reported as a failure (`not-on-server`), not as "already unlisted". Versions that do need unlisting are still processed, so one bad entry in a batch does not prevent the rest from being unlisted.

### Failure types

A `failed` or `rate-limited` outcome also names why the attempt failed. The name is a failure type, a closed word NuVersions defines itself rather than taking from the server, like a deprecation reason for a failed attempt. It never replaces or determines the status. Text lines append `FailureType=<type>` after `Status=...`, and `--output json` lines carry the same word as `failureType`. The other four statuses carry no type, so their lines render as before and their JSON `failureType` and `failureMessage` are JSON `null`. Exit codes stay keyed to the status rather than the type; `failed` exits `1` and `rate-limited` exits `3`.

| Failure type     | Text rendering             | JSON rendering                    | What it names                                                                                             |
|------------------|----------------------------|-----------------------------------|-----------------------------------------------------------------------------------------------------------|
| `auth-failed`    | `FailureType=auth-failed`  | `"failureType":"auth-failed"`     | The server rejected the attempt for missing or invalid credentials (HTTP `401` or `403`).                 |
| `server-error`   | `FailureType=server-error` | `"failureType":"server-error"`    | The server faulted while handling the request (HTTP `5xx`).                                                |
| `unavailable`    | `FailureType=unavailable`  | `"failureType":"unavailable"`     | The server could not be reached or could not serve the request, for example a connection, DNS, or timeout fault. |
| `rate-limited`   | `FailureType=rate-limited` | `"failureType":"rate-limited"`    | The server throttled the attempt (HTTP `429`).                                                             |
| `unknown`        | `FailureType=unknown`      | `"failureType":"unknown"`         | The cause does not classify into any of the other families.                                               |

The attempt's verbatim detail prints in one attributed stderr entry per `failed` or `rate-limited` version. The detail is the HTTP status line plus response body, the child process output (or its exit-code fallback), or an exception message when no response or process output exists. Embedded newlines are preserved:

```text
Failure detail for package 'MyPackage' version 1.0.0-alpha.1: HTTP 401 Unauthorized
The API key is invalid or expired.
```

The detail value is cut at 2000 characters and gets the marker `...` when it does not fit; the attribution prefix is added afterward. The JSON `failureMessage` field carries the same detail and is never truncated, at any length. See [Truncation](#truncation).

### Dry runs

`--dry-run` resolves and prints the *unlist plan* without sending any delete request. Network reads still happen; nothing is written.

Each requested version lands in one of three buckets, printed as `Version=<version> Bucket=<bucket>`:

| Bucket             | Meaning                                                                         |
|--------------------|---------------------------------------------------------------------------------|
| `would-unlist`     | The version exists and is listed, so a real run would unlist it.                  |
| `already-unlisted` | The version exists but is unlisted.                                             |
| `not-on-server`    | The server has no record of the version (a typo, or a version never published). |

Exit is bucket-aware: `0` only when every requested version exists on the server, `1` when any version is `not-on-server`, and `2` when the package itself does not exist on the server. Dry runs exit only with `0`, `1`, or `2`, never `3` or `4`.

A dry run does not require an API key. Delete requests are the only credential-bearing path, and a dry run sends none. With `--output json`, each plan line is a JSON object using the same closed status vocabulary and the same five-key set as every other `unlist` line, with both failure keys JSON `null` because a dry run dispatches no attempt. A `would-unlist` version renders as `not-attempted`, because the delete attempt is never made.

```bash
nuversions unlist --package-id "MyPackage" --dry-run "1.0.0-alpha.1" "1.0.0-alpha.2"
```

```text
Version=1.0.0-alpha.1 Bucket=would-unlist
Version=1.0.0-alpha.2 Bucket=already-unlisted
```

### JSON output

`--output json` switches stdout to newline-delimited JSON (NDJSON), one object per requested version in a fixed field order, with no envelope and no array wrapper. `unlist` lines carry exactly five fields, in this order: `package`, `version`, `status`, `failureType`, `failureMessage`. Both failure keys are the explicit JSON `null` whenever the outcome carries no failure data, so every `unlist` line carries the same key set. This is the rule `show` already applies to its null deprecation field.

```json
{"package":"MyPackage","version":"1.0.0-alpha.1","status":"unlisted","failureType":null,"failureMessage":null}
{"package":"MyPackage","version":"1.0.0-alpha.2","status":"failed","failureType":"auth-failed","failureMessage":"The API key is invalid or expired."}
```

`show` lines keep their four-field shape. They carry the same first three fields plus `deprecation`, after `status`:

```json
{"package":"MyPackage","version":"1.0.0","status":"listed","deprecation":{"reasons":["legacy"],"message":null,"alternatePackage":null}}
{"package":"MyPackage","version":"1.0.1","status":"listed","deprecation":null}
```

- `package`: the package id exactly as supplied to the run.
- `version`: the normalised version string.
- `status`: a kebab-case member of the subcommand's status vocabulary in [Unlist version states](#unlist-version-states) or in [`show`](#show). `show` reports the listed/unlisted facts; `unlist` reports what its attempt did.
- `failureType` (`unlist` only): a kebab-case member of the [failure-type vocabulary](#failure-types) on `failed` and `rate-limited` outcomes, JSON `null` on every other outcome.
- `failureMessage` (`unlist` only): the verbatim failure detail on those same outcomes, JSON `null` otherwise. It is never truncated, at any length.
- `deprecation` (`show` only): the explicit JSON `null` when the version is not deprecated, otherwise an object with `reasons` (the server's reason words, verbatim), `message` (the server's custom deprecation message, or `null`), and `alternatePackage` (the recommended replacement as an `id`/`range` object, or `null`). Every `show` line carries the key, so the key set never varies.

The key style is mixed on purpose. `package`, `version`, `status`, and `deprecation` are lowercase; `failureType` and `failureMessage` are camelCase; the deprecation subtree is camelCase as well (`reasons`, `message`, `alternatePackage`, `id`, `range`).

stderr is unchanged by this mode. Every error and diagnostic still prints there as human-readable text. In all modes, results, summaries, dry-run plans, and `show` listings print to stdout; errors and diagnostics print to stderr; the API key is never written to any stream. When both are set, `--output json` takes precedence over `--non-interactive` for stdout.

### Truncation

Two free-text values are bounded by default, so a long server message stays a predictable size in captured logs:

| Stream | Bounded value                                                                              | Cap            |
|--------|--------------------------------------------------------------------------------------------|----------------|
| stderr | The failure-detail value in the attributed stderr entry `unlist` prints for each `failed` or `rate-limited` version | 2000 characters |
| stdout | The `message` field of `show`'s JSON deprecation record                                    | 5000 characters |

A value that fits its cap prints unchanged. A value that does not is cut at the cap and gets the literal marker `...`. `--verbose`, declared by both subcommands, lifts both caps entirely, so nothing is cut and the marker never appears. The JSON `failureMessage` field is exempt and carries the full failure detail at any length. Output formats and exit codes are unchanged.

### Exit codes

The CLI exits only with these codes:

| Code  | Meaning                                                                                                                                                                                                                                                                                                                                                                   |
|-------|---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| `0`   | Success: every requested version was unlisted or was already unlisted. For `show`, the package exists and every version's state was reported.                                                                                                                                                                                                                           |
| `1`   | At least one version failed, including a version the server does not have (`not-on-server`); also command-line errors the argument parser rejects (see below).                                                                                                                                                                                                            |
| `2`   | Validation failure detected by the CLI itself: an unknown option, an empty `--package-id`, an invalid `--backend` or `--output` value, no version strings without `--unlist-all`, a missing API key on a real run, a package that does not exist on the server, or an invalid version string under strict parsing. For `show`, the package does not exist on the server. |
| `3`   | The server rate-limited the run; the run stopped fail-fast and reported the results so far.                                                                                                                                                                                                                                                                               |
| `4`   | The run was cancelled; the remaining versions were not attempted.                                                                                                                                                                                                                                                                                                         |
| `130` | Interrupted with Ctrl-C.                                                                                                                                                                                                                                                                                                                                                  |

Command lines that the argument parser rejects outright, a missing required option such as `--package-id` or an option missing its value, never reach that validation. The parser writes its message to stderr and the process exits `1` without contacting the server. An unknown option is a different case. The parser hands it to the `versions` position, where the CLI detects it, writes `Error: Unrecognized option: '--typo'.` to stderr and exits `2`. A typo-ed option is never silently dropped as a non-version string.

When a run produces more than one of these codes, the most severe wins: `3` beats `4`, which beats `1`, which beats `0`. `unlist --dry-run` reuses `0`, `1`, and `2` only.

### Environment variables

The CLI enables DotMake command-line directives, so you can set environment variables inline for a single run using the DotMake `[env:...]` directive:

```bash
nuversions unlist --package-id "MyPackage" --api-key "myApiKey" [env:NuGetServerUrl=https://my-server/api/v3/index.json]
```

### Configuration

Options can also be satisfied from environment variables instead of the command line. Precedence is: explicit `--api-key`/`--server-url` command-line options first, then `NUVERSIONS_`-prefixed environment variables, then generic `NUGET_*` environment variables, then built-in defaults.

| Option         | `NUVERSIONS_` env var       | Generic env var    |
|----------------|-----------------------------|--------------------|
| `--api-key`    | `NUVERSIONS_NuGetApiKey`    | `NUGET_API_KEY`    |
| `--server-url` | `NUVERSIONS_NuGetServerUrl` | `NUGET_SERVER_URL` |

```bash
# bash
export NUGET_API_KEY="myApiKey"
export NUGET_SERVER_URL="https://api.nuget.org/v3/index.json"
```

```powershell
# PowerShell
$env:NUGET_API_KEY = "myApiKey"
$env:NUGET_SERVER_URL = "https://api.nuget.org/v3/index.json"
```

The `--api-key` lookup order is therefore: `--api-key` option → `NUVERSIONS_NuGetApiKey` → `NUGET_API_KEY` → error (the CLI exits with a message if no key is found). If neither server-URL variable is set, the CLI falls back to `https://api.nuget.org/v3/index.json`.

### Examples

Show how every version of a package is listed, stable and pre-release, listed and unlisted:

```bash
nuversions show --package-id "MyPackage"
```

Unlist specific versions of a package (any pre-release or stable version):

```bash
nuversions unlist --package-id "MyPackage" --api-key "myApiKey" "1.0.0-alpha.1" "1.0.0-alpha.2"
```

Unlist a broken or vulnerable stable release. Stable versions are unlisted the same way:

```bash
nuversions unlist --package-id "MyPackage" --api-key "myApiKey" "1.4.2"
```

Unlist all pre-release versions of a package. Stable `0.x` versions count as pre-release, so they
are unlisted too:

```bash
nuversions unlist --package-id "MyPackage" --unlist-all true --api-key "myApiKey"
```

Unlist from a third-party NuGet server:

```bash
nuversions unlist --package-id "MyPackage" --api-key "myApiKey" --server-url "https://my-server/api/v3/index.json" "2.0.0-beta.4"
```

Use the .NET SDK backend instead of the HTTP API:

```bash
nuversions unlist --package-id "MyPackage" --api-key "myApiKey" --backend sdk "1.2.0-pre.1"
```

Run non-interactively (e.g. in CI), turning on lenient version parsing:

```bash
nuversions unlist --package-id "MyPackage" --api-key "myApiKey" --non-interactive true --use-strict-parsing false "0.9.0-beta" "1.0.0"
```

Preview what an unlist would do, with no API key and no delete request:

```bash
nuversions unlist --package-id "MyPackage" --dry-run "1.0.0-alpha.1" "1.0.0-alpha.2"
```

Emit newline-delimited JSON on stdout for machine consumption:

```bash
nuversions show --package-id "MyPackage" --output json
nuversions unlist --package-id "MyPackage" --api-key "myApiKey" --output json "1.0.0-alpha.1"
```

## Unlisting and deprecation

Unlisting hides a version from search and from the nuget.org package details page. Existing consumers can still restore it, and unlisting tells them nothing by itself. Deprecation metadata triggers the warnings in `dotnet list package --deprecated` and IDE package managers, and `show` reports each version's deprecation verdict and reasons (see [`show`](#show)).

NuVersions has no deprecation command, deliberately. Unlike unlisting, deprecation has no supported write path. It is not in the [NuGet Server API](https://learn.microsoft.com/en-us/nuget/api/overview), NuGet.Protocol can only read deprecation metadata (not set it), and the `dotnet nuget` CLI has no deprecate verb. Deprecation can currently only be set manually on the [nuget.org website](https://learn.microsoft.com/en-us/nuget/nuget-org/deprecate-packages). If you are unlisting a vulnerable or broken release, deprecate the version there so consumers get the reason, then use NuVersions to unlist it programmatically.

## Out of scope

`show` reports listing state and deprecation only. It does not report vulnerability advisories, even though the registration metadata serves them beside deprecation metadata. Advisories are open-ended data (GitHub Advisory IDs and aliases, unbounded per version) that cannot fit the closed status words, the fixed NDJSON field set, or the text-line format. The maintainer considering an unlist of a vulnerable release typically already knows the advisories. See [ADR 0001](docs/adr/0001-no-advisory-reporting.md) for the recorded trade-off.

## Rate limits

NuGet.org's NuGet server implementation has an API rate limit for unlisting packages of [**250 package versions per hour**](https://learn.microsoft.com/en-gb/nuget/api/rate-limits) per API Key.

Third party NuGet servers may have their own rate limits. Please check your NuGet server's documentation for more information.

When the server rate-limits the run, this CLI **fails fast**. It stops sending further delete requests, reports the results collected so far (versions not yet attempted are reported as `not-attempted`), and exits with code `3`. It does not retry and does not wait for the rate-limit window to reset. Rerun once the window has elapsed. Rate-limit detection is authoritative by HTTP status code on the `http` backend and best-effort on the `sdk` backend.

## License

The CLI project is licensed under the GNU GPL v3.0 or later. See the [LICENSE](LICENSE) file for details.

The library powering the CLI's NuGet-related functionality is licensed under the GNU LGPL v3.0 or later.
