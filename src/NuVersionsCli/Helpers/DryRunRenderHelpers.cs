/*
    NuVersions
    Copyright (C) 2026 Alastair Lundy

    This program is free software: you can redistribute it and/or modify
    it under the terms of the GNU General Public License as published by
    the Free Software Foundation, either version 3 of the License, or
     any later version.

    This program is distributed in the hope that it will be useful,
    but WITHOUT ANY WARRANTY; without even the implied warranty of
    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
    GNU General Public License for more details.

    You should have received a copy of the GNU General Public License
    along with this program.  If not, see <https://www.gnu.org/licenses/>.
 */

namespace NuVersionsCli.Helpers;

/// <summary>
/// Maps planner buckets to the text and status tokens a dry run prints.
/// </summary>
/// <remarks>
/// Every <see cref="UnlistBucket"/> member has an explicit arm. The catch-all arms throw so a new
/// bucket is rejected until text and JSON renderings both define it.
/// </remarks>
internal static class DryRunRenderHelpers
{
    /// <summary>
    /// Returns the text-mode bucket token: <c>would-unlist</c>, <c>already-unlisted</c>, or
    /// <c>not-on-server</c>.
    /// </summary>
    internal static string DescribeBucket(UnlistBucket bucket) => bucket switch
    {
        UnlistBucket.ToUnlist => "would-unlist",
        UnlistBucket.AlreadyUnlisted => "already-unlisted",
        UnlistBucket.NotOnServer => "not-on-server",
        _ => throw new ArgumentOutOfRangeException(nameof(bucket), bucket,
            string.Format(Resources.Exceptions_DryRunBuckets_Unhandled, nameof(UnlistBucket)))
    };

    /// <summary>
    /// Maps a bucket to the status rendered in dry-run JSON lines. A version the run would unlist
    /// maps to <see cref="PackageVersionStatus.NotAttempted"/> because no request was sent.
    /// </summary>
    internal static PackageVersionStatus ToBucketStatus(UnlistBucket bucket) => bucket switch
    {
        UnlistBucket.ToUnlist => PackageVersionStatus.NotAttempted,
        UnlistBucket.AlreadyUnlisted => PackageVersionStatus.AlreadyUnlisted,
        UnlistBucket.NotOnServer => PackageVersionStatus.NotOnServer,
        _ => throw new ArgumentOutOfRangeException(nameof(bucket), bucket,
            string.Format(Resources.Exceptions_BucketStatus_Unhandled, nameof(UnlistBucket)))
    };
}
