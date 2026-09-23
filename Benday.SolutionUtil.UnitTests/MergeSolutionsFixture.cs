using Benday.CommandsFramework;
using Benday.Common.Testing;
using Benday.SolutionUtil.Api;
using Benday.SolutionUtil.Api.SolutionDiscovery;

using Xunit;

namespace Benday.SolutionUtil.UnitTests;

/// <summary>
/// The mergesolutions command.
/// </summary>
public class MergeSolutionsFixture : TestClassBase
{
    public MergeSolutionsFixture(ITestOutputHelper output) : base(output)
    {
    }

    private static MergeResult Merge(FixtureTree tree)
    {
        var discovery = new SolutionDiscoverer().Discover(
            tree.RootDirectory, MergeSolutionsCommand.DefaultSolutionName);

        return new SolutionMerger().Merge(discovery);
    }

    private static Task<string> RunAsync(FixtureTree tree, params string[] flags)
    {
        var arguments = new Dictionary<string, string>()
        {
            { Constants.ArgumentNameRootDirectory, tree.RootDirectory }
        };

        foreach (var flag in flags)
        {
            arguments.Add(flag, string.Empty);
        }

        return CommandRunner.RunAsync<MergeSolutionsCommand>(
            Constants.CommandArgumentNameMergeSolutions, arguments);
    }

    private static MergedComponent GetComponent(MergeResult result, string name)
    {
        var match = result.Components.FirstOrDefault(
            x => string.Equals(x.Name, name, StringComparison.Ordinal));

        Assert.True(
            match != null,
            $"No component '{name}'. Found: " +
            string.Join(", ", result.Components.Select(x => x.Name)));

        return match!;
    }

    [Fact]
    public void ADuplicateProjectAppearsOnceInTheAlphabeticallyFirstComponent()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        var actual = Merge(tree);

        const string Shared = "Website/HomeGoQuote/lib/Shared.csproj";

        var everywhere = actual.Components
            .SelectMany(x => x.ProjectPaths.Select(path => new { x.Name, Path = path }))
            .Where(x => string.Equals(x.Path, Shared, StringComparison.Ordinal))
            .ToList();

        foreach (var entry in everywhere)
        {
            WriteLine($"{entry.Name}: {entry.Path}");
        }

        AssertThat.AreEqual(1, everywhere.Count, "The project should appear once.");

        // ClaimBroker and HomeGoQuote both reference it; ClaimBroker sorts first
        AssertThat.AreEqual("ClaimBroker", everywhere[0].Name, "Wrong component.");

        Assert.Contains(
            actual.Warnings,
            x => x.Contains(Shared) && x.Contains("HomeGoQuote"));
    }

    [Fact]
    public void TheWebSiteProjectIsLeftOutAndReported()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        var actual = Merge(tree);

        Assert.DoesNotContain(
            actual.Components.SelectMany(x => x.ProjectPaths),
            x => x.Contains("Legacy/Portal/site"));

        AssertThat.AreEqual(
            1, actual.ExcludedWebSiteProjects.Count, "Wrong Web Site project count.");
        AssertThat.AreEqual(
            "Legacy/Portal/site", actual.ExcludedWebSiteProjects[0], "Wrong path.");

        // the rest of that solution still comes along
        Assert.Contains(
            GetComponent(actual, "Portal").ProjectPaths,
            x => x == "Legacy/Portal/src/Portal.Lib.csproj");
    }

    [Fact]
    public void AProjectThatIsNotOnDiskIsLeftOutAndWarnedAbout()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        var actual = Merge(tree);

        Assert.DoesNotContain(
            actual.Components.SelectMany(x => x.ProjectPaths),
            x => x.Contains("Missing.csproj"));

        Assert.Contains(actual.MissingProjects, x => x.Contains("Missing.csproj"));
    }

    [Fact]
    public async Task ARerunDoesNotPickUpItsOwnOutputAsASolution()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        await RunAsync(tree);

        var first = tree.ReadFile("Everything.slnx");

        var output = await RunAsync(tree);

        WriteLine(output);

        var second = tree.ReadFile("Everything.slnx");

        AssertThat.AreEqual(first, second, "A second run should produce the same file.");

        Assert.DoesNotContain("Stale", second);
        Assert.DoesNotContain("Everything.slnx", second);
    }

    [Fact]
    public async Task TheSolutionFileMatchesTheGoldenFile()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        var output = await RunAsync(tree);

        WriteLine(output);

        var actual = tree.ReadFile("Everything.slnx");

        WriteLine(actual);

        var expected = GetSampleFileText("expected-everything.slnx").Replace("\r\n", "\n");

        AssertThat.AreEqual(expected, actual, "Wrong .slnx contents.");
    }

    [Fact]
    public async Task FiltersWriteOneFilePerComponent()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        var output = await RunAsync(tree, Constants.ArgumentNameFilters);

        WriteLine(output);

        var merged = Merge(tree);

        foreach (var component in merged.Components)
        {
            var fileName = $"Everything.{component.Name}.slnf";

            Assert.True(tree.FileExists(fileName), $"'{fileName}' was not written.");
        }

        var claimBroker = tree.ReadFile("Everything.ClaimBroker.slnf");

        WriteLine(claimBroker);

        AssertThat.AreEqual(
            """
            {
              "solution": {
                "path": "Everything.slnx",
                "projects": [
                  "Apps/ClaimBroker/src/ClaimBroker.Web.csproj",
                  "Website/HomeGoQuote/lib/Shared.csproj"
                ]
              }
            }

            """.Replace("\r\n", "\n"),
            claimBroker,
            "Wrong filter contents.");
    }

    [Fact]
    public async Task PreviewWritesNothing()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        var before = tree.ReadFile("Everything.slnx");

        var output = await RunAsync(
            tree, Constants.ArgumentNamePreview, Constants.ArgumentNameFilters);

        WriteLine(output);

        AssertThat.AreEqual(
            before, tree.ReadFile("Everything.slnx"), "Preview must not write.");

        Assert.False(
            tree.FileExists("Everything.ClaimBroker.slnf"), "Preview must not write filters.");

        Assert.Contains("[PREVIEW]", output);
        Assert.Contains("ClaimBroker", output);
    }

    [Fact]
    public async Task ARootDirectoryThatIsNotThereIsAnError()
    {
        var arguments = new Dictionary<string, string>()
        {
            {
                Constants.ArgumentNameRootDirectory,
                Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}")
            }
        };

        var actual = await Assert.ThrowsAsync<KnownException>(
            () => CommandRunner.RunAsync<MergeSolutionsCommand>(
                Constants.CommandArgumentNameMergeSolutions, arguments));

        WriteLine(actual.Message);

        Assert.Contains("does not exist", actual.Message);
    }

    [Fact]
    public async Task ATreeWithNoSolutionsIsAnError()
    {
        using var tree = new FixtureTree();

        tree.WriteFile("Readme.md", "# nothing here");

        var actual = await Assert.ThrowsAsync<KnownException>(() => RunAsync(tree));

        WriteLine(actual.Message);

        Assert.Contains("No solutions found", actual.Message);
    }

    [Fact]
    public void ComponentsAndProjectsComeOutInAStableOrder()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        var actual = Merge(tree);

        var componentNames = actual.Components.Select(x => x.Name).ToList();

        WriteLine(string.Join(", ", componentNames));

        Assert.Equal(
            componentNames.OrderBy(x => x, StringComparer.Ordinal).ToList(), componentNames);

        foreach (var component in actual.Components)
        {
            Assert.Equal(
                component.ProjectPaths.OrderBy(x => x, StringComparer.Ordinal).ToList(),
                component.ProjectPaths);
        }
    }
}
