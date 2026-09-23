namespace Benday.SolutionUtil.UnitTests;

/// <summary>
/// The fixture trees the survey, mergesolutions and generatepipelines tests run
/// against.
/// </summary>
public static class FixtureTrees
{
    /// <summary>
    /// A small version of the estate these commands were written for: a handful
    /// of components each with their own solution under a sln/ folder, two
    /// components that want the same name, a project copied into two solutions,
    /// a solution that names a project that isn't there, a Web Site project, a
    /// database project, a solution sitting at the root, a folder holding both a
    /// .sln and a .slnx, and the output of a previous mergesolutions run.
    /// </summary>
    public static FixtureTree CreateMigrationTree()
    {
        var tree = new FixtureTree();

        // output from a previous run.  Discovery has to walk straight past it,
        // otherwise the second run merges the first run's output into itself.
        tree.WriteFile("Everything.slnx",
            """
            <Solution>
              <Folder Name="/Stale/">
                <Project Path="Root/RootApp.csproj" />
              </Folder>
            </Solution>
            """);

        // a solution at the root: the component name comes from the file name
        tree.WriteSdkProject("Root/RootApp.csproj");
        tree.WriteClassicSolution("Root.sln", new[]
        {
            new FixtureSolutionEntry("RootApp", "Root/RootApp.csproj")
        });

        // ClaimBroker: a legacy project, a project copied in from another
        // component, and a project the solution names but that isn't on disk
        tree.WriteLegacyProject("Apps/ClaimBroker/src/ClaimBroker.Web.csproj");
        tree.WriteClassicSolution("Apps/ClaimBroker/sln/ClaimBroker.sln", new[]
        {
            new FixtureSolutionEntry("Solution Items", "Apps/ClaimBroker", FixtureTree.SolutionFolderTypeGuid),
            new FixtureSolutionEntry("ClaimBroker.Web", "Apps/ClaimBroker/src/ClaimBroker.Web.csproj"),
            new FixtureSolutionEntry("Shared", "Website/HomeGoQuote/lib/Shared.csproj"),
            new FixtureSolutionEntry("Missing", "Apps/ClaimBroker/src/Missing.csproj")
        });

        // a second component that wants the name ClaimBroker
        tree.WriteSdkProject("Broker/ClaimBroker/src/Broker.Core.csproj");
        tree.WriteSlnx(
            "Broker/ClaimBroker/sln/ClaimBroker.slnx",
            "Broker/ClaimBroker/src/Broker.Core.csproj");

        // a database project, which takes a Visual Studio workload to build
        tree.WriteSqlProject("Data/Warehouse/src/Warehouse.sqlproj");
        tree.WriteClassicSolution("Data/Warehouse/sln/Warehouse.sln", new[]
        {
            new FixtureSolutionEntry(
                "Warehouse", "Data/Warehouse/src/Warehouse.sqlproj", FixtureTree.SqlProjectTypeGuid)
        });

        // an ASP.NET Web Site project, which is a folder rather than a project
        tree.WriteFile("Legacy/Portal/site/web.config", "<configuration />");
        tree.WriteFile("Legacy/Portal/site/Default.aspx", "<%@ Page %>");
        tree.WriteLegacyProject("Legacy/Portal/src/Portal.Lib.csproj");
        tree.WriteClassicSolution("Legacy/Portal/sln/Portal.sln", new[]
        {
            new FixtureSolutionEntry(
                "Portal.Site", "Legacy/Portal/site", FixtureTree.WebSiteProjectTypeGuid, true),
            new FixtureSolutionEntry("Portal.Lib", "Legacy/Portal/src/Portal.Lib.csproj")
        });

        // a folder holding both a .sln and a .slnx: the .slnx wins
        tree.WriteSdkProject("Website/HomeGoQuote/lib/HomeGoQuote.Core.csproj");
        tree.WriteSdkProject("Website/HomeGoQuote/lib/Shared.csproj");
        tree.WriteClassicSolution("Website/HomeGoQuote/sln/HomeGoQuote.sln", new[]
        {
            new FixtureSolutionEntry("HomeGoQuote.Core", "Website/HomeGoQuote/lib/HomeGoQuote.Core.csproj")
        });
        tree.WriteSlnx(
            "Website/HomeGoQuote/sln/HomeGoQuote.slnx",
            "Website/HomeGoQuote/lib/HomeGoQuote.Core.csproj",
            "Website/HomeGoQuote/lib/Shared.csproj");

        // folders discovery is supposed to walk past
        tree.WriteFile("Apps/ClaimBroker/src/bin/Debug/ClaimBroker.Web.dll", "not a real assembly");
        tree.WriteFile("Apps/ClaimBroker/src/obj/project.assets.json", "{}");
        tree.WriteFile("packages/Newtonsoft.Json.12.0.3/Newtonsoft.Json.12.0.3.nupkg", "nupkg");
        tree.WriteFile("node_modules/left-pad/Ignored.sln", "this should never be read");

        return tree;
    }

    /// <summary>
    /// The value the survey has to find without ever printing.
    /// </summary>
    public const string SecretPasswordValue = "Sw0rdf1sh-DoNotPrint";

    /// <summary>
    /// A relative path just over the 200 character limit, built out of folder
    /// names short enough to stay well inside the per-name limit.
    /// </summary>
    public const string LongRelativePath =
        "Deep/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa/bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb/cccccccccccccccccccccccccccccccccccccccccccccccc/ddddddddddddddddddddddddddddddddddddddddddddddddd/readme.txt";

    /// <summary>
    /// A tree built to contain at least one of every kind the survey looks for,
    /// except the case collision, which needs a case-sensitive filesystem and so
    /// is built by the test that wants it.
    /// </summary>
    public static FixtureTree CreateSurveyTree()
    {
        var tree = new FixtureTree();

        // an ASP.NET Web Site project: a folder of source with no project file,
        // with a web.config holding a password in a connection string
        tree.WriteFile("Legacy/Site/web.config",
            $"""
            <configuration>
              <connectionStrings>
                <add name="Main" connectionString="Server=db;User Id=sa;Password={SecretPasswordValue};" />
              </connectionStrings>
            </configuration>
            """);
        tree.WriteFile("Legacy/Site/Default.aspx", "<%@ Page %>");
        tree.WriteFile("Legacy/Site/App_Code/Helper.cs", "public class Helper { }");
        tree.WriteFile("Legacy/Site/Bin/Contoso.Common.dll.refresh", "..\\packages\\Contoso.Common.dll");

        // an old-format project carrying its source control bindings, with a
        // packages.config, checked-in build output, a signing key, a setup
        // project and a leftover binding file
        tree.WriteLegacyProject("Legacy/App/App.csproj", true);
        tree.WriteFile("Legacy/App/packages.config",
            """
            <?xml version="1.0" encoding="utf-8"?>
            <packages>
              <package id="Newtonsoft.Json" version="12.0.3" targetFramework="net48" />
            </packages>
            """);
        tree.WriteFile("Legacy/App/bin/Debug/App.dll", "not a real assembly");
        tree.WriteFile("Legacy/App/App.vssscc", "binding");
        tree.WriteFile("Legacy/App/App.snk", "key");
        tree.WriteFile("Legacy/App/Setup.vdproj", "setup project");

        tree.WriteFile("Legacy/Legacy.sln",
            """
            Microsoft Visual Studio Solution File, Format Version 12.00
            Global
            	GlobalSection(TeamFoundationVersionControl) = preSolution
            		SccNumberOfProjects = 1
            	EndGlobalSection
            EndGlobal
            """);

        // a packages folder that came along with the source
        tree.WriteFile(
            "packages/Newtonsoft.Json.12.0.3/Newtonsoft.Json.12.0.3.nupkg", "nupkg");

        // the same project copied into two places
        tree.WriteSdkProject("Copies/One/Shared.csproj");
        tree.WriteSdkProject("Copies/Two/Shared.csproj");

        // a path long enough to break tooling on Windows
        tree.WriteFile(LongRelativePath, "long path");

        // a file big enough to be worth asking about.  SetLength writes a sparse
        // file, so this costs nothing on disk but reports the full length.
        var bigFilePath = tree.GetPath("Big/huge.bin");

        Directory.CreateDirectory(Path.GetDirectoryName(bigFilePath)!);

        using (var stream = File.Create(bigFilePath))
        {
            stream.SetLength(51L * 1024L * 1024L);
        }

        return tree;
    }
}
