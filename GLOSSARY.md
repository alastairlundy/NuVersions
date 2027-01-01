# Glossary

## Package unlisting

Requesting that a NuGet source unlist chosen versions of a package.

## Unlist action

Requesting that a NuGet server stop listing a package version. The version
stays on the server and is hidden from new installations; NuGet Gallery
unlists and does not delete. Removing a version from the server entirely is
a different action that some other NuGet servers perform, and it is not
part of this project's contract. Transport commands may still say delete
(HTTP DELETE, `dotnet nuget delete`); those are wire-level names, not
contract words.

## Unlist planning

Deciding which versions need unlisting versus are already unlisted
(existence check, listed-state partition, skip logic). It runs before each
implementation's unlist mechanism.

## Unlist plan

The ordered entries (`UnlistPlanEntry`) unlist planning produces for
requested versions, each pairing a version with an `UnlistBucket`: *to
unlist* (exists and is listed), *already unlisted* (exists but unlisted),
or *not on server* (absent from the server's metadata). Entries stay in
requested order; each bucket is a projection over those entries.

## Unlist bucket

One of the three outcomes unlist planning assigns to a requested version:
`ToUnlist` (exists and is listed), `AlreadyUnlisted` (exists but unlisted),
or `NotOnServer` (absent from the server's metadata).

## Deprecation metadata

The reasons, custom message, and alternate package a NuGet server records
for one version of a package. The version stays listed or unlisted as it
was; deprecation tells consumers the reason and the recommended
replacement. On nuget.org, setting it requires the NuGet Gallery website;
no NuGet Server API endpoint, no NuGet.Protocol write path, and no `dotnet
nuget` verb can set it.

## Deprecation state

The per-version verdict `show` reports from the server's deprecation
metadata: *deprecated* when the server serves a deprecation object for the
version, *not deprecated* when it serves none. Whether the object carries
reasons does not change the verdict. `show` reports the deprecation reasons
verbatim from the server; `legacy` means the version is no longer
maintained. In text output, a deprecated version with no reasons renders
`Deprecation=unspecified`; `unspecified` is a NuVersions render token, not
a server word.

## Unlist mechanism

An unlist mechanism is the transport-level single-version unlist inside
each public unlisting implementation: one sends HTTP unlist requests, and
the other runs `dotnet nuget delete`. The CLI's `--backend` flag selects it
for each run. It has no contract of its own.

## Version outcome

The closed result vocabulary for one version's attempt: *unlisted*,
*already unlisted*, *not on server*, *failed*, *rate limited*, or *not
attempted* (stopped before dispatch). The unlisting implementations, CLI
output, and exit codes share this vocabulary.

## Failure type

A failure type is the tool-owned closed word naming why one version's
unlist attempt failed, the analogue of a deprecation reason. NuVersions
defines the vocabulary: the members are *auth-failed*, *server-error*,
*unavailable*, *rate-limited*, and *unknown*, and unclassifiable causes
report *unknown*. A verbatim detail may accompany the type. The type is
tool-owned and never replaces or determines the version's status.

## Dry run

A run that resolves and prints the unlist plan without sending any unlist
request; exits non-zero when any requested version is not on the server.

## Failure type

A failure type is the tool-owned closed word naming why one version's
unlist attempt failed, the analogue of a deprecation reason. NuVersions
defines the vocabulary: `auth-failed`, `server-error`, `unavailable`,
`rate-limited`, `unknown`; unclassifiable causes report `unknown`. A
verbatim detail may accompany the type; the type is never a server word or
a status word.
