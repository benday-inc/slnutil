namespace Benday.SolutionUtil.Api.SolutionDiscovery;

/// <summary>
/// The kinds of thing the survey looks for.
/// </summary>
public static class SurveyKinds
{
    /// <summary>
    /// An ASP.NET Web Site project: a folder of source with no project file.
    /// Nothing in the modern toolchain builds one.
    /// </summary>
    public const string WebSiteProject = "WebSiteProject";

    /// <summary>
    /// A project file that predates the SDK-style format.
    /// </summary>
    public const string NonSdkProject = "NonSdkProject";

    /// <summary>
    /// A packages folder that came along with the source.
    /// </summary>
    public const string PackagesCheckedIn = "PackagesCheckedIn";

    /// <summary>
    /// A packages.config, which means the project restores the old way.
    /// </summary>
    public const string PackagesConfig = "PackagesConfig";

    /// <summary>
    /// Build output that was checked in next to the project that produced it.
    /// </summary>
    public const string BuildOutputCheckedIn = "BuildOutputCheckedIn";

    /// <summary>
    /// Source control bindings left behind by TFVC or Visual SourceSafe.
    /// </summary>
    public const string SccBinding = "SccBinding";

    /// <summary>
    /// A project type that no current build agent can build.
    /// </summary>
    public const string Unbuildable = "Unbuildable";

    /// <summary>
    /// A signing key or certificate stored in the source tree.
    /// </summary>
    public const string KeyInSource = "KeyInSource";

    /// <summary>
    /// A config file with what looks like a password in it.
    /// </summary>
    public const string SecretFile = "SecretFile";

    /// <summary>
    /// A path long enough to cause trouble on Windows.
    /// </summary>
    public const string LongPath = "LongPath";

    /// <summary>
    /// Two entries in one folder whose names differ only by case.  A
    /// case-insensitive filesystem cannot hold both.
    /// </summary>
    public const string CaseCollision = "CaseCollision";

    /// <summary>
    /// A file big enough to be worth asking about before it goes into git.
    /// </summary>
    public const string LargeFile = "LargeFile";

    /// <summary>
    /// The same project file name at more than one path, which is what copying
    /// a project instead of referencing it looks like afterwards.
    /// </summary>
    public const string DuplicateProject = "DuplicateProject";
}
