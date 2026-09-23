namespace Benday.SolutionUtil.Api.SolutionDiscovery;

/// <summary>
/// What kind of thing a solution is pointing at.  The distinction matters
/// because only <see cref="DotNet"/> projects can be counted on to build with
/// the dotnet CLI, and only <see cref="WebSite"/> entries have no project file
/// at all.
/// </summary>
public enum ProjectKind
{
    /// <summary>
    /// .csproj, .vbproj or .fsproj.
    /// </summary>
    DotNet,

    /// <summary>
    /// An ASP.NET Web Site project.  These are a folder rather than a project
    /// file and the .slnx format cannot express them.
    /// </summary>
    WebSite,

    /// <summary>
    /// SQL Server Data Tools and the reporting/analysis/integration services
    /// project types: .sqlproj, .dtproj, .rptproj, .dwproj.  These need a
    /// Visual Studio workload that hosted build agents do not have.
    /// </summary>
    DataTools,

    /// <summary>
    /// Anything else the solution names.
    /// </summary>
    Other
}
