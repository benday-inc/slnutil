using Benday.Common.Testing;
using Benday.SolutionUtil.Api;
using Benday.SolutionUtil.Api.SolutionDiscovery;

using Xunit;

namespace Benday.SolutionUtil.UnitTests;

/// <summary>
/// The survey command's detection rules.
/// </summary>
public class SurveyFixture : TestClassBase
{
    public SurveyFixture(ITestOutputHelper output) : base(output)
    {
    }

    private static SurveyResult Scan(FixtureTree tree)
    {
        return new SurveyScanner().Scan(tree.RootDirectory);
    }

    private void AssertFoundAtLeastOne(SurveyResult result, string kind)
    {
        foreach (var hit in result.Hits.Where(x => x.Kind == kind))
        {
            WriteLine($"{hit.Kind},{hit.Path},{hit.Detail}");
        }

        Assert.True(
            result.Hits.Any(x => x.Kind == kind),
            $"Nothing was found for '{kind}'. Kinds found: " +
            string.Join(", ", result.Hits.Select(x => x.Kind).Distinct()));
    }

    [Theory]
    [InlineData(SurveyKinds.WebSiteProject)]
    [InlineData(SurveyKinds.NonSdkProject)]
    [InlineData(SurveyKinds.PackagesCheckedIn)]
    [InlineData(SurveyKinds.PackagesConfig)]
    [InlineData(SurveyKinds.BuildOutputCheckedIn)]
    [InlineData(SurveyKinds.SccBinding)]
    [InlineData(SurveyKinds.Unbuildable)]
    [InlineData(SurveyKinds.KeyInSource)]
    [InlineData(SurveyKinds.SecretFile)]
    [InlineData(SurveyKinds.LongPath)]
    [InlineData(SurveyKinds.LargeFile)]
    [InlineData(SurveyKinds.DuplicateProject)]
    public void EveryKindIsFoundInATreeBuiltToContainIt(string kind)
    {
        using var tree = FixtureTrees.CreateSurveyTree();

        var actual = Scan(tree);

        AssertFoundAtLeastOne(actual, kind);
    }

    [Fact]
    public void CaseCollisionIsFound()
    {
        using var tree = new FixtureTree();

        tree.WriteFile("Collide/Readme.txt", "one");
        tree.WriteFile("Collide/readme.txt", "two");

        if (File.Exists(tree.GetPath("Collide/Readme.txt")) == true &&
            File.ReadAllText(tree.GetPath("Collide/Readme.txt")) == "two")
        {
            // a case-insensitive filesystem cannot hold both names, which is
            // exactly why this rule exists
            Assert.Skip("This filesystem is case-insensitive.");
        }

        var actual = Scan(tree);

        AssertFoundAtLeastOne(actual, SurveyKinds.CaseCollision);

        var hits = actual.Hits.Where(x => x.Kind == SurveyKinds.CaseCollision).ToList();

        AssertThat.AreEqual(2, hits.Count, "One row per entry involved.");
        Assert.Contains(hits, x => x.Detail.Contains("readme.txt"));
    }

    [Fact]
    public void TheWebSiteHitSaysWhatIsInTheFolder()
    {
        using var tree = FixtureTrees.CreateSurveyTree();

        var actual = Scan(tree);

        var hit = actual.Hits.Single(x => x.Kind == SurveyKinds.WebSiteProject);

        WriteLine(hit.Detail);

        AssertThat.AreEqual("Legacy/Site", hit.Path, "Wrong path.");
        Assert.Contains("Bin", hit.Detail);
        Assert.Contains("App_Code", hit.Detail);
        Assert.Contains("*.refresh", hit.Detail);
    }

    [Fact]
    public void AFolderWithAProjectFileIsNotAWebSiteProject()
    {
        using var tree = new FixtureTree();

        tree.WriteFile("App/web.config", "<configuration />");
        tree.WriteFile("App/Default.aspx", "<%@ Page %>");
        tree.WriteLegacyProject("App/App.csproj");

        var actual = Scan(tree);

        Assert.DoesNotContain(actual.Hits, x => x.Kind == SurveyKinds.WebSiteProject);
    }

    [Fact]
    public void AnSdkStyleProjectIsNotFlagged()
    {
        using var tree = new FixtureTree();

        tree.WriteSdkProject("App/App.csproj");

        var actual = Scan(tree);

        Assert.DoesNotContain(actual.Hits, x => x.Kind == SurveyKinds.NonSdkProject);
    }

    [Fact]
    public void BuildOutputIsOnlyFlaggedNextToAProjectFile()
    {
        using var tree = new FixtureTree();

        // no project file in the parent folder, so this is somebody's folder
        // that happens to be called bin
        tree.WriteFile("Tools/bin/runme.sh", "#!/bin/sh");

        var actual = Scan(tree);

        Assert.DoesNotContain(actual.Hits, x => x.Kind == SurveyKinds.BuildOutputCheckedIn);
    }

    [Fact]
    public void TheDuplicateProjectHitSaysHowManyCopiesThereAre()
    {
        using var tree = FixtureTrees.CreateSurveyTree();

        var actual = Scan(tree);

        var hits = actual.Hits.Where(x => x.Kind == SurveyKinds.DuplicateProject).ToList();

        AssertThat.AreEqual(2, hits.Count, "One row per copy.");

        foreach (var hit in hits)
        {
            AssertThat.AreEqual("2 copies", hit.Detail, "Wrong detail.");
        }
    }

    [Fact]
    public void ThePasswordValueNeverAppearsInTheOutput()
    {
        using var tree = FixtureTrees.CreateSurveyTree();

        var actual = Scan(tree);

        var secretHit = actual.Hits.Single(x => x.Kind == SurveyKinds.SecretFile);

        AssertThat.AreEqual("Legacy/Site/web.config", secretHit.Path, "Wrong path.");

        var csv = SurveyCommand.GetCsv(actual);

        WriteLine(csv);

        Assert.DoesNotContain(FixtureTrees.SecretPasswordValue, csv);
        Assert.DoesNotContain(FixtureTrees.SecretPasswordValue, secretHit.Detail);

        foreach (var hit in actual.Hits)
        {
            Assert.DoesNotContain(FixtureTrees.SecretPasswordValue, hit.Detail);
            Assert.DoesNotContain(FixtureTrees.SecretPasswordValue, hit.Path);
        }
    }

    [Fact]
    public void TheCsvHasOneRowPerHit()
    {
        using var tree = FixtureTrees.CreateSurveyTree();

        var actual = Scan(tree);

        var csv = SurveyCommand.GetCsv(actual);

        var lines = csv
            .Split('\n')
            .Select(x => x.TrimEnd('\r'))
            .Where(x => string.IsNullOrWhiteSpace(x) == false)
            .ToList();

        WriteLine(csv);

        // the header plus one row per hit
        AssertThat.AreEqual(actual.Hits.Count + 1, lines.Count, "Wrong row count.");
        Assert.StartsWith("Kind,Path,Detail", lines[0]);
    }

    [Fact]
    public void FilesScannedCountsTheFilesThatWereLookedAt()
    {
        using var tree = new FixtureTree();

        tree.WriteSdkProject("App/App.csproj");
        tree.WriteFile("App/Program.cs", "// nothing");
        tree.WriteFile("Readme.md", "# nothing");

        var actual = Scan(tree);

        AssertThat.AreEqual(3, actual.FilesScanned, "Wrong file count.");
    }

    [Fact]
    public void GitAndNodeModulesAreSkipped()
    {
        using var tree = new FixtureTree();

        tree.WriteFile(".git/objects/pack/something.pack", "pack");
        tree.WriteFile("node_modules/left-pad/index.snk", "key");
        tree.WriteFile("App/App.snk", "key");

        var actual = Scan(tree);

        var hits = actual.Hits.Where(x => x.Kind == SurveyKinds.KeyInSource).ToList();

        AssertThat.AreEqual(1, hits.Count, "Only the key outside node_modules counts.");
        AssertThat.AreEqual("App/App.snk", hits[0].Path, "Wrong path.");
    }

    [Fact]
    public void BinAndObjAndPackagesAreNotSkipped()
    {
        // discovery walks past these folders.  The survey must not: checked-in
        // build output and a checked-in packages folder are two of the things it
        // is looking for.
        using var tree = FixtureTrees.CreateSurveyTree();

        var actual = Scan(tree);

        Assert.Contains(
            actual.Hits,
            x => x.Kind == SurveyKinds.BuildOutputCheckedIn && x.Path == "Legacy/App/bin");

        Assert.Contains(
            actual.Hits,
            x => x.Kind == SurveyKinds.PackagesCheckedIn && x.Path == "packages");
    }

    [Fact]
    public void CountsAreSortedWithTheBiggestFirst()
    {
        using var tree = FixtureTrees.CreateSurveyTree();

        var actual = Scan(tree).GetCountsByKind();

        for (var index = 1; index < actual.Count; index++)
        {
            Assert.True(
                actual[index - 1].Value >= actual[index].Value,
                "Counts are not in descending order.");
        }
    }
}
