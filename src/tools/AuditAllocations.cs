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
const string AllowedFilterCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789_.*?+-";

const string WorktreePrefix = "worktree ";

const string Framework = "net11.0";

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

string? requestedRoot = null;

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

        requestedRoot = ToolPath.FullPath(args[index]);
    }
    else if (args[index] != "--filter")
    {
        filters.Add(SanitizeFilter(args[index]));
    }
}

var root = requestedRoot is null || string.Equals(requestedRoot, toolRoot, StringComparison.Ordinal)
    ? toolRoot
    : await ResolveWorktreeAsync(requestedRoot);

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
        Framework,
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
        Path.Combine(project, "bin", "Release", Framework, "HyperPdf.Benchmarks.dll"),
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

static string SanitizeFilter(string filter)
{
    ArgumentException.ThrowIfNullOrWhiteSpace(filter);
    if (filter.StartsWith('-'))
    {
        throw new ArgumentException($"Benchmark filter '{filter}' cannot start with '-'.", nameof(filter));
    }

    var buffer = new char[filter.Length];
    for (var i = 0; i < filter.Length; i++)
    {
        var allowedIndex = AllowedFilterCharacters.IndexOf(filter[i]);
        if (allowedIndex < 0)
        {
            throw new ArgumentException($"Benchmark filter '{filter}' contains unsupported character '{filter[i]}'.", nameof(filter));
        }

        buffer[i] = AllowedFilterCharacters[allowedIndex];
    }

    return new(buffer);
}

async Task<string> ResolveWorktreeAsync(string candidatePath)
{
    var listing = await ScriptProcess.CaptureAsync(
        "git",
        ["-C", toolRoot, "worktree", "list", "--porcelain"],
        toolRoot,
        token);
    var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
    foreach (var rawLine in listing.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
    {
        if (!rawLine.StartsWith(WorktreePrefix, StringComparison.Ordinal))
        {
            continue;
        }

        var listedPath = Path.GetFullPath(rawLine[WorktreePrefix.Length..]);
        if (string.Equals(listedPath, candidatePath, comparison))
        {
            return listedPath;
        }
    }

    throw new ArgumentException("--root must select a worktree of this HyperPDF repository.");
}
