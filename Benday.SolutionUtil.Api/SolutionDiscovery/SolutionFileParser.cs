using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Benday.SolutionUtil.Api.SolutionDiscovery;

/// <summary>
/// Reads the project entries out of a .sln or a .slnx without needing an SDK
/// installed and without spawning a process.
/// </summary>
/// <remarks>
/// <see cref="SolutionAnalyzer"/> shells out to 'dotnet sln list', which cannot
/// see Web Site projects or project type GUIDs -- and the whole point of the
/// survey and migration commands is the project types that dotnet doesn't
/// understand.  This parser is deliberately forgiving: configurations,
/// platforms, nested-project mappings and anything else in the file are ignored,
/// and a file it can't read produces a warning rather than an exception.
/// </remarks>
public class SolutionFileParser
{
    /// <summary>
    /// Solution folders are Project() entries too.  They are not projects.
    /// </summary>
    public const string SolutionFolderTypeGuid = "2150E333-8FDC-42A3-9474-1A3956D46DE8";

    /// <summary>
    /// ASP.NET Web Site projects.  The path on these is a folder.
    /// </summary>
    public const string WebSiteProjectTypeGuid = "E24C65DC-7377-472B-9ABA-BC803B73C61A";

    private static readonly string[] _DotNetProjectExtensions =
        new[] { ".csproj", ".vbproj", ".fsproj" };

    private static readonly string[] _DataToolsProjectExtensions =
        new[] { ".sqlproj", ".dtproj", ".rptproj", ".dwproj" };

    /// <summary>
    /// Matches the Project() lines in a classic .sln.  The trailing GUID is
    /// optional on purpose: a malformed line still gives up a usable path.
    /// </summary>
    private static readonly Regex _ProjectLineRegex = new(
        "^\\s*Project\\(\"\\{(?<type>[^}]*)\\}\"\\)\\s*=\\s*\"(?<name>[^\"]*)\"\\s*,\\s*\"(?<path>[^\"]*)\"",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>
    /// Matches the opening Project element of a project file so that the Sdk
    /// attribute can be looked for.  Reading the file as text rather than as XML
    /// keeps a project file with a broken or unusual encoding from throwing.
    /// </summary>
    private static readonly Regex _ProjectElementRegex = new(
        "<Project(\\s[^>]*)?>",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex _SdkAttributeRegex = new(
        "\\bSdk\\s*=",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>
    /// Reads the projects out of a solution file.
    /// </summary>
    /// <param name="solutionPath">Path to a .sln or .slnx file.</param>
    /// <returns>The projects and any warnings.  Never throws.</returns>
    public SolutionParseResult Parse(string solutionPath)
    {
        var returnValue = new SolutionParseResult();

        if (string.IsNullOrWhiteSpace(solutionPath) == true)
        {
            returnValue.Warnings.Add("No solution path was supplied.");

            return returnValue;
        }

        if (File.Exists(solutionPath) == false)
        {
            returnValue.Warnings.Add($"Solution file does not exist. '{solutionPath}'");

            return returnValue;
        }

        var solutionDirectory =
            Path.GetDirectoryName(Path.GetFullPath(solutionPath)) ?? string.Empty;

        try
        {
            if (string.Equals(
                Path.GetExtension(solutionPath), ".slnx",
                StringComparison.OrdinalIgnoreCase) == true)
            {
                ParseSlnx(solutionPath, solutionDirectory, returnValue);
            }
            else
            {
                ParseSln(solutionPath, solutionDirectory, returnValue);
            }
        }
        catch (Exception ex)
        {
            returnValue.Warnings.Add(
                $"Could not read solution file '{solutionPath}'. {ex.Message}");
        }

        return returnValue;
    }

    private void ParseSln(
        string solutionPath, string solutionDirectory, SolutionParseResult result)
    {
        var lines = File.ReadAllLines(solutionPath);

        foreach (var line in lines)
        {
            if (line.StartsWith("Project(", StringComparison.OrdinalIgnoreCase) == false)
            {
                continue;
            }

            var match = _ProjectLineRegex.Match(line);

            if (match.Success == false)
            {
                result.Warnings.Add(
                    $"Could not read a project line in '{solutionPath}'. {line.Trim()}");

                continue;
            }

            var typeGuid = match.Groups["type"].Value;

            if (string.Equals(
                typeGuid, SolutionFolderTypeGuid,
                StringComparison.OrdinalIgnoreCase) == true)
            {
                // solution folders are not projects
                continue;
            }

            var isWebSite = string.Equals(
                typeGuid, WebSiteProjectTypeGuid,
                StringComparison.OrdinalIgnoreCase) == true;

            var project = CreateProject(
                solutionDirectory,
                match.Groups["name"].Value,
                match.Groups["path"].Value,
                isWebSite,
                result);

            if (project != null)
            {
                result.Projects.Add(project);
            }
        }
    }

    private void ParseSlnx(
        string solutionPath, string solutionDirectory, SolutionParseResult result)
    {
        var document = XDocument.Load(solutionPath);

        if (document.Root == null)
        {
            result.Warnings.Add($"Solution file is empty. '{solutionPath}'");

            return;
        }

        // Project elements sit at the root or inside Folder elements at any
        // depth.  Descendants() covers both without caring which.
        foreach (var element in document.Root.Descendants("Project"))
        {
            var path = element.Attribute("Path")?.Value;

            if (string.IsNullOrWhiteSpace(path) == true)
            {
                result.Warnings.Add(
                    $"A Project element in '{solutionPath}' has no Path attribute.");

                continue;
            }

            var name = Path.GetFileNameWithoutExtension(NormalizeSeparators(path));

            var project = CreateProject(
                solutionDirectory, name, path, false, result);

            if (project != null)
            {
                result.Projects.Add(project);
            }
        }
    }

    private DiscoveredProject? CreateProject(
        string solutionDirectory,
        string name,
        string rawPath,
        bool isWebSite,
        SolutionParseResult result)
    {
        var normalized = NormalizeSeparators(rawPath).TrimEnd(Path.DirectorySeparatorChar);

        if (normalized.Length == 0)
        {
            result.Warnings.Add($"Project '{name}' has an empty path.");

            return null;
        }

        if (normalized.StartsWith("http://", StringComparison.OrdinalIgnoreCase) == true ||
            normalized.StartsWith("https://", StringComparison.OrdinalIgnoreCase) == true)
        {
            // an IIS-hosted Web Site project.  There is nothing on disk to point at.
            return new DiscoveredProject()
            {
                Name = name,
                ProjectPath = rawPath,
                Kind = ProjectKind.WebSite,
                Exists = false,
                IsSdkStyle = false
            };
        }

        string fullPath;

        try
        {
            fullPath = Path.GetFullPath(Path.Combine(solutionDirectory, normalized));
        }
        catch (Exception ex)
        {
            result.Warnings.Add($"Project '{name}' has an unusable path. {ex.Message}");

            return null;
        }

        var kind = isWebSite == true ? ProjectKind.WebSite : GetKindFromExtension(fullPath);

        var exists = kind == ProjectKind.WebSite
            ? Directory.Exists(fullPath)
            : File.Exists(fullPath);

        return new DiscoveredProject()
        {
            Name = name,
            ProjectPath = fullPath,
            Kind = kind,
            Exists = exists,
            IsSdkStyle = exists == true && kind != ProjectKind.WebSite && IsSdkStyle(fullPath)
        };
    }

    private static ProjectKind GetKindFromExtension(string path)
    {
        var extension = Path.GetExtension(path);

        if (_DotNetProjectExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase) == true)
        {
            return ProjectKind.DotNet;
        }

        if (_DataToolsProjectExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase) == true)
        {
            return ProjectKind.DataTools;
        }

        if (extension.Length == 0)
        {
            // no extension means the solution is pointing at a folder, which is
            // what a Web Site project entry looks like when the type GUID is
            // missing or wasn't checked
            return ProjectKind.WebSite;
        }

        return ProjectKind.Other;
    }

    /// <summary>
    /// True when the project file's root element carries an Sdk attribute.
    /// </summary>
    public static bool IsSdkStyle(string projectPath)
    {
        try
        {
            var contents = File.ReadAllText(projectPath);

            var match = _ProjectElementRegex.Match(contents);

            if (match.Success == false)
            {
                return false;
            }

            return _SdkAttributeRegex.IsMatch(match.Value);
        }
        catch (Exception)
        {
            // an unreadable project file is not an SDK-style project as far as
            // anything downstream is concerned
            return false;
        }
    }

    /// <summary>
    /// Solution files are written on Windows, so the paths in them use
    /// backslashes.  On macOS and Linux a backslash is an ordinary filename
    /// character, so it has to be swapped for the local separator before the
    /// path means anything.
    /// </summary>
    public static string NormalizeSeparators(string path)
    {
        return path
            .Replace('\\', Path.DirectorySeparatorChar)
            .Replace('/', Path.DirectorySeparatorChar);
    }
}
