using System.Text;

namespace Benday.SolutionUtil.UnitTests;

/// <summary>
/// Builds a folder tree in a temp folder for a test to run against, and takes
/// it away afterwards.
/// </summary>
/// <remarks>
/// These trees are built at test time rather than checked in.  .gitignore
/// throws away bin/, obj/, packages/ and *.pfx, which are four of the things
/// the survey is supposed to find; a Foo/foo pair cannot be checked out on a
/// case-insensitive filesystem at all; and a 200+ character path does not
/// survive a clone on Windows.
/// </remarks>
public sealed class FixtureTree : IDisposable
{
    public const string CSharpProjectTypeGuid = "FAE04EC0-301F-11D3-BF4B-00C04F79EFBC";
    public const string WebSiteProjectTypeGuid = "E24C65DC-7377-472B-9ABA-BC803B73C61A";
    public const string SolutionFolderTypeGuid = "2150E333-8FDC-42A3-9474-1A3956D46DE8";
    public const string SqlProjectTypeGuid = "00D1A9C2-B5F0-4AF3-8072-F6C62B433612";

    public FixtureTree()
    {
        // the name is kept short on purpose: one of the fixtures builds a path
        // just over 200 characters and the root counts towards the total
        RootDirectory = Path.Combine(
            Path.GetTempPath(),
            $"slnutil-{Guid.NewGuid():N}"[..17]);

        Directory.CreateDirectory(RootDirectory);
    }

    /// <summary>
    /// The temp folder the tree was built in.
    /// </summary>
    public string RootDirectory { get; }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(RootDirectory) == true)
            {
                Directory.Delete(RootDirectory, true);
            }
        }
        catch (Exception)
        {
            // a test that leaves a file locked is not a test failure
        }
    }

    /// <summary>
    /// Absolute path for a path relative to the root of the tree.
    /// </summary>
    public string GetPath(string relativePath)
    {
        return Path.Combine(
            RootDirectory, relativePath.Replace('/', Path.DirectorySeparatorChar));
    }

    public string CreateDirectory(string relativePath)
    {
        var path = GetPath(relativePath);

        Directory.CreateDirectory(path);

        return path;
    }

    public string WriteFile(string relativePath, string contents)
    {
        var path = GetPath(relativePath);

        var directory = Path.GetDirectoryName(path);

        if (string.IsNullOrEmpty(directory) == false)
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(path, contents);

        return path;
    }

    public string ReadFile(string relativePath)
    {
        return File.ReadAllText(GetPath(relativePath));
    }

    public bool FileExists(string relativePath)
    {
        return File.Exists(GetPath(relativePath));
    }

    /// <summary>
    /// An SDK-style project.
    /// </summary>
    public string WriteSdkProject(string relativePath, string targetFramework = "net10.0")
    {
        return WriteFile(relativePath,
            $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>{targetFramework}</TargetFramework>
              </PropertyGroup>
            </Project>
            """);
    }

    /// <summary>
    /// A project file in the old format, optionally with the source control
    /// bindings that TFVC used to write into it.
    /// </summary>
    public string WriteLegacyProject(string relativePath, bool withSccBindings = false)
    {
        var scc = withSccBindings == false
            ? string.Empty
            : """
                <SccProjectName>SAK</SccProjectName>
                <SccLocalPath>SAK</SccLocalPath>
                <SccAuxPath>SAK</SccAuxPath>
                <SccProvider>SAK</SccProvider>

            """;

        return WriteFile(relativePath,
            $"""
            <?xml version="1.0" encoding="utf-8"?>
            <Project ToolsVersion="4.0" DefaultTargets="Build" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
              <PropertyGroup>
                <TargetFrameworkVersion>v4.8</TargetFrameworkVersion>
            {scc}  </PropertyGroup>
            </Project>
            """);
    }

    /// <summary>
    /// A SQL Server Data Tools project.
    /// </summary>
    public string WriteSqlProject(string relativePath)
    {
        return WriteFile(relativePath,
            """
            <?xml version="1.0" encoding="utf-8"?>
            <Project DefaultTargets="Build" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
              <PropertyGroup>
                <Name>Database</Name>
              </PropertyGroup>
            </Project>
            """);
    }

    /// <summary>
    /// A classic .sln.
    /// </summary>
    /// <param name="relativePath">Where the solution goes, relative to the root.</param>
    /// <param name="entries">The projects it names.</param>
    /// <param name="withSourceControlSection">Adds the GlobalSection that TFVC
    /// used to write, which is one of the things the survey looks for.</param>
    public string WriteClassicSolution(
        string relativePath,
        IEnumerable<FixtureSolutionEntry> entries,
        bool withSourceControlSection = false)
    {
        var solutionDirectory = Path.GetDirectoryName(GetPath(relativePath)) ?? RootDirectory;

        var builder = new StringBuilder();

        builder.AppendLine("Microsoft Visual Studio Solution File, Format Version 12.00");
        builder.AppendLine("# Visual Studio Version 17");

        foreach (var entry in entries)
        {
            var target = entry.IsFolderPath == true
                ? GetPath(entry.ProjectRelativePath) + Path.DirectorySeparatorChar
                : GetPath(entry.ProjectRelativePath);

            var relative = Path.GetRelativePath(solutionDirectory, target)
                .Replace('/', '\\');

            if (entry.IsFolderPath == true && relative.EndsWith('\\') == false)
            {
                relative += "\\";
            }

            builder.AppendLine(
                $"Project(\"{{{entry.TypeGuid}}}\") = \"{entry.Name}\", \"{relative}\", \"{{{Guid.NewGuid().ToString().ToUpperInvariant()}}}\"");
            builder.AppendLine("EndProject");
        }

        builder.AppendLine("Global");

        if (withSourceControlSection == true)
        {
            builder.AppendLine("\tGlobalSection(TeamFoundationVersionControl) = preSolution");
            builder.AppendLine("\t\tSccNumberOfProjects = 1");
            builder.AppendLine("\tEndGlobalSection");
        }

        builder.AppendLine("EndGlobal");

        return WriteFile(relativePath, builder.ToString());
    }

    /// <summary>
    /// A .slnx naming the projects given, as paths relative to the root.
    /// </summary>
    public string WriteSlnx(string relativePath, params string[] projectRelativePaths)
    {
        var solutionDirectory = Path.GetDirectoryName(GetPath(relativePath)) ?? RootDirectory;

        var builder = new StringBuilder();

        builder.AppendLine("<Solution>");

        foreach (var projectRelativePath in projectRelativePaths)
        {
            var relative = Path.GetRelativePath(solutionDirectory, GetPath(projectRelativePath))
                .Replace('\\', '/');

            builder.AppendLine($"  <Project Path=\"{relative}\" />");
        }

        builder.AppendLine("</Solution>");

        return WriteFile(relativePath, builder.ToString());
    }
}

/// <summary>
/// One project line in a fixture's classic .sln.
/// </summary>
public class FixtureSolutionEntry
{
    public FixtureSolutionEntry(
        string name,
        string projectRelativePath,
        string typeGuid = FixtureTree.CSharpProjectTypeGuid,
        bool isFolderPath = false)
    {
        Name = name;
        ProjectRelativePath = projectRelativePath;
        TypeGuid = typeGuid;
        IsFolderPath = isFolderPath;
    }

    public string Name { get; }

    /// <summary>
    /// Path to the project, relative to the root of the tree.  Turned into a
    /// solution-relative Windows-style path when the file is written.
    /// </summary>
    public string ProjectRelativePath { get; }

    public string TypeGuid { get; }

    /// <summary>
    /// True for a Web Site project, whose path is a folder with a trailing
    /// separator rather than a project file.
    /// </summary>
    public bool IsFolderPath { get; }
}
