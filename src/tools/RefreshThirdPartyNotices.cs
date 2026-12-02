#!/usr/bin/env -S dotnet run --file
#:property TargetFramework=net11.0
#:property IsAotCompatible=false
#:property PublishAot=false
#:include ScriptProcess.cs

// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Scripts;

// Rebuilds the viewer's notices from the restored NuGet graph. With --push, a changed result is committed to a branch
// and sent as an auto-merging pull request using the repository's GitHub App.
// Usage: dotnet run --file src/tools/RefreshThirdPartyNotices.cs -- [--push]
const int TimeoutMinutes = 20;

// The three heads share one notices file, so its packages are the union of what each head restores. The Linux head names the data components.
string[] appProjects = ["src/HyperPdf.Head.Linux/HyperPdf.Head.Linux.csproj", "src/HyperPdf.Head.Windows/HyperPdf.Head.Windows.csproj", "src/HyperPdf.Head.MacOS/HyperPdf.Head.MacOS.csproj"];

const string CommitMessage = "chore(deps): refresh third-party notices";

const string NoticesBranch = "chore/refresh-third-party-notices";

const string PullRequestBody = """
    ## Summary
    Refreshes the third-party notices from the packages the viewer restores now.

    ## Why
    A change on `main` altered the package set or versions, so the notices no longer matched.

    ## Breaking changes
    None.
    """;

const string ViewerNotices = "src/licenses/notices/HyperPdf.md";

const string RepositoryNotices = "LICENSE_THIRDPARTY";

var root = ScriptProcess.Root();

var push = args.Contains("--push");

var scratch = Path.Combine(Path.GetTempPath(), $"hyperpdf-notices-{Environment.ProcessId}");

using var cancellation = new CancellationTokenSource(TimeSpan.FromMinutes(TimeoutMinutes));

var token = cancellation.Token;

try
{
    var status = await GenerateAsync(appProjects);
    return status == 0 && push ? await PushAsync() : status;
}
finally
{
    if (Directory.Exists(scratch))
    {
        Directory.Delete(scratch, true);
    }
}

// Restores the projects, keeps a copy of each assets file, then writes the notices of all of them into one file. The assets files
// stay in their default places: moving them with a global MSBuildProjectExtensionsPath would also move every referenced
// project's file to the same path. The first project names the data components.
async Task<int> GenerateAsync(string[] projects)
{
    var assets = new List<string>();
    foreach (var project in projects)
    {
        var projectPath = Path.Combine(root, project);
        var restored = await ScriptProcess.RunAsync(ScriptProcess.Dotnet, ["restore", projectPath, "-v", "q", "--nologo"], root, token);
        if (restored != 0)
        {
            return restored;
        }

        var assetsFile = (await ScriptProcess.CaptureAsync(ScriptProcess.Dotnet, ["msbuild", projectPath, "-getProperty:ProjectAssetsFile", "-nologo"], root, token)).Trim();
        var copy = Path.Combine(scratch, Path.GetFileNameWithoutExtension(project), "project.assets.json");
        _ = Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
        File.Copy(assetsFile, copy, true);
        assets.Add(copy);
    }

    var components = (await ScriptProcess.CaptureAsync(ScriptProcess.Dotnet, ["msbuild", Path.Combine(root, projects[0]), "-getProperty:NoticesComponents", "-nologo"], root, token)).Trim();
    var generate = new List<string>
    {
        "run", "--file", Path.Combine(root, "src", "tools", "GenerateThirdPartyNotices.cs"), "--",
        "--out", Path.Combine(root, ViewerNotices),
        "--licences", Path.Combine(root, "src", "licenses"),
        "--project-licence", Path.Combine(root, "LICENSE"),
        "--project-name", "HyperPDF",
    };
    foreach (var assetsFile in assets)
    {
        generate.Add("--assets");
        generate.Add(assetsFile);
    }

    foreach (var id in components.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
    {
        generate.Add("--component");
        generate.Add(id);
    }

    var result = await ScriptProcess.RunAsync(ScriptProcess.Dotnet, generate, root, token);
    if (result == 0)
    {
        File.Copy(Path.Combine(root, ViewerNotices), Path.Combine(root, RepositoryNotices), overwrite: true);
    }

    return result;
}

// Commits the notices when they changed and opens a pull request that merges itself once CI passes.
async Task<int> PushAsync()
{
    var changed = (await ScriptProcess.CaptureAsync("git", ["status", "--porcelain", "--", ViewerNotices, RepositoryNotices], root, token)).Trim();
    if (changed.Length == 0)
    {
        Console.WriteLine("The notices are already current.");
        return 0;
    }

    var baseBranch = (await ScriptProcess.CaptureAsync("git", ["rev-parse", "--abbrev-ref", "HEAD"], root, token)).Trim();

    // The branch ruleset blocks direct pushes. Reusing one branch means a newer refresh replaces the open pull request instead of opening another.
    string[][] steps =
    [
        ["config", "user.name", "github-actions[bot]"],
        ["config", "user.email", "41898282+github-actions[bot]@users.noreply.github.com"],
        ["add", "--", ViewerNotices, RepositoryNotices],
        ["commit", "-m", CommitMessage],
        ["push", "--force", "origin", $"HEAD:refs/heads/{NoticesBranch}"],
    ];
    foreach (var step in steps)
    {
        var code = await ScriptProcess.RunAsync("git", step, root, token);
        if (code != 0)
        {
            return code;
        }
    }

    var open = (await ScriptProcess.CaptureAsync("gh", ["pr", "list", "--head", NoticesBranch, "--base", baseBranch, "--state", "open", "--json", "number", "--jq", "length"], root, token)).Trim();
    if (open == "0")
    {
        var created = await ScriptProcess.RunAsync("gh", ["pr", "create", "--head", NoticesBranch, "--base", baseBranch, "--title", CommitMessage, "--body", PullRequestBody], root, token);
        if (created != 0)
        {
            return created;
        }
    }

    return await ScriptProcess.RunAsync("gh", ["pr", "merge", NoticesBranch, "--auto", "--squash"], root, token);
}
