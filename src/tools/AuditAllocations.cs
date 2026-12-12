#!/usr/bin/env -S dotnet run --file
#:property TargetFramework=net11.0
#:property IsAotCompatible=false
#:property PublishAot=false
#:include ScriptProcess.cs
#:include ToolPath.cs

// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Scripts;

// Build once, measure all requested filters in one process, then explain the trace.
var toolRoot = ScriptProcess.Root();

if (args.Contains("--help"))
{
    Console.WriteLine(
        "dotnet run --file src/tools/AuditAllocations.cs -- [--root worktree] [benchmark filters]");
    return 0;
}

using var cancellation = new CancellationTokenSource();

Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};

var token = cancellation.Token;

var root = toolRoot;

var filters = new List<string>();

for (var index = 0; index < args.Length; index++)
{
    if (args[index] == "--root")
    {
        index++;
        if (index == args.Length)
        {
            throw new ArgumentException("--root requires a checkout path.");
        }

        root = ToolPath.FullPath(args[index]);
    }
    else if (args[index] != "--filter")
    {
        filters.Add(args[index]);
    }
}

const string framework = "net11.0";

if (!string.Equals(root, toolRoot, StringComparison.Ordinal))
{
    var repository = await GitDirectoryAsync(toolRoot);
    var selectedRepository = await GitDirectoryAsync(root);
    if (!string.Equals(repository, selectedRepository, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
    {
        throw new ArgumentException("--root must select a worktree of this HyperPDF repository.");
    }
}

var project = Path.Combine(root, "src", "benchmarks", "HyperPdf.Benchmarks");

var output = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
    ".cache",
    "hyperpdf",
    "allocation-audits",
    Guid.NewGuid().ToString("N"));

_ = Directory.CreateDirectory(output);

Console.WriteLine($"Allocation evidence: {output}");

var build = await ScriptProcess.RunAsync(
    ScriptProcess.Dotnet,
    [
        "build",
        Path.Combine(project, "HyperPdf.Benchmarks.csproj"),
        "-c",
        "Release",
        "-f",
        framework,
        "-m:1",
        "/nr:false",
        "/p:UseSharedCompilation=false",
        "-v",
        "q",
        "-clp:ErrorsOnly",
        "--nologo"],
    root,
    token);

if (build != 0)
{
    return build;
}

if (filters.Count == 0)
{
    filters.Add("*");
}

var environment = new Dictionary<string, string?>
{
    ["DOTNET_EnableEventPipe"] = "1",
    ["DOTNET_EventPipeOutputPath"] = Path.Combine(output, "alloc-{pid}.nettrace"),
    ["DOTNET_EventPipeConfig"] = "Microsoft-Windows-DotNETRuntime:0x412A0011:5,HyperPdf.AllocationHarness:0xFFFFFFFFFFFFFFFF:5",
};

var harness = await ScriptProcess.RunAsync(
    ScriptProcess.Dotnet,
    [
        Path.Combine(project, "bin", "Release", framework, "HyperPdf.Benchmarks.dll"),
        "--alloc",
        "--filter",
        ..filters],
    root,
    token,
    environment);

if (Directory.GetFiles(output, "*.nettrace").Length == 0)
{
    Console.Error.WriteLine("No benchmark produced an allocation trace; nothing was measured.");
    return 1;
}

var audit = await ScriptProcess.RunAsync(
    ScriptProcess.Dotnet,
    [
        "run",
        "--file",
        Path.Combine(toolRoot, "src", "tools", "AllocationAudit.cs"),
        "--",
        output,
        Path.Combine(root, "src", "benchmarks", "allocations-explained.json")],
    root,
    token);

return harness == 0 ? audit : harness;

async Task<string> GitDirectoryAsync(string workingTree) =>
    (await ScriptProcess.CaptureAsync(
        "git",
        ["-C", workingTree, "rev-parse", "--path-format=absolute", "--git-common-dir"],
        toolRoot,
        token)).Trim();
