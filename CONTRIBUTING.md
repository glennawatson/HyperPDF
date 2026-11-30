# Contributing to HyperPDF

## Report a problem or suggest a feature

For a bug, include the viewer version, operating system, steps to reproduce, and what you expected to happen. If the problem depends on a PDF, attach the smallest example you can share publicly. For a feature request, describe the task you want to complete and where the viewer gets in the way. [Bug and feature forms](https://github.com/glennawatson/HyperPDF/issues/new/choose).

Report suspected vulnerabilities privately. You can share a sample PDF with the maintainer in the private advisory thread. [Security policy](SECURITY.md).

## Build and test the viewer

Use the .NET 11 SDK and install the .NET 10 runtime to run tests for both target frameworks. From the root of your checkout, initialise the pinned PDF engine and build the viewer.

```sh
git submodule update --init
cd src
dotnet build HyperPdf.slnx -c Release -v q --nologo
```

Run the test project for the area you changed. For example, from the same `src` directory, run the view-model tests with this command.

```sh
dotnet test --project "$PWD/tests/HyperPdf.ViewModels.Tests/HyperPdf.ViewModels.Tests.csproj" -c Release --no-restore -v q --nologo
```

Add automated tests for major new functionality. For a bug fix, add or extend a regression test that reproduces the problem. Include a benchmark for each new feature and compare it with the baseline under the same conditions. [Test projects](src/tests) · [Benchmarks](src/benchmarks).

## Change the interface

Keep controls predictable for people with ADHD, autistic people and people with low vision. For example, when adding a dialog, check that you can reach its controls by keyboard, that each control has a spoken label, and that focus returns somewhere predictable when the dialog closes. [Design research](docs/research/README.md) · [Screen-reader guide](docs/SCREEN-READERS.md).

## Submit a pull request

1. Fork HyperPDF and create a branch from `main`.
2. Keep the change focused on one problem and follow the repository’s [editor settings](.editorconfig).
3. Open a pull request against `main`. Explain what changes for the person using the viewer, link any related issue, and list the tests you ran. For interface changes, include the platform and any keyboard or screen-reader checks you performed.
