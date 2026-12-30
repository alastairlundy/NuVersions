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
/// Retrieves package versions from a NuGet repository.
/// </summary>
public class PackageVersionService : IPackageVersionService
{
    private readonly IPackageAvailabilityDetector _packageAvailabilityDetector;

    public PackageVersionService(IPackageAvailabilityDetector packageAvailabilityDetector)
    {
        _packageAvailabilityDetector = packageAvailabilityDetector;
    }

    /// <summary>
    /// Enumerates prerelease package versions from a NuGet repository. Stable versions with Major == 0
    /// count as prerelease (see <see cref="IsTargetPrereleaseVersion"/>).
    /// </summary>
    /// <param name="nugetApiUrl">The URL of the NuGet API.</param>
    /// <param name="packageId">The identifier of the package to retrieve versions for.</param>
    /// <param name="cancellationToken">A cancellation token that can be used to cancel the operation.</param>
    /// <returns>An asynchronous sequence of prerelease <see cref="NuGetVersion"/> objects.</returns>
    public async IAsyncEnumerable<NuGetVersion> EnumeratePrereleasePackageVersionsAsync(string nugetApiUrl,
        string packageId,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(nugetApiUrl);
        ArgumentException.ThrowIfNullOrEmpty(packageId);

        IReadOnlyList<NuGetVersion> versions = await PackageMetadataReader.GetPackageVersionsAsync(
            nugetApiUrl, packageId, cancellationToken).ConfigureAwait(false);

        foreach (NuGetVersion version in versions.Where(IsTargetPrereleaseVersion))
        {
            yield return version;
        }
    }

    /// <summary>
    /// Enumerates all package versions from a NuGet repository, including listed and unlisted versions.
    /// </summary>
    /// <param name="nugetApiUrl">The URL of the NuGet API.</param>
    /// <param name="packageId">The identifier of the package to retrieve versions for.</param>
    /// <param name="cancellationToken">A cancellation token that can be used to cancel the operation.</param>
    /// <returns>An asynchronous sequence of <see cref="PackageVersionListingInfo"/> objects with version and listing status.</returns>
    public async IAsyncEnumerable<PackageVersionListingInfo> EnumerateAllPackageVersionsAsync(string nugetApiUrl,
        string packageId,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(nugetApiUrl);
        ArgumentException.ThrowIfNullOrEmpty(packageId);

        bool packageExists = await _packageAvailabilityDetector.CheckPackageExistsAsync(nugetApiUrl, packageId, cancellationToken).ConfigureAwait(false);

        if (!packageExists)
            throw new ArgumentException(string.Format(Resources.Exceptions_PackageIds_PackagesDoesntExist, packageId), nameof(packageId));

        IReadOnlyList<IPackageSearchMetadata> metadata = await PackageMetadataReader.GetPackageMetadataAsync(
            nugetApiUrl, packageId, includePreReleaseVersions: true, PackageMetadataReadKind.Listing,
            cancellationToken).ConfigureAwait(false);

        foreach (IPackageSearchMetadata record in metadata)
        {
            yield return new PackageVersionListingInfo
            {
                IsListed = record.IsListed,
                PackageVersion = record.Identity.Version,
                PackageVersionExists = true
            };
        }
    }

    /// <summary>
    /// Reports the listing state of each of the specified package versions on the repository.
    /// </summary>
    /// <remarks>
    /// Every requested version is present in the result, including versions the repository does not know
    /// about. Use <see cref="PackageVersionListingInfo.PackageVersionExists"/> to tell a version that is
    /// absent from the repository apart from one that is present but unlisted.
    /// </remarks>
    /// <param name="nugetApiUrl">The URL of the NuGet API.</param>
    /// <param name="packageId">The identifier of the package to check.</param>
    /// <param name="includePreReleaseVersions">Whether to include pre-release versions in the search results.</param>
    /// <param name="packageVersions">The specific versions of the package to verify against.</param>
    /// <param name="cancellationToken">A cancellation token that can be used to cancel the operation.</param>
    /// <returns>A dictionary mapping each requested version to its listing state.</returns>
    public async Task<IDictionary<NuGetVersion, PackageVersionListingInfo>> CheckPackageVersionsListedAsync(
        string nugetApiUrl, string packageId,
        bool includePreReleaseVersions,
        IList<NuGetVersion> packageVersions, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(packageId);
        ArgumentException.ThrowIfNullOrEmpty(nugetApiUrl);
        ArgumentNullException.ThrowIfNull(packageVersions);

        IReadOnlyList<IPackageSearchMetadata> metadata = await PackageMetadataReader.GetPackageMetadataAsync(
            nugetApiUrl, packageId, includePreReleaseVersions, PackageMetadataReadKind.Listing,
            cancellationToken).ConfigureAwait(false);

        Dictionary<NuGetVersion, PackageVersionListingInfo> metadataLookup = metadata
            .Select(m => new PackageVersionListingInfo
            {
                PackageVersion = m.Identity.Version,
                IsListed = m.IsListed,
                PackageVersionExists = true
            })
            .ToDictionary(m => m.PackageVersion);

        Dictionary<NuGetVersion, PackageVersionListingInfo> output =
            new(capacity: packageVersions.Count);

        foreach (NuGetVersion version in packageVersions.Distinct())
        {
            // A version missing from the repository metadata does not exist there. Recording that explicitly
            // keeps it distinguishable from a version that exists but has already been unlisted.
            output[version] = metadataLookup.TryGetValue(version, out PackageVersionListingInfo? listingInfo)
                ? listingInfo
                : new PackageVersionListingInfo
                {
                    PackageVersion = version,
                    IsListed = false,
                    PackageVersionExists = false
                };
        }

        return output;
    }

    /// <summary>
    /// Decides whether a version counts as pre-release for this tool: any version with a release label
    /// (<c>1.0.0-beta</c>) plus any stable version with Major == 0 (<c>0.7.0</c>). SemVer reserves the
    /// whole <c>0.x</c> range for initial development, so those stable versions are pre-release in
    /// everything but notation, and <c>--unlist-all</c> picks them up without a separate flag.
    /// </summary>
    internal static bool IsTargetPrereleaseVersion(NuGetVersion v)
    {
        return v.IsPrerelease || v.Major == 0;
    }
}
