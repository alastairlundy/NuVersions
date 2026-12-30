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

namespace NuVersionsLib.Internal;

/// <summary>Identifies which resource fault message a metadata read reports.</summary>
internal enum PackageMetadataReadKind
{
    Listing,
    Deprecation
}

/// <summary>
/// Reads package version lists and package metadata from a NuGet V3 repository.
/// </summary>
internal static class PackageMetadataReader
{
    /// <summary>
    /// Enumerates every version of <paramref name="packageId"/> on the repository, including prerelease
    /// and unlisted versions.
    /// </summary>
    /// <param name="nugetApiUrl">The URL of the NuGet API.</param>
    /// <param name="packageId">The identifier of the package to read.</param>
    /// <param name="cancellationToken">A cancellation token that can be used to cancel the operation.</param>
    /// <returns>The versions the repository serves, or an empty list when it returns none.</returns>
    /// <exception cref="InvalidOperationException">The <c>FindPackageById</c> resource is unavailable for this source.</exception>
    /// <exception cref="FatalProtocolException">The HTTP read failed; the inner exception is the original request failure.</exception>
    public static async Task<IReadOnlyList<NuGetVersion>> GetPackageVersionsAsync(
        string nugetApiUrl, string packageId, CancellationToken cancellationToken)
    {
        SourceRepository repository = Repository.Factory.GetCoreV3(nugetApiUrl);
        using SourceCacheContext cacheContext = new();

        try
        {
            FindPackageByIdResource? resource =
                await repository.GetResourceAsync<FindPackageByIdResource>(cancellationToken).ConfigureAwait(false);

            if (resource is null)
            {
                throw new InvalidOperationException(string.Format(
                    Resources.Exceptions_NuGet_FindResources_FindByPackageId_Unavailable, nugetApiUrl));
            }

            IEnumerable<NuGetVersion>? versions =
                await resource.GetAllVersionsAsync(packageId, cacheContext, NullLogger.Instance, cancellationToken)
                    .ConfigureAwait(false);

            return versions?.ToList() ?? [];
        }
        catch (HttpRequestException e)
        {
            throw new FatalProtocolException(
                string.Format(Resources.Exceptions_NuGet_PackageMetadata_ReadFailed,
                    packageId, nugetApiUrl, e.Message), e);
        }
    }

    /// <summary>
    /// Reads the package metadata entries for <paramref name="packageId"/> from the repository, including
    /// unlisted versions.
    /// </summary>
    /// <param name="nugetApiUrl">The URL of the NuGet API.</param>
    /// <param name="packageId">The identifier of the package to read.</param>
    /// <param name="includePreReleaseVersions">Whether the repository should return prerelease versions.</param>
    /// <param name="readKind">Selects the fault message kind for an HTTP failure.</param>
    /// <param name="cancellationToken">A cancellation token that can be used to cancel the operation.</param>
    /// <returns>The metadata entries the repository serves, or an empty list when it returns none.</returns>
    /// <exception cref="InvalidOperationException">The package metadata resource is unavailable for this source.</exception>
    /// <exception cref="FatalProtocolException">The HTTP read failed; the inner exception is the original request failure.</exception>
    public static async Task<IReadOnlyList<IPackageSearchMetadata>> GetPackageMetadataAsync(
        string nugetApiUrl, string packageId, bool includePreReleaseVersions,
        PackageMetadataReadKind readKind, CancellationToken cancellationToken)
    {
        SourceRepository repository = Repository.Factory.GetCoreV3(nugetApiUrl);
        using SourceCacheContext cacheContext = new();

        try
        {
            PackageMetadataResource? resource =
                await repository.GetResourceAsync<PackageMetadataResource>(cancellationToken).ConfigureAwait(false);

            if (resource is null)
            {
                throw new InvalidOperationException(string.Format(
                    Resources.Exceptions_NuGet_FindResources_FindPackageMetadata_Unavailable, nugetApiUrl));
            }

            IEnumerable<IPackageSearchMetadata>? results =
                await resource.GetMetadataAsync(packageId,
                        includePrerelease: includePreReleaseVersions, includeUnlisted: true,
                        cacheContext, NullLogger.Instance, cancellationToken)
                    .ConfigureAwait(false);

            return results?.ToList() ?? [];
        }
        catch (HttpRequestException e)
        {
            string resourceFormat = readKind == PackageMetadataReadKind.Deprecation
                ? Resources.Exceptions_NuGet_PackageMetadata_DeprecationReadFailed
                : Resources.Exceptions_NuGet_PackageMetadata_ReadFailed;

            throw new FatalProtocolException(
                string.Format(resourceFormat, packageId, nugetApiUrl, e.Message), e);
        }
    }
}
