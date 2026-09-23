namespace Benday.SolutionUtil.Api.SolutionDiscovery;

/// <summary>
/// How a solution has to be built.
/// </summary>
public enum PipelineBuildMode
{
    /// <summary>
    /// Everything in the solution is SDK-style, so the dotnet CLI can build it.
    /// </summary>
    DotNet,

    /// <summary>
    /// Something in the solution isn't SDK-style, or is a project type the
    /// dotnet CLI doesn't know about, so it takes msbuild and Visual Studio.
    /// </summary>
    MsBuild
}

/// <summary>
/// One build job: a solution, how to build it, and what to call what comes out.
/// </summary>
public class PipelineJob
{
    /// <summary>
    /// Solution path relative to the repo root, with forward slashes.
    /// </summary>
    public string SolutionPath { get; set; } = string.Empty;

    /// <summary>
    /// What the published artifact is called.
    /// </summary>
    public string ArtifactName { get; set; } = string.Empty;

    /// <summary>
    /// Where to collect build output from, relative to the repo root.  Empty
    /// means the whole repo.
    /// </summary>
    public string ArtifactSourceFolder { get; set; } = string.Empty;

    /// <summary>
    /// How this solution has to be built.
    /// </summary>
    public PipelineBuildMode BuildMode { get; set; } = PipelineBuildMode.DotNet;

    /// <summary>
    /// True when the solution holds SSIS/SSRS/SSAS or database projects, which
    /// need a Visual Studio workload that hosted agents don't have.
    /// </summary>
    public bool HasDataToolsProjects { get; set; }

    /// <summary>
    /// Why this solution needs msbuild.  Empty when it doesn't.
    /// </summary>
    public string BuildModeReason { get; set; } = string.Empty;
}

/// <summary>
/// A file the generator produced.
/// </summary>
public class GeneratedFile
{
    public GeneratedFile(string relativePath, string contents)
    {
        RelativePath = relativePath;
        Contents = contents;
    }

    /// <summary>
    /// Path relative to the output folder, with forward slashes.
    /// </summary>
    public string RelativePath { get; }

    /// <summary>
    /// What goes in the file.
    /// </summary>
    public string Contents { get; }
}

/// <summary>
/// Which pipeline layout to generate.
/// </summary>
public enum PipelineMode
{
    /// <summary>
    /// One job that builds one solution.
    /// </summary>
    Single,

    /// <summary>
    /// One job per discovered solution, all in one stage.
    /// </summary>
    Jobs
}
