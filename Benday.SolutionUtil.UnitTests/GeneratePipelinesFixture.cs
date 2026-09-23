using Benday.CommandsFramework;
using Benday.Common.Testing;
using Benday.SolutionUtil.Api;
using Benday.SolutionUtil.Api.SolutionDiscovery;

using Xunit;

namespace Benday.SolutionUtil.UnitTests;

/// <summary>
/// The generatepipelines command.
/// </summary>
public class GeneratePipelinesFixture : TestClassBase
{
    public GeneratePipelinesFixture(ITestOutputHelper output) : base(output)
    {
    }

    private const string PipelineFile = ".pipelines/build.yml";
    private const string TemplateFile = ".pipelines/templates/build-solution.yml";

    private static Dictionary<string, string> GetArguments(FixtureTree tree, string mode)
    {
        return new Dictionary<string, string>()
        {
            { Constants.ArgumentNameRootDirectory, tree.RootDirectory },
            { Constants.ArgumentNameMode, mode }
        };
    }

    private static Task<string> RunAsync(FixtureTree tree, string mode)
    {
        return CommandRunner.RunAsync<GeneratePipelinesCommand>(
            Constants.CommandArgumentNameGeneratePipelines, GetArguments(tree, mode));
    }

    private static Task<string> RunAsync(FixtureTree tree, Dictionary<string, string> arguments)
    {
        return CommandRunner.RunAsync<GeneratePipelinesCommand>(
            Constants.CommandArgumentNameGeneratePipelines, arguments);
    }

    /// <summary>
    /// The migration tree with the leftover Everything.slnx taken away, so that
    /// single mode has nothing to fall back to.
    /// </summary>
    private static FixtureTree CreateTreeWithoutAMergedSolution()
    {
        var tree = FixtureTrees.CreateMigrationTree();

        File.Delete(tree.GetPath("Everything.slnx"));

        return tree;
    }

    [Fact]
    public async Task JobsModeWritesOneJobPerSolution()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        var output = await RunAsync(tree, GeneratePipelinesCommand.ModeNameJobs);

        WriteLine(output);

        var pipeline = tree.ReadFile(PipelineFile);

        WriteLine(pipeline);

        var templateCalls = pipeline
            .Split('\n')
            .Count(x => x.Contains("- template: templates/build-solution.yml"));

        // six solutions were discovered and the one holding a Web Site project
        // cannot be built, so five jobs
        AssertThat.AreEqual(5, templateCalls, "Wrong job count.");
    }

    [Fact]
    public async Task JobsModeSkipsTheSolutionThatHoldsAWebSiteProject()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        var output = await RunAsync(tree, GeneratePipelinesCommand.ModeNameJobs);

        WriteLine(output);

        Assert.DoesNotContain("Portal.sln", tree.ReadFile(PipelineFile));
        Assert.Contains("Legacy/Portal/sln/Portal.sln", output);
        Assert.Contains("Solutions skipped because they hold a Web Site project", output);
    }

    [Theory]
    [InlineData("ClaimBroker", PipelineBuildMode.MsBuild)]
    [InlineData("Warehouse", PipelineBuildMode.MsBuild)]
    [InlineData("ClaimBroker-Broker", PipelineBuildMode.DotNet)]
    [InlineData("HomeGoQuote", PipelineBuildMode.DotNet)]
    [InlineData("Root", PipelineBuildMode.DotNet)]
    public void TheBuildModeFollowsWhatIsInTheSolution(
        string componentName, PipelineBuildMode expected)
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        var discovery = new SolutionDiscoverer().Discover(
            tree.RootDirectory, MergeSolutionsCommand.DefaultSolutionName);

        var solution = discovery.Solutions.Single(
            x => string.Equals(x.ComponentName, componentName, StringComparison.Ordinal));

        var actual = PipelineGenerator.GetBuildMode(solution.Projects, out var reason);

        WriteLine($"{componentName}: {actual} {reason}");

        AssertThat.AreEqual(expected.ToString(), actual.ToString(), "Wrong build mode.");
    }

    [Fact]
    public async Task ADatabaseProjectGetsAWarningComment()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        await RunAsync(tree, GeneratePipelinesCommand.ModeNameJobs);

        var pipeline = tree.ReadFile(PipelineFile);

        WriteLine(pipeline);

        Assert.Contains("SSIS/SSRS/SSAS", pipeline);
        Assert.Contains("hosted agents do not have", pipeline);
    }

    [Fact]
    public async Task SingleModeSaysToRunMergeSolutionsWhenThereIsNoMergedSolution()
    {
        using var tree = CreateTreeWithoutAMergedSolution();

        var actual = await Assert.ThrowsAsync<KnownException>(
            () => RunAsync(tree, GeneratePipelinesCommand.ModeNameSingle));

        WriteLine(actual.Message);

        Assert.Contains(Constants.CommandArgumentNameMergeSolutions, actual.Message);
    }

    [Fact]
    public async Task SingleModeBuildsTheMergedSolution()
    {
        using var tree = CreateTreeWithoutAMergedSolution();

        await CommandRunner.RunAsync<MergeSolutionsCommand>(
            Constants.CommandArgumentNameMergeSolutions,
            new Dictionary<string, string>()
            {
                { Constants.ArgumentNameRootDirectory, tree.RootDirectory }
            });

        var output = await RunAsync(tree, GeneratePipelinesCommand.ModeNameSingle);

        WriteLine(output);

        var pipeline = tree.ReadFile(PipelineFile);

        WriteLine(pipeline);

        var templateCalls = pipeline
            .Split('\n')
            .Count(x => x.Contains("- template: templates/build-solution.yml"));

        AssertThat.AreEqual(1, templateCalls, "Single mode writes one job.");

        Assert.Contains("solution: 'Everything.slnx'", pipeline);
        Assert.Contains("artifactName: 'build'", pipeline);

        // the merged solution holds a legacy project and a .sqlproj
        Assert.Contains("buildMode: msbuild", pipeline);
    }

    [Fact]
    public async Task SingleModeRefusesASolutionWithAWebSiteProject()
    {
        using var tree = CreateTreeWithoutAMergedSolution();

        var arguments = GetArguments(tree, GeneratePipelinesCommand.ModeNameSingle);

        arguments.Add(Constants.ArgumentNameSolution, "Legacy/Portal/sln/Portal.sln");

        var actual = await Assert.ThrowsAsync<KnownException>(() => RunAsync(tree, arguments));

        WriteLine(actual.Message);

        Assert.Contains("Web Site project", actual.Message);
    }

    [Fact]
    public async Task AFileWithoutTheMarkerLineIsLeftAloneAndWarnedAbout()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        const string HandWritten = "# this one is mine, thanks\njobs: []\n";

        tree.WriteFile(PipelineFile, HandWritten);

        var output = await RunAsync(tree, GeneratePipelinesCommand.ModeNameJobs);

        WriteLine(output);

        AssertThat.AreEqual(
            HandWritten, tree.ReadFile(PipelineFile), "The file should not have been touched.");

        Assert.Contains("was not generated by this command", output);

        // the template had no such file in the way, so it was written
        Assert.True(tree.FileExists(TemplateFile), "The template should have been written.");
    }

    [Fact]
    public async Task ARerunOverwritesItsOwnOutput()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        await RunAsync(tree, GeneratePipelinesCommand.ModeNameJobs);

        var first = tree.ReadFile(PipelineFile);

        await RunAsync(tree, GeneratePipelinesCommand.ModeNameJobs);

        AssertThat.AreEqual(
            first, tree.ReadFile(PipelineFile), "A second run should produce the same file.");
    }

    [Fact]
    public async Task PreviewWritesNothing()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        var arguments = GetArguments(tree, GeneratePipelinesCommand.ModeNameJobs);

        arguments.Add(Constants.ArgumentNamePreview, string.Empty);

        var output = await RunAsync(tree, arguments);

        WriteLine(output);

        Assert.False(tree.FileExists(PipelineFile), "Preview must not write.");
        Assert.False(tree.FileExists(TemplateFile), "Preview must not write.");

        Assert.Contains("build.yml", output);
        Assert.Contains("name: $(Date:yyyy.M.d)$(Rev:.r)", output);
        Assert.Contains("[PREVIEW]", output);
    }

    [Fact]
    public async Task TheGeneratedYamlMatchesTheGoldenFiles()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        var output = await RunAsync(tree, GeneratePipelinesCommand.ModeNameJobs);

        WriteLine(output);

        var pipeline = tree.ReadFile(PipelineFile);
        var template = tree.ReadFile(TemplateFile);

        WriteLine(pipeline);
        WriteLine(template);

        AssertThat.AreEqual(
            GetSampleFileText("expected-build-jobs.yml").Replace("\r\n", "\n"),
            pipeline,
            "Wrong pipeline contents.");

        AssertThat.AreEqual(
            GetSampleFileText("expected-build-solution-template.yml").Replace("\r\n", "\n"),
            template,
            "Wrong template contents.");
    }

    [Fact]
    public async Task AnInvalidModeIsAnError()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        var actual = await Assert.ThrowsAsync<KnownException>(() => RunAsync(tree, "split"));

        WriteLine(actual.Message);

        Assert.Contains("Invalid mode", actual.Message);
    }

    [Fact]
    public async Task TheOutputFolderCanBeChanged()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        var arguments = GetArguments(tree, GeneratePipelinesCommand.ModeNameJobs);

        arguments.Add(Constants.ArgumentNameOutput, tree.GetPath("build/azure"));

        var output = await RunAsync(tree, arguments);

        WriteLine(output);

        Assert.True(tree.FileExists("build/azure/build.yml"), "Wrong output folder.");
    }

    [Fact]
    public async Task TheConfigurationAndImageCanBeChanged()
    {
        using var tree = FixtureTrees.CreateMigrationTree();

        var arguments = GetArguments(tree, GeneratePipelinesCommand.ModeNameJobs);

        arguments.Add(Constants.ArgumentNameConfiguration, "Debug");
        arguments.Add(Constants.ArgumentNameVmImage, "windows-2022");

        var output = await RunAsync(tree, arguments);

        WriteLine(output);

        var pipeline = tree.ReadFile(PipelineFile);

        Assert.Contains("configuration: 'Debug'", pipeline);
        Assert.Contains("vmImage: 'windows-2022'", pipeline);
    }
}
