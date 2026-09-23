namespace Benday.SolutionUtil.Api.SolutionDiscovery;

/// <summary>
/// A project as a solution file names it.
/// </summary>
public class DiscoveredProject
{
    /// <summary>
    /// Absolute path to the project file.  For a Web Site project this is the
    /// folder, because that project type has no project file.
    /// </summary>
    public string ProjectPath { get; set; } = string.Empty;

    /// <summary>
    /// Path relative to the discovery root, using forward slashes.
    /// </summary>
    public string RelativePath { get; set; } = string.Empty;

    /// <summary>
    /// The name the solution gives the project.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// What kind of project this is.
    /// </summary>
    public ProjectKind Kind { get; set; } = ProjectKind.Other;

    /// <summary>
    /// False when the solution points at something that isn't on disk.
    /// </summary>
    public bool Exists { get; set; }

    /// <summary>
    /// True when the project file's root element carries an Sdk attribute.
    /// Always false for a Web Site project and for a project that isn't there.
    /// </summary>
    public bool IsSdkStyle { get; set; }

    public override string ToString() => $"{Name} ({RelativePath})";
}
