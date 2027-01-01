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

using NuVersionsLib.Internal;

namespace NuVersionsLib;

/// <summary>
/// Checks package existence, reads version listing state, and partitions versions into an unlist plan.
/// </summary>
public sealed class PackageUnlistPlanner : IPackageUnlistPlanner
{
    private readonly IPackageVersionService _packageVersionService;
    private readonly IPackageAvailabilityDetector _packageAvailabilityDetector;

    /// <summary>
    /// Creates a planner over the supplied version and package availability services.
    /// </summary>
    /// <param name="packageVersionService">The service used to read version listing state.</param>
    /// <param name="packageAvailabilityDetector">The detector used to verify the package exists.</param>
    public PackageUnlistPlanner(IPackageVersionService packageVersionService,
        IPackageAvailabilityDetector packageAvailabilityDetector)
    {
        ArgumentNullException.ThrowIfNull(packageVersionService);
        ArgumentNullException.ThrowIfNull(packageAvailabilityDetector);

        _packageVersionService = packageVersionService;
        _packageAvailabilityDetector = packageAvailabilityDetector;
    }

    /// <inheritdoc />
    public async Task<UnlistPlan> PlanPackageUnlistingAsync(string nugetApiUrl, string packageId,
        CancellationToken cancellationToken = default)
    {
        ValidateArguments(nugetApiUrl, packageId);

        await EnsurePackageExistsAsync(nugetApiUrl, packageId, cancellationToken).ConfigureAwait(false);

        List<NuGetVersion> versions = [];
        await foreach (NuGetVersion version in _packageVersionService
                           .EnumeratePrereleasePackageVersionsAsync(nugetApiUrl, packageId, cancellationToken)
                           .ConfigureAwait(false))
        {
            versions.Add(version);
        }

        return await PlanVersionsAsync(nugetApiUrl, packageId, versions, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<UnlistPlan> PlanPackageUnlistingAsync(string nugetApiUrl, string packageId,
        IList<NuGetVersion> versions, CancellationToken cancellationToken)
    {
        ValidateArguments(nugetApiUrl, packageId, versions);

        await EnsurePackageExistsAsync(nugetApiUrl, packageId, cancellationToken).ConfigureAwait(false);

        return await PlanVersionsAsync(nugetApiUrl, packageId, versions, cancellationToken)
            .ConfigureAwait(false);
    }

    private static void ValidateArguments(string nugetApiUrl, string packageId)
    {
        ArgumentException.ThrowIfNullOrEmpty(nugetApiUrl);
        ArgumentException.ThrowIfNullOrEmpty(packageId);
    }

    private static void ValidateArguments(string nugetApiUrl, string packageId, IList<NuGetVersion> versions)
    {
        ValidateArguments(nugetApiUrl, packageId);
        ArgumentNullException.ThrowIfNull(versions);
    }

    private async Task EnsurePackageExistsAsync(string nugetApiUrl, string packageId,
        CancellationToken cancellationToken)
    {
        bool packageExists = await _packageAvailabilityDetector
            .CheckPackageExistsAsync(nugetApiUrl, packageId, cancellationToken)
            .ConfigureAwait(false);

        if (!packageExists)
        {
            throw new ArgumentException(
                string.Format(Resources.Exceptions_Package_NotFoundOnServer, packageId, nugetApiUrl),
                nameof(packageId));
        }
    }

    private async Task<UnlistPlan> PlanVersionsAsync(string nugetApiUrl, string packageId,
        IList<NuGetVersion> versions, CancellationToken cancellationToken)
    {
        IDictionary<NuGetVersion, PackageVersionListingInfo> listingInfo =
            await _packageVersionService.CheckPackageVersionsListedAsync(nugetApiUrl, packageId,
                    includePreReleaseVersions: true, versions, cancellationToken)
                .ConfigureAwait(false);

        return UnlistPlanning.Partition(versions, listingInfo);
    }
}
