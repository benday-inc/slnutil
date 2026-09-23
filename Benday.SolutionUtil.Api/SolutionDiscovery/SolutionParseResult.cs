namespace Benday.SolutionUtil.Api.SolutionDiscovery;

/// <summary>
/// What <see cref="SolutionFileParser"/> got out of a solution file.
/// </summary>
public class SolutionParseResult
{
    /// <summary>
    /// The projects the solution names, in the order the file lists them.
    /// </summary>
    public List<DiscoveredProject> Projects { get; } = new();

    /// <summary>
    /// Anything that looked wrong.  The parser never throws: a solution file it
    /// can't make sense of comes back with warnings and whatever projects it did
    /// manage to read.
    /// </summary>
    public List<string> Warnings { get; } = new();
}
