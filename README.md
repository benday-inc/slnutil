# slnutil
A collection of utilities for working with .NET Solutions and Projects (.sln and .slnx).

[![NuGet](https://img.shields.io/nuget/v/slnutil.svg)](https://www.nuget.org/packages/slnutil/)
[![NuGet Downloads](https://img.shields.io/nuget/dt/slnutil.svg)](https://www.nuget.org/packages/slnutil/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)

Written by Benjamin Day  
Pluralsight Author | Microsoft MVP
https://www.benday.com  
https://www.honestcheetah.com  
info@benday.com  
YouTube: https://www.youtube.com/@_benday  

## Key features

* Create solutions and projects with unit tests & integration tests for... 
    * [ASP.NET Web API](https://dotnet.microsoft.com/en-us/apps/aspnet/apis) Projects with [xUnit](https://xunit.net)
    * [ASP.NET MVC](https://dotnet.microsoft.com/en-us/apps/aspnet/mvc) Projects with xUnit
    * [.NET MAUI](https://learn.microsoft.com/en-us/dotnet/maui/what-is-maui?view=net-maui-8.0) Projects with xUnit & the [.NET MAUI Community Toolkit](https://learn.microsoft.com/en-us/dotnet/communitytoolkit/maui/)
    * .NET MAUI Projects with sample application, viewmodels, and xunit tests. This uses the [Benday.Presentation.Controls](https://www.nuget.org/packages/Benday.Presentation.Controls) & [Benday.Presentation](https://www.nuget.org/packages/Benday.Presentation) libraries.
    * .NET Core Console application
    * Commands Utility application using [Benday.CommandsFramework](https://www.nuget.org/packages/Benday.CommandsFramework). This helps you to quickly write CLI utilities that run as a [dotnet tool](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-tool-install). 
* Create class diagrams for all or part of a project using [Mermaid](https://mermaid.js.org)
* Update the .NET Framework version for all projects in a solution
* Set or increment the assembly version for a project
* Set a project property value in a csproj file
* Deploy [Entity Framework Core](https://learn.microsoft.com/en-us/ef/core/) [Migrations](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/?tabs=dotnet-core-cli) from a DLL (aka. deploy migrations without the source code)
* Validate a connection string against SQL Server to make sure it connects
* Bulk rename files and folders
* Edit json from the command line
* Set the connection string in appsettings.json from the command line
* Generate C# classes from JSON
* Run SQL commands or script files against SQL Server
* Check and update versions in Bicep files
* Format XML files (single file or recursive)
* View assembly information
* And lots more...

## Suggestions, Problems, or Bugs?

*Got ideas for utilities you'd like to see? Found a bug? Let us know by submitting an issue https://github.com/benday-inc/slnutil/issues*. *Want to contribute? Submit a pull request.*

## Installing
The slnutil is distributed as a .NET Core Tool via NuGet. To install it go to the command prompt and type  
`dotnet tool install slnutil -g`


## Command line syntax

Arguments are typed in the POSIX long option form that git, docker and the dotnet CLI use:

```bash
slnutil setprojectproperty --propertyname Nullable --propertyvalue enable
slnutil setprojectproperty --propertyname=Nullable --propertyvalue=enable
slnutil formatxml --filename app.config --write
```

A boolean argument is a flag and takes no value. The older `/name:value` form still works but
is deprecated -- it prints a warning on stderr and will be removed in a future version.

Run `slnutil` for the command list, `slnutil <command> --help` for a command's arguments, or
`slnutil tui` for a terminal interface that lets you browse the commands, fill in a form, and
run it.

A command that fails exits with a non-zero exit code, so slnutil can be used in a script or a
build pipeline step.

## Commands
| Command Name | Description |
| --- | --- |
| [assemblyinfo](#assemblyinfo) | View assembly info for a DLL. |
| [rename](#rename) | Bulk rename for files and folders. |
| [classdiagram](#classdiagram) | Generate a class diagram for an assembly. |
| [cleanreferences](#cleanreferences) | Simplifies package references in a C# project file. Mostly this fixes stuff in the EF Core references that breaks Azure DevOps & GitHub builds like PrivateAssets and IncludeAssets directives. |
| [createsolution](#createsolution) | Create a solution and projects |
| [deployefmigrations](#deployefmigrations) | Deploy EF Core Migrations from DLL binaries. |
| [devtreeclean](#devtreeclean) | Clean development folder tree. Removes node_modules, .git, bin, obj, and TestResults folders. |
| [enablecodeanalysis](#enablecodeanalysis) | Enable Roslyn code analysis across a solution. Default mode creates/merges Directory.Build.props at the solution root. Use --per-project to install analyzers directly into each csproj (required for packages.config projects). |
| [findsolutions](#findsolutions) | Find solution files (sln and slnx) in a folder tree and optionally list projects with reference analysis. |
| [formatjson](#formatjson) | Formats JSON files |
| [formatxml](#formatxml) | Formats XML files |
| [generatepipelines](#generatepipelines) | Generate Azure DevOps build YAML for the solutions in a folder tree. Writes build.yml plus a templates/build-solution.yml jobs template. 'single' mode builds one solution -- by default the Everything.slnx that mergesolutions writes -- and 'jobs' mode writes one job per discovered solution. Solutions holding a Web Site project cannot be built this way and are skipped. |
| [getconnectionstring](#getconnectionstring) | Get database connection string in appsettings.json. |
| [classesfromjson](#classesfromjson) | Create C# classes from JSON with serialization attributes for System.Text.Json. |
| [listpackages-oldstyle](#listpackages-oldstyle) | Lists packages referenced in legacy style packages.config files. |
| [listsolutionprojects](#listsolutionprojects) | Gets list of projects in a solution. |
| [mergesolutions](#mergesolutions) | Find every solution in a folder tree and write one .slnx that references every project, so that MSBuild builds one project graph instead of running N solutions one after another. Each solution's projects go into a solution folder named after its component. Web Site projects are left out: the .slnx format cannot reference one. |
| [printfile](#printfile) | Reads a text file and prints it to the console character by character. This is helpful for diagnosing encoding issues and weird text issues. |
| [replacetoken](#replacetoken) | Replace token in file. |
| [runsql](#runsql) | Execute SQL command or SQL script file against a database. |
| [setconnectionstring](#setconnectionstring) | Set database connection string in appsettings.json. |
| [setframework](#setframework) | Set the target framework version on all projects. |
| [setjsonvalue](#setjsonvalue) | Set a string value in a json file. |
| [setpackageversion](#setpackageversion) | Changes NuGet package references in a C# project file to a new value. |
| [setprojectproperty](#setprojectproperty) | Set a project property value on all projects. |
| [setprojectversion](#setprojectversion) | Set the assembly and nuget package version property value on a project. |
| [sortpropertygroup](#sortpropertygroup) | Sorts the elements in a property group for a csproj file. |
| [sortreferences](#sortreferences) | Sorts the references in an item group for a csproj file. |
| [survey](#survey) | Scan a folder tree for the things that hurt during or after a migration out of TFVC: Web Site projects, non-SDK projects, checked-in packages and build output, source control bindings, unbuildable project types, keys and secrets, long paths, case collisions, large files and copied projects. Read-only. |
| [base64](#base64) | Encodes a string value as a base 64 string. |
| [touch](#touch) | Modifies a file's date to current date time or creates a new empty file if it doesn't exist. |
| [updatebicepversions](#updatebicepversions) | Reads bicep file or files and updates the api versions to latest. |
| [updategithubactionsversions](#updategithubactionsversions) | Reads a GitHub Actions YAML file and updates the action versions to latest. Set GITHUB_TOKEN or GH_TOKEN to avoid GitHub's anonymous API rate limit. |
| [validateconnectionstring](#validateconnectionstring) | Validate that specified connection string can connect to SQL Server. |
| [wildcardreference](#wildcardreference) | Changes package references in a C# project file to use wildcard version rather than fixed version number. |
| [snippetize](#snippetize) | Reads a block of text from the clipboard and formats it for use in a VSCode snippet. |
## <a name="assemblyinfo"></a> assemblyinfo
**View assembly info for a DLL.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| filename | Required | String | Assembly to view |
## <a name="rename"></a> rename
**Bulk rename for files and folders.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| rootdir | Optional | String | Starting directory for the rename operation |
| from | Required | String | String to search for and replace |
| to | Required | String | Replacement value |
| prefix | Optional | String | Prefix all matching values with this value |
| preview | Optional | Boolean | Preview changes |
| recursive | Optional | Boolean | Recurse the directory tree |
## <a name="classdiagram"></a> classdiagram
**Generate a class diagram for an assembly.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| namespace | Optional | String | Filter by namespace |
| filename | Required | String | Path to assembly that you want a class diagram for. |
| hideinheritance | Optional | Boolean | Hide inheritance relationships. |
| typenamesmatchexact | Optional | Boolean | Exact match for type names.  Default is contains. |
| localonly | Optional | Boolean | Only show methods and properties that are declared locally. Don't show inherited members. |
| typenames | Optional | String | Show types that exist in this comma separated list. Default search is contains match that matches by substring. |
## <a name="cleanreferences"></a> cleanreferences
**Simplifies package references in a C# project file. Mostly this fixes stuff in the EF Core references that breaks Azure DevOps & GitHub builds like PrivateAssets and IncludeAssets directives.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| solutionpath | Optional | String | Solution file to use |
| preview | Optional | Boolean | Preview changes only |
## <a name="createsolution"></a> createsolution
**Create a solution and projects**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| rootdir | Optional | String | Starting directory. If not supplied, the tool uses the current directory. |
| type | Required | String | Type of solution to create. Valid values are: webapi, mvc, console, commands, maui, maui-demo |
| namespace | Required | String | This is the root namespace for the solution.  For example: Benday.SampleApp |
| verbose | Optional | Boolean | verbose |
## <a name="deployefmigrations"></a> deployefmigrations
**Deploy EF Core Migrations from DLL binaries.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| binariesdir | Optional | String | Path to EF Core migration binaries. Defaults to current directory. |
| startupdll | Optional | String | Path to EF Core startup DLL. |
| migrationsdll | Optional | String | Path to EF Core migrations DLL. |
| dbcontextname | Optional | String | Name of the EF Core DbContext class. |
| namespace | Optional | String | Root namespace of the EF Core migrations DLL. |
| verbose | Optional | Boolean | Output results as comma-separated values |
## <a name="devtreeclean"></a> devtreeclean
**Clean development folder tree. Removes node_modules, .git, bin, obj, and TestResults folders.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| rootdir | Optional | String | Starting directory. If not supplied, the tool uses the current directory. |
| keepgit | Optional | Boolean | If true, skips delete of .git folders and preserves any git repositories. Default value is true. Set this value to false to delete .git folders. |
| keepnodemodules | Optional | Boolean | If true, skips delete of node_modules folders. Default value is false. |
## <a name="enablecodeanalysis"></a> enablecodeanalysis
**Enable Roslyn code analysis across a solution. Default mode creates/merges Directory.Build.props at the solution root. Use --per-project to install analyzers directly into each csproj (required for packages.config projects).**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| solutionpath | Optional | String | Solution to update. If omitted, searches the current directory for a .sln or .slnx file. |
| analysis-level | Optional | String | Value for the AnalysisLevel MSBuild property. Default 'latest-Recommended' surfaces meaningful diagnostics out-of-the-box. Use 'latest-Minimum' to start very quiet, or 'latest-All' / 'latest' for maximum coverage. |
| analyzer-version | Optional | String | Version of Microsoft.CodeAnalysis.NetAnalyzers to reference for .NET Framework projects. If omitted, queries nuget.org for the latest stable version. |
| codestyle-version | Optional | String | Version of Microsoft.CodeAnalysis.CSharp.CodeStyle to reference for .NET Framework projects (when --enforce-code-style is enabled). If omitted, queries nuget.org for the latest stable version. |
| enforce-code-style | Optional | Boolean | Enable code style enforcement (IDE* rules) during build. For .NET 5+ sets EnforceCodeStyleInBuild=true. For .NET Framework installs Microsoft.CodeAnalysis.CSharp.CodeStyle. Default: true. |
| dry-run | Optional | Boolean | Preview what would change without writing any files. |
| create-editorconfig | Optional | Boolean | Also create a starter .editorconfig at the solution root if one doesn't already exist. |
| per-project | Optional | Boolean | Install analyzers into each project individually (modifies csproj + packages.config) instead of using Directory.Build.props. Required for solutions where projects use packages.config. |
| lang-version | Optional | String | If set, writes <LangVersion> to each project (e.g. '9.0', 'latest'). Unblocks IDE rules whose remedy needs newer C# syntax (e.g. IDE0062 needs C# 8+). Leave unset to keep the compiler default. |
| keep-existing-rulesets | Optional | Boolean | By default this command removes any <CodeAnalysisRuleSet> elements from each csproj because they typically silence Roslyn analyzers (e.g. the VS-scaffolded MinimumRecommendedRules.ruleset). Pass this flag to leave them in place. |
## <a name="findsolutions"></a> findsolutions
**Find solution files (sln and slnx) in a folder tree and optionally list projects with reference analysis.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| rootdir | Optional | String | Path to start search from.  Defaults to current directory. |
| listprojects | Optional | Boolean | List projects in solutions |
| csv | Optional | Boolean | Output results as comma-separated values |
| json | Optional | Boolean | Output results as JSON |
| skipreferences | Optional | Boolean | Skip checking project references when listing projects in solutions |
## <a name="formatjson"></a> formatjson
**Formats JSON files**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| filename | Optional | String | Path to file or wildcard to files |
| recursive | Optional | Boolean | Apply to matching files recursively |
| write | Optional | Boolean | Write changes back to the file |
## <a name="formatxml"></a> formatxml
**Formats XML files**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| filename | Optional | String | Path to file or wildcard to files |
| recursive | Optional | Boolean | Apply to matching files recursively |
| write | Optional | Boolean | Write changes back to the file |
## <a name="generatepipelines"></a> generatepipelines
**Generate Azure DevOps build YAML for the solutions in a folder tree. Writes build.yml plus a templates/build-solution.yml jobs template. 'single' mode builds one solution -- by default the Everything.slnx that mergesolutions writes -- and 'jobs' mode writes one job per discovered solution. Solutions holding a Web Site project cannot be built this way and are skipped.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| rootdir | Optional | String | Repository root. Defaults to the current directory. |
| mode | Optional | String | 'single' for one job that builds one solution, 'jobs' for one job per discovered solution. Defaults to 'single'. |
| solution | Optional | String | Solution to build in 'single' mode. Defaults to Everything.slnx at the root, which is what mergesolutions writes. |
| output | Optional | String | Folder to write the YAML to. Defaults to '.pipelines' under the root. |
| vmimage | Optional | String | Hosted agent image. Defaults to 'windows-latest'. |
| configuration | Optional | String | Build configuration. Defaults to 'Release'. |
| preview | Optional | Boolean | Print each file's path and content without writing anything. |
## <a name="getconnectionstring"></a> getconnectionstring
**Get database connection string in appsettings.json.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| filename | Optional | String | Path to json config file |
| name | Required | String | Name of the connection string to get |
## <a name="classesfromjson"></a> classesfromjson
**Create C# classes from JSON with serialization attributes for System.Text.Json.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| filename | Optional | String | Optional: file source for the JSON to convert to C# classes. |
| clipboard | Optional | Boolean | Optional: read JSON from clipboard instead of a file or console input. |
| innerclasses | Optional | Boolean | Optional: generate inner classes for nested JSON objects. |
## <a name="listpackages-oldstyle"></a> listpackages-oldstyle
**Lists packages referenced in legacy style packages.config files.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| rootdir | Optional | String | Path to start search from |
## <a name="listsolutionprojects"></a> listsolutionprojects
**Gets list of projects in a solution.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| solutionpath | Optional | String | Solution to examine. If this value is not supplied, the tool searches for a sln file automatically. |
| pathonly | Optional | Boolean | Only show the project paths. Don't show the framework versions. |
## <a name="mergesolutions"></a> mergesolutions
**Find every solution in a folder tree and write one .slnx that references every project, so that MSBuild builds one project graph instead of running N solutions one after another. Each solution's projects go into a solution folder named after its component. Web Site projects are left out: the .slnx format cannot reference one.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| rootdir | Optional | String | Folder to search. The merged solution is written here. Defaults to the current directory. |
| name | Optional | String | Name of the merged solution, without the extension. Defaults to 'Everything'. |
| filters | Optional | Boolean | Also write one .slnf solution filter per component next to the merged solution. A .slnf that points at a .slnx needs .NET SDK 9.0.200 or later: 'dotnet build' on the .NET 8 SDK rejects the .slnx with MSB5010. Check that your version of Visual Studio opens one before relying on them there. |
| preview | Optional | Boolean | Print what would be written without writing anything. |
## <a name="printfile"></a> printfile
**Reads a text file and prints it to the console character by character. This is helpful for diagnosing encoding issues and weird text issues.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| input | Required | String | Path to the text file to read and print. |
## <a name="replacetoken"></a> replacetoken
**Replace token in file.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| filename | Required | String | Path to file |
| token | Required | String | Token to replace |
| value | Required | String | String value to set |
## <a name="runsql"></a> runsql
**Execute SQL command or SQL script file against a database.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| connectionstring | Required | String | Connection string to the database |
| query | Optional | String | SQL query to execute |
| sqlfile | Optional | String | Path to SQL file to execute |
| display | Optional | Boolean | Display results of query (for SELECT statements) |
## <a name="setconnectionstring"></a> setconnectionstring
**Set database connection string in appsettings.json.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| filename | Optional | String | Path to json config file |
| name | Required | String | Name of the connection string to set |
| value | Required | String | Connection string value |
## <a name="setframework"></a> setframework
**Set the target framework version on all projects.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| solutionpath | Optional | String | Solution to examine. If this value is not supplied, the tool searches for a sln file automatically. |
| version | Required | String | Framework version to set projects to. |
## <a name="setjsonvalue"></a> setjsonvalue
**Set a string value in a json file.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| filename | Optional | String | Path to json config file |
| level1 | Required | String | First level json property name to set |
| level2 | Optional | String | Second level json property name to set |
| level3 | Optional | String | Third level json property name to set |
| level4 | Optional | String | Fourth level json property name to set |
| value | Optional | String | String value to set |
| increment-int | Optional | Boolean | Increment the existing value or use the '/value' as the value if it does not exist or isn't an integer. |
| increment-minor-version | Optional | Boolean | Increment the minor version of the existing value or use the '/value' as the value if it does not exist or isn't an integer. |
| increment-patch-version | Optional | Boolean | Increment the patch version of the existing value or use the '/value' as the value if it does not exist or isn't an integer. |
| bool | Optional | Boolean | Set value into the json as boolean |
## <a name="setpackageversion"></a> setpackageversion
**Changes NuGet package references in a C# project file to a new value.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| solutionpath | Optional | String | Solution file to use |
| preview | Optional | Boolean | Preview changes only |
| filter | Optional | String | Filter package by name. If package name starts with this value, it gets updated. |
| version | Required | String | Package version to reference |
## <a name="setprojectproperty"></a> setprojectproperty
**Set a project property value on all projects.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| solutionpath | Optional | String | Solution to examine. If this value is not supplied, the tool searches for a sln file automatically. |
| propertyname | Required | String | Name of the property to set. |
| propertyvalue | Required | String | Value for the property. |
## <a name="setprojectversion"></a> setprojectversion
**Set the assembly and nuget package version property value on a project.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| solutionpath | Optional | String | Solution to examine. If this value is not supplied, the tool searches for a sln file automatically. |
| project | Required | String | Project name to update. |
| increment | Optional | Boolean | Increment the minor value. |
| value | Optional | String | Value for the property. |
## <a name="sortpropertygroup"></a> sortpropertygroup
**Sorts the elements in a property group for a csproj file.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| project | Optional | String | Project file to edit. If this value is not supplied, the tool looks for a csproj file in the current directory. |
## <a name="sortreferences"></a> sortreferences
**Sorts the references in an item group for a csproj file.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| project | Optional | String | Project file to edit. If this value is not supplied, the tool looks for a csproj file in the current directory. |
## <a name="survey"></a> survey
**Scan a folder tree for the things that hurt during or after a migration out of TFVC: Web Site projects, non-SDK projects, checked-in packages and build output, source control bindings, unbuildable project types, keys and secrets, long paths, case collisions, large files and copied projects. Read-only.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| rootdir | Optional | String | Folder to scan. Defaults to the current directory. |
| output | Optional | String | Path to write a CSV of every hit to. One row per hit: Kind, Path, Detail. |
## <a name="base64"></a> base64
**Encodes a string value as a base 64 string.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| value | Required | String | Value to encode as base64 |
## <a name="touch"></a> touch
**Modifies a file's date to current date time or creates a new empty file if it doesn't exist.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| filename | Required | String | Path to file |
## <a name="updatebicepversions"></a> updatebicepversions
**Reads bicep file or files and updates the api versions to latest.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| filename | Optional | String | Name of the bicep file, if you want to update just one file. |
| previewversions | Optional | Boolean | Allow preview versions for resources. |
| preview | Optional | Boolean | Do not save changes only preview the changes. |
## <a name="updategithubactionsversions"></a> updategithubactionsversions
**Reads a GitHub Actions YAML file and updates the action versions to latest. Set GITHUB_TOKEN or GH_TOKEN to avoid GitHub's anonymous API rate limit.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| filename | Optional | String | Name of the GitHub Actions YAML file to update. |
## <a name="validateconnectionstring"></a> validateconnectionstring
**Validate that specified connection string can connect to SQL Server.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| filename | Optional | String | Path to json config file |
| name | Required | String | Name of the connection string to validate |
## <a name="wildcardreference"></a> wildcardreference
**Changes package references in a C# project file to use wildcard version rather than fixed version number.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
| solutionpath | Optional | String | Solution file to use |
| preview | Optional | Boolean | Preview changes only |
| filter | Required | String | Filter package by name. If package name starts with this value, it gets updated. |
## <a name="snippetize"></a> snippetize
**Reads a block of text from the clipboard and formats it for use in a VSCode snippet.**
### Arguments
| Argument | Is Optional | Data Type | Description |
| --- | --- | --- | --- |
