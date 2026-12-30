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
/// Retrieves per-version deprecation metadata from a NuGet repository's registration catalog pages.
/// </summary>
public class PackageDeprecationService : IPackageDeprecationService
{
    /// <summary>
    /// Reports the deprecation metadata each of the specified versions has on the repository,
    /// fetched with unlisted versions included.
    /// </summary>
    /// <remarks>
    /// The read goes through <see cref="PackageMetadataReader"/>, which fetches the registration
    /// catalog pages through NuGet.Protocol's metadata resource. The version set read is exactly
    /// the set the caller passes, so it can be the enumeration the CLI already prints.
    /// </remarks>
    /// <param name="nugetApiUrl">The URL of the NuGet API.</param>
    /// <param name="packageId">The identifier of the package to check.</param>
    /// <param name="packageVersions">The specific versions of the package to read deprecation metadata for.</param>
    /// <param name="cancellationToken">A cancellation token that can be used to cancel the operation.</param>
    /// <returns>A dictionary mapping each requested version to its deprecation metadata, or <see langword="null"/> when not deprecated.</returns>
    /// <exception cref="InvalidOperationException">The package metadata resource is unavailable for this source.</exception>
    /// <exception cref="FatalProtocolException">The HTTP read failed; the inner exception is the original request failure.</exception>
    public async Task<IDictionary<NuGetVersion, PackageDeprecationInfo?>> CheckPackageVersionsDeprecationAsync(
        string nugetApiUrl, string packageId,
        IList<NuGetVersion> packageVersions, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(nugetApiUrl);
        ArgumentException.ThrowIfNullOrEmpty(packageId);
        ArgumentNullException.ThrowIfNull(packageVersions);

        IReadOnlyList<IPackageSearchMetadata> metadata =
            await PackageMetadataReader.GetPackageMetadataAsync(nugetApiUrl, packageId,
                    includePreReleaseVersions: true, PackageMetadataReadKind.Deprecation, cancellationToken)
                .ConfigureAwait(false);

        Dictionary<NuGetVersion, PackageDeprecationInfo?> metadataByVersion =
            await ReadServedDeprecationMetadataAsync(metadata, cancellationToken).ConfigureAwait(false);

        return DeprecationVerdicts(packageVersions, metadataByVersion);
    }

    /// <summary>
    /// Reads the server's served deprecation metadata for every record in <paramref name="metadata"/>,
    /// mapped onto <see cref="PackageDeprecationInfo"/>. Prerelease and unlisted versions are both
    /// included, so the version set the CLI already enumerates maps 1:1 onto the served metadata.
    /// </summary>
    /// <remarks>
    /// The per-iteration cancellation check is the only cancellation observation this read has after
    /// its metadata fetch: <c>GetDeprecationMetadataAsync</c> has no token-taking overload, so without
    /// it Ctrl-C during the fetch loop is ignored until the run completes instead of surfacing the
    /// documented interrupted shape (exit 130).
    /// </remarks>
    private async Task<Dictionary<NuGetVersion, PackageDeprecationInfo?>> ReadServedDeprecationMetadataAsync(
        IReadOnlyList<IPackageSearchMetadata> metadata, CancellationToken cancellationToken)
    {
        Dictionary<NuGetVersion, PackageDeprecationInfo?> metadataByVersion = new();

        foreach (IPackageSearchMetadata record in metadata)
        {
            cancellationToken.ThrowIfCancellationRequested();

            PackageDeprecationMetadata? deprecationMetadata =
                await record.GetDeprecationMetadataAsync().ConfigureAwait(false);

            metadataByVersion[record.Identity.Version] = MapDeprecationMetadata(deprecationMetadata);
        }

        return metadataByVersion;
    }

    /// <summary>
    /// Reads one version's deprecation verdict from the served metadata. A version the server
    /// serves no deprecation object for is not deprecated, the same verdict as a feed that never
    /// serves the fact at all, which keeps the absent and no-fact cases indistinguishable beyond
    /// the enumerated metadata.
    /// </summary>
    private static Dictionary<NuGetVersion, PackageDeprecationInfo?> DeprecationVerdicts(
        IList<NuGetVersion> packageVersions,
        IReadOnlyDictionary<NuGetVersion, PackageDeprecationInfo?> metadataByVersion)
    {
        Dictionary<NuGetVersion, PackageDeprecationInfo?> output = new(capacity: packageVersions.Count);

        foreach (NuGetVersion version in packageVersions.Distinct())
        {
            output[version] = metadataByVersion.TryGetValue(version, out PackageDeprecationInfo? deprecationInfo)
                ? deprecationInfo
                : null;
        }

        return output;
    }

    /// <summary>
    /// Maps one version's served deprecation object onto its metadata record. Any object the
    /// server serves is the deprecated verdict, even a reason-less one. An absent object is the
    /// not-deprecated verdict (<see langword="null"/>). Reasons pass through verbatim with no
    /// translation or normalization. Advisory data is never read (ADR 0001).
    /// </summary>
    internal static PackageDeprecationInfo? MapDeprecationMetadata(PackageDeprecationMetadata? deprecationMetadata)
    {
        if (deprecationMetadata is null)
        {
            return null;
        }

        return new PackageDeprecationInfo
        {
            Reasons = [.. deprecationMetadata.Reasons ?? []],
            Message = deprecationMetadata.Message,
            AlternatePackageId = deprecationMetadata.AlternatePackage?.PackageId,
            AlternatePackageRange = deprecationMetadata.AlternatePackage?.Range?.OriginalString
        };
    }
}
