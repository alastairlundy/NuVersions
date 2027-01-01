/*
    NuVersionsLib
    Copyright (C) 2026 Alastair Lundy

    This program is free software: you can redistribute it and/or modify
    it under the terms of the GNU Lesser General Public License as published by
    the Free Software Foundation, either version 3 of the License, or
     any later version.

    This program is distributed in the hope that it will be useful,
    but WITHOUT ANY WARRANTY; without even the implied warranty of
    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
    GNU General Public License for more details.

    You should have received a copy of the GNU Lesser General Public License
    along with this program.  If not, see <https://www.gnu.org/licenses/>.
 */

namespace NuVersionsLib.Models;

/// <summary>
/// The requested versions of a package in requested order, each paired with its unlist bucket.
/// </summary>
/// <param name="Entries">The ordered plan entries.</param>
public sealed record UnlistPlan(IReadOnlyList<UnlistPlanEntry> Entries)
{
    /// <summary>
    /// Versions that exist, are listed, and need an unlist request, in plan order.
    /// </summary>
    public IReadOnlyList<NuGetVersion> ToUnlist => Project(Entries, UnlistBucket.ToUnlist);

    /// <summary>
    /// Versions that exist on the server but are already unlisted, in plan order.
    /// </summary>
    public IReadOnlyList<NuGetVersion> AlreadyUnlisted => Project(Entries, UnlistBucket.AlreadyUnlisted);

    /// <summary>
    /// Versions the server does not know about, in plan order.
    /// </summary>
    public IReadOnlyList<NuGetVersion> NotOnServer => Project(Entries, UnlistBucket.NotOnServer);

    /// <summary>
    /// Projects the entries assigned to <paramref name="bucket"/>, in plan order. Every
    /// <see cref="UnlistBucket"/> member is handled explicitly and an unknown value throws, so a
    /// new bucket cannot silently drop a version from the plan's projections.
    /// </summary>
    private static IReadOnlyList<NuGetVersion> Project(IReadOnlyList<UnlistPlanEntry> entries,
        UnlistBucket bucket)
    {
        ArgumentNullException.ThrowIfNull(entries);

        List<NuGetVersion> versions = [];

        foreach (UnlistPlanEntry entry in entries)
        {
            if (ValidateBucket(entry.Bucket) == bucket)
                versions.Add(entry.Version);
        }

        return versions;
    }

    private static UnlistBucket ValidateBucket(UnlistBucket bucket) => bucket switch
    {
        UnlistBucket.ToUnlist => UnlistBucket.ToUnlist,
        UnlistBucket.AlreadyUnlisted => UnlistBucket.AlreadyUnlisted,
        UnlistBucket.NotOnServer => UnlistBucket.NotOnServer,
        _ => throw new ArgumentOutOfRangeException(nameof(bucket), bucket,
            string.Format(Resources.Exceptions_UnlistBucket_Unhandled, nameof(UnlistBucket)))
    };
}
