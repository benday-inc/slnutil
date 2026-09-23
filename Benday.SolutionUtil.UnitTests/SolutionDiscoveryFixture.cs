using Benday.Common.Testing;
using Benday.SolutionUtil.Api.SolutionDiscovery;

using Xunit;

namespace Benday.SolutionUtil.UnitTests;

/// <summary>
/// The discovery layer that survey, mergesolutions and generatepipelines all
/// sit on top of.
/// </summary>
public class SolutionDiscoveryFixture : TestClassBase
{
    public SolutionDiscoveryFixture(ITestOutputHelper output) : base(output)
    {
    }

    private static DiscoveredSolution GetSolution(DiscoveryResult result, string componentName)
    {
        var match = result.Solutions.FirstOrDefault(
            x => string.Equals(x.ComponentName, componentName, StringComparison.Ordinal));

        Assert.True(
            match != null,
            $"No solution for component '{componentName}'. Found: " +
            string.Join(", ", result.Solutions.Select(x => x.ComponentName)));

        return match!;
    }

    [Fact]
    public void ComponentNameComesFromTheNearestMeaningfulFolder()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        var actual = new SolutionDiscoverer().Discover(tree.RootDirectory, "Everything");

        foreach (var solution in actual.Solutions)
        {
            WriteLine($"{solution.RelativePath} -> {solution.ComponentName}");
        }

        // Website/HomeGoQuote/sln/HomeGoQuote.slnx: sln and Website say nothing
        // about which component this is, HomeGoQuote does
        var homeGoQuote = GetSolution(actual, "HomeGoQuote");

        AssertThat.AreEqual(
            "Website/HomeGoQuote", homeGoQuote.ComponentFolder, "Wrong component folder.");
    }

    [Fact]
    public void ComponentNameForASolutionAtTheRootIsTheFileName()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        var actual = new SolutionDiscoverer().Discover(tree.RootDirectory, "Everything");

        var root = GetSolution(actual, "Root");

        AssertThat.AreEqual("Root.sln", root.RelativePath, "Wrong relative path.");
        AssertThat.AreEqual(string.Empty, root.ComponentFolder, "Wrong component folder.");
    }

    [Fact]
    public void CollidingComponentNamesGetTheParentFolderAppended()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        var actual = new SolutionDiscoverer().Discover(tree.RootDirectory, "Everything");

        // Apps/ClaimBroker sorts first so it keeps the name; Broker/ClaimBroker
        // takes the name of the folder above its component folder
        var first = GetSolution(actual, "ClaimBroker");
        var second = GetSolution(actual, "ClaimBroker-Broker");

        AssertThat.AreEqual(
            "Apps/ClaimBroker/sln/ClaimBroker.sln", first.RelativePath, "Wrong relative path.");
        AssertThat.AreEqual(
            "Broker/ClaimBroker/sln/ClaimBroker.slnx", second.RelativePath, "Wrong relative path.");

        Assert.Contains(second.Warnings, x => x.Contains("already taken"));
    }

    [Fact]
    public void SlnxWinsOverSlnInTheSameFolder()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        var actual = new SolutionDiscoverer().Discover(tree.RootDirectory, "Everything");

        Assert.DoesNotContain(
            actual.Solutions,
            x => string.Equals(
                x.RelativePath, "Website/HomeGoQuote/sln/HomeGoQuote.sln", StringComparison.Ordinal));

        Assert.Contains(
            actual.Warnings,
            x => x.Contains("HomeGoQuote.sln") && x.Contains("HomeGoQuote.slnx"));
    }

    [Fact]
    public void TheToolsOwnOutputIsNotTreatedAsASolution()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        var actual = new SolutionDiscoverer().Discover(tree.RootDirectory, "Everything");

        Assert.DoesNotContain(
            actual.Solutions,
            x => string.Equals(x.RelativePath, "Everything.slnx", StringComparison.Ordinal));
    }

    [Fact]
    public void FoldersThatNeverHoldASolutionAreSkipped()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        var actual = new SolutionDiscoverer().Discover(tree.RootDirectory, "Everything");

        Assert.DoesNotContain(
            actual.Solutions, x => x.RelativePath.Contains("node_modules"));
    }

    [Fact]
    public void WebSiteProjectsAreReadFromAClassicSolution()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        var actual = new SolutionDiscoverer().Discover(tree.RootDirectory, "Everything");

        var portal = GetSolution(actual, "Portal");

        var site = portal.Projects.Single(x => x.Kind == ProjectKind.WebSite);

        AssertThat.AreEqual("Portal.Site", site.Name, "Wrong project name.");
        AssertThat.AreEqual("Legacy/Portal/site", site.RelativePath, "Wrong relative path.");
        AssertThat.AreEqual(true, site.Exists, "The Web Site folder is on disk.");
        AssertThat.AreEqual(true, portal.HasWebSiteProjects, "Solution holds a Web Site project.");
    }

    [Fact]
    public void SolutionFoldersAreNotProjects()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        var actual = new SolutionDiscoverer().Discover(tree.RootDirectory, "Everything");

        var claimBroker = GetSolution(actual, "ClaimBroker");

        Assert.DoesNotContain(
            claimBroker.Projects,
            x => string.Equals(x.Name, "Solution Items", StringComparison.Ordinal));
    }

    [Fact]
    public void AProjectThatIsNotOnDiskIsKeptAndWarnedAbout()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        var actual = new SolutionDiscoverer().Discover(tree.RootDirectory, "Everything");

        var claimBroker = GetSolution(actual, "ClaimBroker");

        var missing = claimBroker.Projects.Single(
            x => string.Equals(x.Name, "Missing", StringComparison.Ordinal));

        AssertThat.AreEqual(false, missing.Exists, "The project is not on disk.");

        Assert.Contains(claimBroker.Warnings, x => x.Contains("Missing"));
    }

    [Fact]
    public void SdkStyleProjectsAreToldApartFromTheOldFormat()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        var actual = new SolutionDiscoverer().Discover(tree.RootDirectory, "Everything");

        var claimBroker = GetSolution(actual, "ClaimBroker");

        var legacy = claimBroker.Projects.Single(
            x => string.Equals(x.Name, "ClaimBroker.Web", StringComparison.Ordinal));

        var sdk = claimBroker.Projects.Single(
            x => string.Equals(x.Name, "Shared", StringComparison.Ordinal));

        AssertThat.AreEqual(false, legacy.IsSdkStyle, "The old format has no Sdk attribute.");
        AssertThat.AreEqual(true, sdk.IsSdkStyle, "An SDK-style project has one.");
    }

    [Fact]
    public void DatabaseProjectsAreRecognised()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        var actual = new SolutionDiscoverer().Discover(tree.RootDirectory, "Everything");

        var warehouse = GetSolution(actual, "Warehouse");

        AssertThat.AreEqual(
            ProjectKind.DataTools, warehouse.Projects.Single().Kind, "Wrong project kind.");
    }

    [Fact]
    public void AMalformedSolutionIsWarnedAboutRatherThanThrown()
    {
        using var tree = new FixtureTree();

        tree.WriteFile("Broken/sln/Broken.sln",
            """
            Microsoft Visual Studio Solution File, Format Version 12.00
            Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}" = Busted, nope
            EndProject
            """);

        var actual = new SolutionDiscoverer().Discover(tree.RootDirectory, "Everything");

        var broken = actual.Solutions.Single();

        WriteLine(string.Join(Environment.NewLine, broken.Warnings));

        AssertThat.AreEqual(0, broken.Projects.Count, "No project should have been read.");
        Assert.NotEmpty(broken.Warnings);
    }

    [Fact]
    public void AnEmptySolutionFileIsWarnedAboutRatherThanThrown()
    {
        using var tree = new FixtureTree();

        tree.WriteFile("Broken/Broken.slnx", string.Empty);

        var actual = new SolutionDiscoverer().Discover(tree.RootDirectory, "Everything");

        var broken = actual.Solutions.Single();

        WriteLine(string.Join(Environment.NewLine, broken.Warnings));

        AssertThat.AreEqual(0, broken.Projects.Count, "No project should have been read.");
        Assert.NotEmpty(broken.Warnings);
    }

    [Fact]
    public void ProjectsAreReadFromNestedFoldersInASlnx()
    {
        using var tree = new FixtureTree();

        tree.WriteSdkProject("Component/src/One.csproj");
        tree.WriteSdkProject("Component/src/Two.csproj");

        tree.WriteFile("Component/sln/Component.slnx",
            """
            <Solution>
              <Folder Name="/Level1/">
                <Project Path="../src/One.csproj" />
                <Folder Name="/Level1/Level2/">
                  <Project Path="../src/Two.csproj" />
                </Folder>
              </Folder>
            </Solution>
            """);

        var actual = new SolutionDiscoverer().Discover(tree.RootDirectory, "Everything");

        var solution = actual.Solutions.Single();

        AssertThat.AreEqual(2, solution.Projects.Count, "Wrong project count.");
        AssertThat.AreEqual("Component", solution.ComponentName, "Wrong component name.");
    }
}
