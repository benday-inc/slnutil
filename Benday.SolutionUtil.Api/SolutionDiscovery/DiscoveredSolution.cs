namespace Benday.SolutionUtil.Api.SolutionDiscovery;

/// <summary>
/// A solution file found in the tree, together with the projects it names and
/// the component it belongs to.
/// </summary>
public class DiscoveredSolution
{
    /// <summary>
    /// Absolute path to the solution file.
    /// </summary>
    public string SolutionPath { get; set; } = string.Empty;

    /// <summary>
    /// Path relative to the discovery root, using forward slashes.
    /// </summary>
    public string RelativePath { get; set; } = string.Empty;

    /// <summary>
    /// The component this solution belongs to.  Derived from the folder
    /// structure and made unique across the discovery run.
    /// </summary>
    public string ComponentName { get; set; } = string.Empty;

    /// <summary>
    /// Relative path of the folder the component name came from, using forward
    /// slashes.  Empty when the component name came from the solution file name
    /// because the solution sits at the root.
    /// </summary>
    public string ComponentFolder { get; set; } = string.Empty;

    /// <summary>
    /// The projects this solution names, including ones that aren't on disk.
    /// </summary>
    public List<DiscoveredProject> Projects { get; } = new();

    /// <summary>
    /// Anything that looked wrong while this solution was being read.  A
    /// warning never stops discovery.
    /// </summary>
    public List<string> Warnings { get; } = new();

    /// <summary>
    /// True when any project in this solution is an ASP.NET Web Site project.
    /// </summary>
    public bool HasWebSiteProjects =>
        Projects.Any(x => x.Kind == ProjectKind.WebSite);

    public override string ToString() => $"{ComponentName} ({RelativePath})";
}
