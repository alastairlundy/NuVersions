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
    public IReadOnlyList<NuGetVersion> ToUnlist =>
        Entries.Where(entry => entry.Bucket == UnlistBucket.ToUnlist)
            .Select(entry => entry.Version)
            .ToArray();

    /// <summary>
    /// Versions that exist on the server but are already unlisted, in plan order.
    /// </summary>
    public IReadOnlyList<NuGetVersion> AlreadyUnlisted =>
        Entries.Where(entry => entry.Bucket == UnlistBucket.AlreadyUnlisted)
            .Select(entry => entry.Version)
            .ToArray();

    /// <summary>
    /// Versions the server does not know about, in plan order.
    /// </summary>
    public IReadOnlyList<NuGetVersion> NotOnServer =>
        Entries.Where(entry => entry.Bucket == UnlistBucket.NotOnServer)
            .Select(entry => entry.Version)
            .ToArray();
}
