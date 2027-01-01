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

using System.Runtime.CompilerServices;
using NuGet.Versioning;
using NuVersionsLib.Detectors.Abstractions;
// ReSharper disable NullableWarningSuppressionIsUsed

namespace NuVersionsLib.Tests;

/// <summary>
/// Direct coverage for <see cref="PackageUnlistPlanner"/>: package existence gating, argument
/// validation, requested ordering, bucket projections, and prerelease version selection.
/// </summary>
public class PackageUnlistPlannerTests
{
    private const string ServerUrl = "https://example.test/v3/index.json";
    private const string PackageId = "Demo.Package";

    private static NuGetVersion V(string version) => NuGetVersion.Parse(version);

    [Test]
    public async Task MissingPackage_ThrowsArgumentExceptionForPackageIdWithoutReadingListingState()
    {
        RecordingVersionService versionService = new();
        RecordingAvailabilityDetector detector = new(packageExists: false);
        PackageUnlistPlanner planner = new(versionService, detector);

        ArgumentException? caught = null;

        try
        {
            await planner.PlanPackageUnlistingAsync(ServerUrl, PackageId, [V("1.0.0")], CancellationToken.None);
        }
        catch (ArgumentException exception)
        {
            caught = exception;
        }

        await Assert.That(caught).IsNotNull();
        await Assert.That(caught!.ParamName).IsEqualTo("packageId");
        await Assert.That(caught.Message).Contains(PackageId);
        await Assert.That(detector.CallCount).IsEqualTo(1);
        await Assert.That(versionService.ListingCallCount).IsEqualTo(0);
    }

    [Test]
    public async Task ExplicitPlanning_PreservesRequestedOrderAndProjectsBucketsInOrder()
    {
        NuGetVersion listed = V("2.0.0");
        NuGetVersion unlisted = V("1.0.1");
        NuGetVersion absent = V("1.0.0");
        NuGetVersion missingKey = V("3.0.0");
        NuGetVersion laterListed = V("2.1.0");

        Dictionary<NuGetVersion, PackageVersionListingInfo> listingInfo = new()
        {
            [listed] = Listed(listed),
            [unlisted] = Unlisted(unlisted),
            [absent] = Absent(absent),
            [laterListed] = Listed(laterListed)
        };

        RecordingVersionService versionService = new(listingInfo);
        RecordingAvailabilityDetector detector = new(packageExists: true);
        PackageUnlistPlanner planner = new(versionService, detector);

        UnlistPlan plan = await planner.PlanPackageUnlistingAsync(ServerUrl, PackageId,
            [absent, listed, unlisted, missingKey, laterListed], CancellationToken.None);

        await Assert.That(plan.Entries.Count).IsEqualTo(5);
        await Assert.That(plan.Entries[0]).IsEqualTo(new UnlistPlanEntry(absent, UnlistBucket.NotOnServer));
        await Assert.That(plan.Entries[1]).IsEqualTo(new UnlistPlanEntry(listed, UnlistBucket.ToUnlist));
        await Assert.That(plan.Entries[2]).IsEqualTo(new UnlistPlanEntry(unlisted, UnlistBucket.AlreadyUnlisted));
        await Assert.That(plan.Entries[3]).IsEqualTo(new UnlistPlanEntry(missingKey, UnlistBucket.NotOnServer));
        await Assert.That(plan.Entries[4]).IsEqualTo(new UnlistPlanEntry(laterListed, UnlistBucket.ToUnlist));

        await Assert.That(plan.ToUnlist.Count).IsEqualTo(2);
        await Assert.That(plan.ToUnlist[0]).IsEqualTo(listed);
        await Assert.That(plan.ToUnlist[1]).IsEqualTo(laterListed);
        await Assert.That(plan.AlreadyUnlisted.Count).IsEqualTo(1);
        await Assert.That(plan.AlreadyUnlisted[0]).IsEqualTo(unlisted);
        await Assert.That(plan.NotOnServer.Count).IsEqualTo(2);
        await Assert.That(plan.NotOnServer[0]).IsEqualTo(absent);
        await Assert.That(plan.NotOnServer[1]).IsEqualTo(missingKey);
        await Assert.That(versionService.LastIncludePreReleaseVersions).IsTrue();
    }

    [Test]
    public async Task PrereleasePlanning_UsesEnumeratedVersionsAndIncludesPreReleaseVersions()
    {
        NuGetVersion first = V("1.0.0-alpha.1");
        NuGetVersion second = V("1.0.0-beta.2");
        NuGetVersion third = V("0.9.0");

        Dictionary<NuGetVersion, PackageVersionListingInfo> listingInfo = new()
        {
            [first] = Listed(first),
            [second] = Unlisted(second)
        };

        RecordingVersionService versionService = new(listingInfo, [first, second, third]);
        RecordingAvailabilityDetector detector = new(packageExists: true);
        PackageUnlistPlanner planner = new(versionService, detector);

        UnlistPlan plan = await planner.PlanPackageUnlistingAsync(ServerUrl, PackageId);

        await Assert.That(versionService.PrereleaseEnumerationCallCount).IsEqualTo(1);
        await Assert.That(versionService.ListingCallCount).IsEqualTo(1);
        await Assert.That(versionService.LastIncludePreReleaseVersions).IsTrue();
        await Assert.That(versionService.LastRequestedVersions).IsEquivalentTo(new[] { first, second, third });
        await Assert.That(plan.Entries.Count).IsEqualTo(3);
        await Assert.That(plan.Entries[0]).IsEqualTo(new UnlistPlanEntry(first, UnlistBucket.ToUnlist));
        await Assert.That(plan.Entries[1]).IsEqualTo(new UnlistPlanEntry(second, UnlistBucket.AlreadyUnlisted));
        await Assert.That(plan.Entries[2]).IsEqualTo(new UnlistPlanEntry(third, UnlistBucket.NotOnServer));
        await Assert.That(plan.ToUnlist).IsEquivalentTo(new[] { first });
        await Assert.That(plan.AlreadyUnlisted).IsEquivalentTo(new[] { second });
        await Assert.That(plan.NotOnServer).IsEquivalentTo(new[] { third });
    }

    [Test]
    public async Task Validation_NullOrEmptyUrl_ThrowsArgumentException()
    {
        foreach (string? url in new string?[] { null, string.Empty })
        {
            RecordingVersionService versionService = new();
            PackageUnlistPlanner planner = new(versionService, new RecordingAvailabilityDetector(true));

            Exception? caught = await CaptureExceptionAsync(
                () => planner.PlanPackageUnlistingAsync(url!, PackageId, [V("1.0.0")], CancellationToken.None));

            await Assert.That(caught).IsAssignableTo<ArgumentException>();
            await Assert.That(versionService.ListingCallCount).IsEqualTo(0);
        }
    }

    [Test]
    public async Task Validation_NullOrEmptyPackageId_ThrowsArgumentException()
    {
        foreach (string? packageId in new string?[] { null, string.Empty })
        {
            RecordingVersionService versionService = new();
            PackageUnlistPlanner planner = new(versionService, new RecordingAvailabilityDetector(true));

            Exception? caught = await CaptureExceptionAsync(
                () => planner.PlanPackageUnlistingAsync(ServerUrl, packageId!, [V("1.0.0")], CancellationToken.None));

            await Assert.That(caught).IsAssignableTo<ArgumentException>();
            await Assert.That(versionService.ListingCallCount).IsEqualTo(0);
        }
    }

    [Test]
    public async Task Validation_NullExplicitVersions_ThrowsArgumentException()
    {
        RecordingVersionService versionService = new();
        PackageUnlistPlanner planner = new(versionService, new RecordingAvailabilityDetector(true));

        Exception? caught = await CaptureExceptionAsync(
            () => planner.PlanPackageUnlistingAsync(ServerUrl, PackageId, null!, CancellationToken.None));

        await Assert.That(caught).IsAssignableTo<ArgumentException>();
        await Assert.That(versionService.ListingCallCount).IsEqualTo(0);
    }

    private static async Task<Exception?> CaptureExceptionAsync(Func<Task> action)
    {
        try
        {
            await action();
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    private static PackageVersionListingInfo Listed(NuGetVersion version) => new()
    {
        PackageVersion = version, IsListed = true, PackageVersionExists = true
    };

    private static PackageVersionListingInfo Unlisted(NuGetVersion version) => new()
    {
        PackageVersion = version, IsListed = false, PackageVersionExists = true
    };

    private static PackageVersionListingInfo Absent(NuGetVersion version) => new()
    {
        PackageVersion = version, IsListed = false, PackageVersionExists = false
    };

    private sealed class RecordingAvailabilityDetector(bool packageExists) : IPackageAvailabilityDetector
    {
        public int CallCount { get; private set; }

        public Task<bool> CheckPackageExistsAsync(string nugetApiUrl, string packageId,
            CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(packageExists);
        }
    }

    private sealed class RecordingVersionService : IPackageVersionService
    {
        private readonly IDictionary<NuGetVersion, PackageVersionListingInfo> _listingInfo;
        private readonly IReadOnlyList<NuGetVersion> _prereleaseVersions;

        public RecordingVersionService(
            IDictionary<NuGetVersion, PackageVersionListingInfo>? listingInfo = null,
            IReadOnlyList<NuGetVersion>? prereleaseVersions = null)
        {
            _listingInfo = listingInfo ?? new Dictionary<NuGetVersion, PackageVersionListingInfo>();
            _prereleaseVersions = prereleaseVersions ?? [];
        }

        public int ListingCallCount { get; private set; }
        public int PrereleaseEnumerationCallCount { get; private set; }
        public bool? LastIncludePreReleaseVersions { get; private set; }
        public IReadOnlyList<NuGetVersion>? LastRequestedVersions { get; private set; }

        public Task<IDictionary<NuGetVersion, PackageVersionListingInfo>> CheckPackageVersionsListedAsync(
            string nugetApiUrl, string packageId, bool includePreReleaseVersions,
            IList<NuGetVersion> packageVersions, CancellationToken cancellationToken)
        {
            ListingCallCount++;
            LastIncludePreReleaseVersions = includePreReleaseVersions;
            LastRequestedVersions = packageVersions.ToArray();
            return Task.FromResult(_listingInfo);
        }

        public async IAsyncEnumerable<NuGetVersion> EnumeratePrereleasePackageVersionsAsync(
            string nugetApiUrl, string packageId,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            PrereleaseEnumerationCallCount++;

            foreach (NuGetVersion version in _prereleaseVersions)
            {
                await Task.Yield();
                yield return version;
            }
        }

        public IAsyncEnumerable<PackageVersionListingInfo> EnumerateAllPackageVersionsAsync(
            string nugetApiUrl, string packageId, CancellationToken cancellationToken)
            => throw new NotSupportedException("The planner does not enumerate all versions.");
    }
}
