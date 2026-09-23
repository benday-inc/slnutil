namespace Benday.SolutionUtil.Api.SolutionDiscovery;

/// <summary>
/// One component's worth of projects in the merged solution.
/// </summary>
public class MergedComponent
{
    public MergedComponent(string name)
    {
        Name = name;
    }

    /// <summary>
    /// The component name, which becomes a solution folder in the .slnx.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Project paths relative to the merged solution, using forward slashes,
    /// sorted.
    /// </summary>
    public List<string> ProjectPaths { get; } = new();
}

/// <summary>
/// What <see cref="SolutionMerger"/> worked out.
/// </summary>
public class MergeResult
{
    /// <summary>
    /// The components, in alphabetical order.
    /// </summary>
    public List<MergedComponent> Components { get; } = new();

    /// <summary>
    /// Web Site projects that were left out because the .slnx format has no way
    /// to hold them.  Relative paths.
    /// </summary>
    public List<string> ExcludedWebSiteProjects { get; } = new();

    /// <summary>
    /// Projects a solution names that aren't on disk.  Relative paths.
    /// </summary>
    public List<string> MissingProjects { get; } = new();

    /// <summary>
    /// Warnings from the merge itself.  Discovery warnings are separate.
    /// </summary>
    public List<string> Warnings { get; } = new();

    /// <summary>
    /// How many solutions went into the merge.
    /// </summary>
    public int SolutionCount { get; set; }

    /// <summary>
    /// How many distinct projects came out of it.
    /// </summary>
    public int ProjectCount => Components.Sum(x => x.ProjectPaths.Count);
}
