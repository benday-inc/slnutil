using System.Text.RegularExpressions;

namespace Benday.SolutionUtil.Api.SolutionDiscovery;

/// <summary>
/// Walks a tree once and flags the things that will hurt during or after a
/// migration out of TFVC.
/// </summary>
/// <remarks>
/// This deliberately does not skip bin, obj or packages the way
/// <see cref="SolutionDiscoverer"/> does: checked-in build output and a
/// checked-in packages folder are two of the things it is looking for.
/// </remarks>
public class SurveyScanner
{
    /// <summary>
    /// The only folders the survey walks past.  Everything else is fair game.
    /// </summary>
    public static readonly string[] SkipFolderNames = new[] { ".git", ".vs", "node_modules" };

    /// <summary>
    /// A path this long is trouble on Windows even with long path support
    /// turned on, because plenty of tooling still uses the old APIs.
    /// </summary>
    public const int LongPathThreshold = 200;

    /// <summary>
    /// Anything over this is worth a second look before it goes into git.
    /// </summary>
    public const long LargeFileThresholdInBytes = 50L * 1024L * 1024L;

    /// <summary>
    /// Files bigger than this are not read looking for secrets.  A config file
    /// is never this big, and reading a huge one would cost more than it's worth.
    /// </summary>
    private const long MaxFileSizeToRead = 5L * 1024L * 1024L;

    private static readonly string[] _WebFormsExtensions =
        new[] { ".aspx", ".asmx", ".ashx", ".svc" };

    private static readonly string[] _ProjectFileExtensions =
        new[] { ".csproj", ".vbproj", ".fsproj" };

    private static readonly string[] _KeyFileExtensions =
        new[] { ".snk", ".pfx", ".p12" };

    private static readonly string[] _SccFileExtensions =
        new[] { ".vssscc", ".vspscc" };

    private static readonly string[] _UnbuildableExtensions =
        new[] { ".vbp", ".vdproj", ".wdproj" };

    /// <summary>
    /// A password written into a connection string or an app setting.  Only the
    /// fact that it matched is ever reported: the value itself is never read out
    /// of the match.
    /// </summary>
    private static readonly Regex _PasswordRegex = new(
        "(password|pwd)\\s*=\\s*[^;\"'\\s]",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>
    /// Scans the tree.
    /// </summary>
    public SurveyResult Scan(string rootDirectory, CancellationToken cancellationToken = default)
    {
        var root = Path.GetFullPath(rootDirectory);

        var returnValue = new SurveyResult()
        {
            RootDirectory = root
        };

        // project file name -> the relative paths it was found at
        var projectsByFileName = new Dictionary<string, List<string>>(
            StringComparer.OrdinalIgnoreCase);

        var directories = DirectoryWalker.GetDirectories(
            root,
            SkipFolderNames,
            (path, ex) => returnValue.Warnings.Add(
                $"Could not read folder '{DirectoryWalker.GetRelativePath(root, path)}'. {ex.Message}"),
            cancellationToken);

        foreach (var directory in directories)
        {
            cancellationToken.ThrowIfCancellationRequested();

            ScanDirectory(root, directory, returnValue, projectsByFileName);
        }

        AddDuplicateProjectHits(returnValue, projectsByFileName);

        returnValue.Hits.Sort((x, y) =>
        {
            var byKind = string.CompareOrdinal(x.Kind, y.Kind);

            return byKind != 0 ? byKind : string.CompareOrdinal(x.Path, y.Path);
        });

        return returnValue;
    }

    private void ScanDirectory(
        string root,
        string directory,
        SurveyResult result,
        Dictionary<string, List<string>> projectsByFileName)
    {
        FileInfo[] files;
        DirectoryInfo[] subdirectories;

        try
        {
            var info = new DirectoryInfo(directory);

            files = info.GetFiles();
            subdirectories = info.GetDirectories();
        }
        catch (Exception ex)
        {
            result.Warnings.Add(
                $"Could not read folder '{DirectoryWalker.GetRelativePath(root, directory)}'. {ex.Message}");

            return;
        }

        result.FilesScanned += files.Length;

        var directoryRelativePath = DirectoryWalker.GetRelativePath(root, directory);

        CheckCaseCollisions(result, directoryRelativePath, files, subdirectories);
        CheckWebSiteProject(result, directory, directoryRelativePath, files, subdirectories);
        CheckPackagesFolder(result, directory, directoryRelativePath, files, subdirectories);
        CheckBuildOutput(result, directory, directoryRelativePath, files, subdirectories);

        if (directoryRelativePath.Length > LongPathThreshold)
        {
            result.Hits.Add(new SurveyHit(
                SurveyKinds.LongPath, directoryRelativePath,
                $"{directoryRelativePath.Length} characters"));
        }

        foreach (var file in files)
        {
            ScanFile(root, file, result, projectsByFileName);
        }
    }

    private void ScanFile(
        string root,
        FileInfo file,
        SurveyResult result,
        Dictionary<string, List<string>> projectsByFileName)
    {
        var relativePath = DirectoryWalker.GetRelativePath(root, file.FullName);
        var extension = file.Extension;

        if (relativePath.Length > LongPathThreshold)
        {
            result.Hits.Add(new SurveyHit(
                SurveyKinds.LongPath, relativePath, $"{relativePath.Length} characters"));
        }

        long length;

        try
        {
            length = file.Length;
        }
        catch (Exception)
        {
            // the file went away between the listing and now
            length = 0;
        }

        if (length > LargeFileThresholdInBytes)
        {
            result.Hits.Add(new SurveyHit(
                SurveyKinds.LargeFile, relativePath,
                $"{length / (1024 * 1024)} MB"));
        }

        if (_KeyFileExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase) == true)
        {
            result.Hits.Add(new SurveyHit(SurveyKinds.KeyInSource, relativePath));
        }

        if (_SccFileExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase) == true)
        {
            result.Hits.Add(new SurveyHit(SurveyKinds.SccBinding, relativePath));
        }

        if (_UnbuildableExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase) == true)
        {
            result.Hits.Add(new SurveyHit(
                SurveyKinds.Unbuildable, relativePath, extension.ToLowerInvariant()));
        }

        if (string.Equals(file.Name, "packages.config", StringComparison.OrdinalIgnoreCase) == true)
        {
            result.Hits.Add(new SurveyHit(SurveyKinds.PackagesConfig, relativePath));
        }

        if (_ProjectFileExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase) == true)
        {
            ScanProjectFile(file, relativePath, length, result);

            if (projectsByFileName.TryGetValue(file.Name, out var paths) == false)
            {
                paths = new List<string>();

                projectsByFileName.Add(file.Name, paths);
            }

            paths.Add(relativePath);
        }
        else if (string.Equals(extension, ".sln", StringComparison.OrdinalIgnoreCase) == true)
        {
            ScanSolutionFile(file, relativePath, length, result);
        }

        if (IsConfigFileThatMightHoldASecret(file.Name) == true)
        {
            ScanForSecrets(file, relativePath, length, result);
        }
    }

    private void ScanProjectFile(
        FileInfo file, string relativePath, long length, SurveyResult result)
    {
        var contents = ReadText(file, length, relativePath, result);

        if (contents == null)
        {
            return;
        }

        if (SolutionFileParser.IsSdkStyle(file.FullName) == false)
        {
            result.Hits.Add(new SurveyHit(SurveyKinds.NonSdkProject, relativePath));
        }

        if (contents.Contains("<Scc", StringComparison.OrdinalIgnoreCase) == true)
        {
            result.Hits.Add(new SurveyHit(SurveyKinds.SccBinding, relativePath));
        }
    }

    private void ScanSolutionFile(
        FileInfo file, string relativePath, long length, SurveyResult result)
    {
        var contents = ReadText(file, length, relativePath, result);

        if (contents == null)
        {
            return;
        }

        if (contents.Contains(
            "TeamFoundationVersionControl", StringComparison.OrdinalIgnoreCase) == true)
        {
            result.Hits.Add(new SurveyHit(SurveyKinds.SccBinding, relativePath));
        }
    }

    private void ScanForSecrets(
        FileInfo file, string relativePath, long length, SurveyResult result)
    {
        var contents = ReadText(file, length, relativePath, result);

        if (contents == null)
        {
            return;
        }

        if (_PasswordRegex.IsMatch(contents) == true)
        {
            // the detail says what was found, never what the value was
            result.Hits.Add(new SurveyHit(
                SurveyKinds.SecretFile, relativePath, "password assignment"));
        }
    }

    private static bool IsConfigFileThatMightHoldASecret(string fileName)
    {
        if (string.Equals(fileName, "web.config", StringComparison.OrdinalIgnoreCase) == true ||
            string.Equals(fileName, "app.config", StringComparison.OrdinalIgnoreCase) == true)
        {
            return true;
        }

        return fileName.StartsWith("appsettings", StringComparison.OrdinalIgnoreCase) == true &&
            fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase) == true;
    }

    private static string? ReadText(
        FileInfo file, long length, string relativePath, SurveyResult result)
    {
        if (length > MaxFileSizeToRead)
        {
            return null;
        }

        try
        {
            return File.ReadAllText(file.FullName);
        }
        catch (Exception ex)
        {
            result.Warnings.Add($"Could not read '{relativePath}'. {ex.Message}");

            return null;
        }
    }

    private static void CheckCaseCollisions(
        SurveyResult result,
        string directoryRelativePath,
        FileInfo[] files,
        DirectoryInfo[] subdirectories)
    {
        var names = files.Select(x => x.Name)
            .Concat(subdirectories.Select(x => x.Name))
            .ToList();

        var groups = names
            .GroupBy(x => x, StringComparer.OrdinalIgnoreCase)
            .Where(x => x.Distinct(StringComparer.Ordinal).Count() > 1);

        foreach (var group in groups)
        {
            var distinct = group.Distinct(StringComparer.Ordinal)
                .OrderBy(x => x, StringComparer.Ordinal)
                .ToList();

            foreach (var name in distinct)
            {
                var others = distinct.Where(x => string.Equals(x, name, StringComparison.Ordinal) == false);

                result.Hits.Add(new SurveyHit(
                    SurveyKinds.CaseCollision,
                    Combine(directoryRelativePath, name),
                    string.Join("; ", others)));
            }
        }
    }

    private static void CheckWebSiteProject(
        SurveyResult result,
        string directory,
        string directoryRelativePath,
        FileInfo[] files,
        DirectoryInfo[] subdirectories)
    {
        var hasWebConfig = files.Any(
            x => string.Equals(x.Name, "web.config", StringComparison.OrdinalIgnoreCase));

        if (hasWebConfig == false)
        {
            return;
        }

        var hasWebForms = files.Any(
            x => _WebFormsExtensions.Contains(x.Extension, StringComparer.OrdinalIgnoreCase));

        if (hasWebForms == false)
        {
            return;
        }

        var hasProjectFile = files.Any(
            x => string.Equals(x.Extension, ".csproj", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(x.Extension, ".vbproj", StringComparison.OrdinalIgnoreCase));

        if (hasProjectFile == true)
        {
            return;
        }

        var details = new List<string>();

        if (subdirectories.Any(x => string.Equals(x.Name, "Bin", StringComparison.OrdinalIgnoreCase)) == true)
        {
            details.Add("Bin");
        }

        if (subdirectories.Any(x => string.Equals(x.Name, "App_Code", StringComparison.OrdinalIgnoreCase)) == true)
        {
            details.Add("App_Code");
        }

        if (HasRefreshFiles(directory) == true)
        {
            details.Add("*.refresh");
        }

        result.Hits.Add(new SurveyHit(
            SurveyKinds.WebSiteProject,
            directoryRelativePath,
            string.Join("; ", details)));
    }

    /// <summary>
    /// A Web Site project's assembly references live as .refresh files in Bin,
    /// so they are a level down from the folder that was matched.
    /// </summary>
    private static bool HasRefreshFiles(string directory)
    {
        try
        {
            if (Directory.GetFiles(directory, "*.refresh").Length > 0)
            {
                return true;
            }

            var bin = Path.Combine(directory, "Bin");

            return Directory.Exists(bin) == true &&
                Directory.GetFiles(bin, "*.refresh").Length > 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static void CheckPackagesFolder(
        SurveyResult result,
        string directory,
        string directoryRelativePath,
        FileInfo[] files,
        DirectoryInfo[] subdirectories)
    {
        if (string.Equals(
            Path.GetFileName(directory.TrimEnd(Path.DirectorySeparatorChar)),
            "packages", StringComparison.OrdinalIgnoreCase) == false)
        {
            return;
        }

        var hasPackages = files.Any(
            x => string.Equals(x.Extension, ".nupkg", StringComparison.OrdinalIgnoreCase));

        if (hasPackages == false && subdirectories.Length == 0)
        {
            return;
        }

        result.Hits.Add(new SurveyHit(
            SurveyKinds.PackagesCheckedIn, directoryRelativePath));
    }

    private static void CheckBuildOutput(
        SurveyResult result,
        string directory,
        string directoryRelativePath,
        FileInfo[] files,
        DirectoryInfo[] subdirectories)
    {
        var name = Path.GetFileName(directory.TrimEnd(Path.DirectorySeparatorChar));

        if (string.Equals(name, "bin", StringComparison.OrdinalIgnoreCase) == false &&
            string.Equals(name, "obj", StringComparison.OrdinalIgnoreCase) == false)
        {
            return;
        }

        var parent = Path.GetDirectoryName(directory.TrimEnd(Path.DirectorySeparatorChar));

        if (string.IsNullOrEmpty(parent) == true || IsNextToAProjectFile(parent) == false)
        {
            return;
        }

        var fileCount = files.Length;

        foreach (var subdirectory in subdirectories)
        {
            fileCount += CountFiles(subdirectory.FullName);
        }

        if (fileCount == 0)
        {
            return;
        }

        result.Hits.Add(new SurveyHit(
            SurveyKinds.BuildOutputCheckedIn,
            directoryRelativePath,
            $"{fileCount} files"));
    }

    private static bool IsNextToAProjectFile(string directory)
    {
        try
        {
            return Directory.GetFiles(directory, "*.*")
                .Any(x => x.EndsWith("proj", StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static int CountFiles(string directory)
    {
        try
        {
            return Directory.GetFiles(directory, "*", SearchOption.AllDirectories).Length;
        }
        catch (Exception)
        {
            return 0;
        }
    }

    private static void AddDuplicateProjectHits(
        SurveyResult result, Dictionary<string, List<string>> projectsByFileName)
    {
        foreach (var entry in projectsByFileName)
        {
            if (entry.Value.Count < 2)
            {
                continue;
            }

            foreach (var path in entry.Value)
            {
                result.Hits.Add(new SurveyHit(
                    SurveyKinds.DuplicateProject, path, $"{entry.Value.Count} copies"));
            }
        }
    }

    private static string Combine(string directoryRelativePath, string name)
    {
        return directoryRelativePath.Length == 0 ? name : $"{directoryRelativePath}/{name}";
    }
}
