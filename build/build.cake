var target = Argument("target", "Test");
var configuration = Argument("configuration", "Release");
var solution = Argument("solution", "../LogLens.sln");
//////////////////////////////////////////////////////////////////////
// TASKS
//////////////////////////////////////////////////////////////////////

Task("Clean")
    .Does(() =>
{
    DotNetClean(solution, new DotNetCleanSettings
    {
        Configuration = configuration,
    });
});

Task("Restore")
    .Does(() =>
{
    DotNetRestore(solution);
});

Task("Build")
    .Does(() =>
{
    DotNetBuild(solution, new DotNetBuildSettings
    {
        Configuration = configuration,
        NoRestore = true,
    });
});

Task("CoreTests")
    .Does(() =>
{
    DotNetTest("../tests/LogLens.Core.Tests/LogLens.Core.Tests.csproj", new DotNetTestSettings
    {
        Configuration = configuration,
        NoBuild = true,
    });
});

Task("InfrastructureTests")
    .Does(() =>
{
    DotNetTest("../tests/LogLens.Infrastructure.Tests/LogLens.Infrastructure.Tests.csproj", new DotNetTestSettings
    {
        Configuration = configuration,
        NoBuild = true,
    });
});

Task("DesktopTests")
    .Does(() =>
{
    DotNetTest("../tests/LogLens.Desktop.Tests/LogLens.Desktop.Tests.csproj", new DotNetTestSettings
    {
        Configuration = configuration,
        NoBuild = true,
    });
});

Task("ViewModelsTests")
    .Does(() =>
{
    DotNetTest("../tests/LogLens.ViewModels.Tests/LogLens.ViewModels.Tests.csproj", new DotNetTestSettings
    {
        Configuration = configuration,
        NoBuild = true,
    });
});

Task("Test")
    .IsDependentOn("CoreTests")
    .IsDependentOn("InfrastructureTests")
    .IsDependentOn("DesktopTests")
    .IsDependentOn("ViewModelsTests");

//////////////////////////////////////////////////////////////////////
// EXECUTION
//////////////////////////////////////////////////////////////////////

RunTarget(target);