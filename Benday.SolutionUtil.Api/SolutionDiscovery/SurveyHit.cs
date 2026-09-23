namespace Benday.SolutionUtil.Api.SolutionDiscovery;

/// <summary>
/// One thing the survey found.
/// </summary>
public class SurveyHit
{
    public SurveyHit(string kind, string path, string detail = "")
    {
        Kind = kind;
        Path = path;
        Detail = detail;
    }

    /// <summary>
    /// Which rule matched.  One of the values on <see cref="SurveyKinds"/>.
    /// </summary>
    public string Kind { get; }

    /// <summary>
    /// The file or folder, relative to the survey root, with forward slashes.
    /// </summary>
    public string Path { get; }

    /// <summary>
    /// Extra information about the hit.  Never a secret value.
    /// </summary>
    public string Detail { get; }

    public override string ToString() => $"{Kind},{Path},{Detail}";
}
