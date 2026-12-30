/*
    NuVersionsLib.Tests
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

using NuGet.Protocol.Core.Types;
using NuGet.Versioning;
using NuVersionsLib.Internal;

namespace NuVersionsLib.Tests;

/// <summary>
/// Direct tests for <see cref="PackageMetadataReader"/> against <see cref="MockNuGetV3Server"/>:
/// version enumeration, listing metadata, and both wrapped failure messages.
/// </summary>
public class PackageMetadataReaderTests
{
    [Test]
    public async Task GetPackageVersionsAsync_ReturnsPrereleaseAndUnlistedVersions()
    {
        using MockNuGetV3Server server = MockNuGetV3Server.Start();
        string packageId = NewPackageId();
        server.AddPackage(packageId, ("1.0.0", true), ("1.5.0", false), ("2.0.0-beta.1", true));

        IReadOnlyList<NuGetVersion> versions = await PackageMetadataReader.GetPackageVersionsAsync(
            server.ServiceIndexUrl, packageId, CancellationToken.None);

        await Assert.That(versions.Select(static version => version.ToNormalizedString()))
            .IsEquivalentTo(new[] { "1.0.0", "1.5.0", "2.0.0-beta.1" });
    }

    [Test]
    public async Task GetPackageMetadataAsync_Listing_ReturnsListedStateAndHonoursPrereleaseFlag()
    {
        using MockNuGetV3Server server = MockNuGetV3Server.Start();
        string packageId = NewPackageId();
        server.AddPackage(packageId, ("1.0.0", true), ("1.5.0", false), ("2.0.0-beta.1", true));

        IReadOnlyList<IPackageSearchMetadata> all = await PackageMetadataReader.GetPackageMetadataAsync(
            server.ServiceIndexUrl, packageId, includePreReleaseVersions: true,
            PackageMetadataReadKind.Listing, CancellationToken.None);

        await Assert.That(all.Count).IsEqualTo(3);
        await Assert.That(all.Single(entry => entry.Identity.Version == NuGetVersion.Parse("1.0.0")).IsListed)
            .IsTrue();
        await Assert.That(all.Single(entry => entry.Identity.Version == NuGetVersion.Parse("1.5.0")).IsListed)
            .IsFalse();
        await Assert.That(all.Single(entry => entry.Identity.Version == NuGetVersion.Parse("2.0.0-beta.1")).IsListed)
            .IsTrue();

        IReadOnlyList<IPackageSearchMetadata> stableOnly = await PackageMetadataReader.GetPackageMetadataAsync(
            server.ServiceIndexUrl, packageId, includePreReleaseVersions: false,
            PackageMetadataReadKind.Listing, CancellationToken.None);

        await Assert.That(stableOnly.Select(static entry => entry.Identity.Version.ToNormalizedString()))
            .IsEquivalentTo(new[] { "1.0.0", "1.5.0" });
    }

    [Test]
    public async Task GetPackageMetadataAsync_ListingFailure_ReportsPackageMetadataRead()
    {
        using MockNuGetV3Server server = MockNuGetV3Server.Start();
        string packageId = NewPackageId();
        server.AddPackage(packageId, ("1.0.0", true));
        server.FailRegistration();

        try
        {
            await PackageMetadataReader.GetPackageMetadataAsync(
                server.ServiceIndexUrl, packageId, includePreReleaseVersions: true,
                PackageMetadataReadKind.Listing, CancellationToken.None);

            throw new InvalidOperationException("The listing read unexpectedly succeeded against a failing feed.");
        }
        catch (FatalProtocolException e)
        {
            await Assert.That(e.Message).Contains(packageId);
            await Assert.That(e.Message).Contains(server.ServiceIndexUrl);
            await Assert.That(e.Message).Contains("package metadata read");
            await Assert.That(e.InnerException).IsNotNull();
        }
    }

    [Test]
    public async Task GetPackageMetadataAsync_DeprecationFailure_ReportsDeprecation()
    {
        using MockNuGetV3Server server = MockNuGetV3Server.Start();
        string packageId = NewPackageId();
        server.AddPackage(packageId, ("1.0.0", true));
        server.FailRegistration();

        try
        {
            await PackageMetadataReader.GetPackageMetadataAsync(
                server.ServiceIndexUrl, packageId, includePreReleaseVersions: true,
                PackageMetadataReadKind.Deprecation, CancellationToken.None);

            throw new InvalidOperationException("The deprecation read unexpectedly succeeded against a failing feed.");
        }
        catch (FatalProtocolException e)
        {
            await Assert.That(e.Message).Contains(packageId);
            await Assert.That(e.Message).Contains(server.ServiceIndexUrl);
            await Assert.That(e.Message).Contains("deprecation");
            await Assert.That(e.InnerException).IsNotNull();
        }
    }

    private static string NewPackageId() => $"MetadataReader.{Guid.NewGuid():N}";
}
