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

namespace NuVersionsLib.Abstractions;

/// <summary>
/// Builds an ordered unlist plan by checking package existence, reading version listing state, and
/// partitioning versions into buckets.
/// </summary>
public interface IPackageUnlistPlanner
{
    /// <summary>
    /// Plans the unlisting of all prerelease versions of a package.
    /// </summary>
    /// <param name="nugetApiUrl">The URL of the NuGet API serving the package.</param>
    /// <param name="packageId">The identifier of the package to plan unlisting for.</param>
    /// <param name="cancellationToken">A cancellation token that can be used to cancel the operation.</param>
    /// <returns>The ordered unlist plan for the package's prerelease versions.</returns>
    Task<UnlistPlan> PlanPackageUnlistingAsync(string nugetApiUrl, string packageId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Plans the unlisting of the specified versions of a package.
    /// </summary>
    /// <param name="nugetApiUrl">The URL of the NuGet API serving the package.</param>
    /// <param name="packageId">The identifier of the package to plan unlisting for.</param>
    /// <param name="versions">The versions to include in the plan.</param>
    /// <param name="cancellationToken">A cancellation token that can be used to cancel the operation.</param>
    /// <returns>The ordered unlist plan for the requested versions.</returns>
    Task<UnlistPlan> PlanPackageUnlistingAsync(string nugetApiUrl, string packageId,
        IList<NuGetVersion> versions, CancellationToken cancellationToken);
}
