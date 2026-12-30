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

namespace NuVersionsLib.Detectors;

/// <summary>
/// Checks whether a package exists on a NuGet repository.
/// </summary>
public class PackageAvailabilityDetector : IPackageAvailabilityDetector
{
    /// <summary>
    /// Reports whether the repository serves any version of the specified package.
    /// </summary>
    /// <param name="nugetApiUrl">The URL of the NuGet API.</param>
    /// <param name="packageId">The identifier of the package to check.</param>
    /// <param name="cancellationToken">A cancellation token that can be used to cancel the operation.</param>
    /// <returns><see langword="true"/> when the package exists on the repository; otherwise, <see langword="false"/>.</returns>
    public async Task<bool> CheckPackageExistsAsync(string nugetApiUrl, string packageId, CancellationToken cancellationToken)
    {
        try
        {
            IReadOnlyList<NuGetVersion> versions = await PackageMetadataReader.GetPackageVersionsAsync(
                nugetApiUrl, packageId, cancellationToken).ConfigureAwait(false);

            return versions.Count > 0;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
