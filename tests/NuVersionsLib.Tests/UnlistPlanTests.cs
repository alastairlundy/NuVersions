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

using NuGet.Versioning;
using NuVersionsLib.Internal;

namespace NuVersionsLib.Tests;

/// <summary>
/// Coverage for <see cref="UnlistPlan"/>'s bucket projections and how <see cref="UnlistRun"/>
/// consumes them: an undefined bucket must fail loudly, never silently drop a version.
/// </summary>
public class UnlistPlanTests
{
    private static NuGetVersion V(string version) => NuGetVersion.Parse(version);

    [Test]
    public async Task UnknownBucket_EveryProjectionThrowsInsteadOfDroppingTheEntry()
    {
        NuGetVersion version = V("1.0.0");
        UnlistPlan plan = new([new UnlistPlanEntry(version, (UnlistBucket)999)]);

        await Assert.That(() => plan.ToUnlist).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => plan.AlreadyUnlisted).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => plan.NotOnServer).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task UnknownBucket_UnlistRunThrowsInsteadOfSilentlySkippingTheEntry()
    {
        NuGetVersion version = V("1.0.0");
        UnlistPlan invalidPlan = new([new UnlistPlanEntry(version, (UnlistBucket)999)]);
        ScriptedPlanner planner = new(invalidPlan);

        await Assert.That(async () =>
        {
            await foreach (PackageVersionOutcome _ in UnlistRun.ExecuteAsync(
                "https://example.test/v3/index.json", "unit-test-api-key", "Demo.Package",
                [version],
                static (_, _, version, _, _) => ValueTask.FromResult(
                    new PackageVersionOutcome("Demo.Package", version, PackageVersionStatus.Unlisted)),
                planner, CancellationToken.None))
            {
            }
        }).Throws<ArgumentOutOfRangeException>();
    }

    private sealed class ScriptedPlanner(UnlistPlan plan) : IPackageUnlistPlanner
    {
        public Task<UnlistPlan> PlanPackageUnlistingAsync(string nugetApiUrl, string packageId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(plan);

        public Task<UnlistPlan> PlanPackageUnlistingAsync(string nugetApiUrl, string packageId,
            IList<NuGetVersion> versions, CancellationToken cancellationToken)
            => Task.FromResult(plan);
    }
}
