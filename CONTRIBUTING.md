# Contributing to HyperPDF

## Report a problem or suggest a feature

For a bug, include the viewer version, operating system, steps to reproduce, and what you expected to happen. If the problem depends on a PDF, attach the smallest example you can share publicly. For a feature request, describe the task you want to complete and where the viewer gets in the way. [Bug and feature forms](https://github.com/glennawatson/HyperPDF/issues/new/choose).

Report suspected vulnerabilities privately. You can share a sample PDF with the maintainer in the private advisory thread. [Security policy](SECURITY.md).

## Build and test the viewer

Use the .NET 11 SDK. The build restores the PDF engine and HyperPresentation from NuGet.

```sh
cd src
dotnet build HyperPdf.slnx -c Release -v q --nologo
```

Run the test project for the area you changed. For example, from the same `src` directory, run the view-model tests with this command.

```sh
dotnet test --project "$PWD/tests/HyperPdf.ViewModels.Tests/HyperPdf.ViewModels.Tests.csproj" -c Release --no-restore -v q --nologo
```

On a Linux desktop, run the full suite without access to your display or session bus. Start one test module at a time at lower priority so the desktop stays responsive.

```sh
env -u DISPLAY -u WAYLAND_DISPLAY -u WAYLAND_SOCKET -u XDG_RUNTIME_DIR -u DBUS_STARTER_ADDRESS \
  DBUS_SESSION_BUS_ADDRESS=unix:path=/dev/null nice -n 10 \
  dotnet test --solution "$PWD/HyperPdf.slnx" --max-parallel-test-modules 1 -v q --nologo
```

Tests for one operating system have their own projects, named for it, such as `HyperPdf.Platform.Linux.Tests`. Every system builds them all, and the full suite runs only the portable projects and your system's own.

Add automated tests for major new functionality. For a bug fix, add or extend a regression test that reproduces the problem. Include a benchmark for each new feature and compare it with the baseline under the same conditions. [Test projects](src/tests) · [Benchmarks](src/benchmarks).

Use this repository to test and measure the viewer and its adapters. Keep coverage of the PDF engine itself in HyperPDFLibrary.

## Change the interface

Edit the `.ui.json` files in [the app's views](src/HyperPdf.Desktop/Views) to change the window, tool bars or dialogs. HyperPresentation binds each view to its view model at build time. Put commands and state in the view models, PDF file operations in HyperPDFLibrary, and any control the views lack in HyperPresentation.

Keep controls predictable for people with ADHD, autistic people and people with low vision. For example, when adding a dialog, check that you can reach its controls by keyboard, that each control has a spoken label, and that focus returns somewhere predictable when the dialog closes. [Design research](docs/research/README.md) · [Screen-reader guide](docs/SCREEN-READERS.md).

## Submit a pull request

1. Fork HyperPDF and create a branch from `main`.
2. Keep the change focused on one problem and follow the repository’s [editor settings](.editorconfig).
3. Open a pull request against `main`. Explain what changes for the person using the viewer, link any related issue, and list the tests you ran. For interface changes, include the platform and any keyboard or screen-reader checks you performed.
