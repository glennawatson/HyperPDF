# Project rules

HyperPDF is a local PDF viewer for Linux, Windows and macOS. Its primary users are people with ADHD or autism; improve low-vision access alongside. Follow the [research](docs/research/README.md). Keep controls clear, stable and adjustable.

- **Frozen collections are banned.** Use `Dictionary` or `HashSet`. The global long-running-application exception does not apply.
- **Use HyperPresentation JSON controls and native backends.** No XAML, Avalonia, MAUI, GTK, Qt or wrapper library.

## Working under a goal

- While a `/goal` is active, keep working until it is met. Never stop, pause or end a turn to wait for CI, a push, a build or a monitor. Start the next piece of goal work straight away and read CI results when they arrive.
- A running or pending CI job is not a reason to report back. Fix a failure when it shows up; otherwise carry on.
- Report back only when the whole goal is done or a decision is genuinely blocked on the user.

## Performance

- Low allocations and low execution time are core requirements. Back every change with BenchmarkDotNet, baseline against change under the same conditions; overlapping error bars are inconclusive. Every feature needs a benchmark.
- Measure allocations with EventPipe and `src/tools/AllocationAudit.cs`, never `MemoryDiagnoser`. Remove every measured allocation. Explain one in `src/benchmarks/allocations-explained.json` only when removing it is exhausted or costs a dramatic time penalty. Render and frame hot paths must not allocate. ReactiveUI.Primitives event wiring in view models may allocate; explain it and name the chain.
- Look for fast paths first (early exits, caches, skipping unchanged work), then SIMD and the GPU.
- Run benchmarks and audits as one set: pass every filter to one invocation.

## Implementation

- Behaviour lives in focused static classes with helpers over records that hold the state. `partial` only for source generators. Callers compose helpers directly; no facades.
- Static fields only for state that never changes after initialisation. Mutable reusable state belongs to the caller's lifetime owner and is passed explicitly.
- Sealed positional records for snapshots, positional readonly record structs for small values, classes for genuinely mutable state and owned lifetimes.
- No value tuples, including swaps. Name the shape with a positional record. Deconstructing records is fine.
- Every project targets `net11.0` only, and Native AOT publishes from it. Versions live in `Directory.Packages.props`.
- Shipped code is trim and Native AOT safe: no reflection, generated JSON, or Refit clients with generated contexts.
- View models derive from `ReactiveObject` with ReactiveUI.SourceGenerators (`[Reactive]`, `[ReactiveCommand]`, `[ObservableAsProperty]`). Side effects go in `WhenChanged` subscriptions. Use ReactiveUI.Primitives observables, `SubscribeSafe`, `MultipleDisposable` and `static` lambdas; never `+=`.
- Hot paths are byte-first and span-based: UTF-8, pooled buffers, measured SIMD, early exits. Shared caches are thread-safe.
- Use the newest .NET 11 APIs. No `#if` blocks or `Compat/` fallbacks for older runtimes.
- C# 15 is on. Use unions only for reference-type cases.
- Analyzers: only 0, 1 and -1 inline (hex tables are fine); complexity 10, cognitive 15; no `x++` inside an expression; members of internal types are internal; overloads, not optional parameters; braced switch sections.
- Native code: P/Invokes use `LibraryImport` in one `NativeMethods` class per library. The native window, render backend and accessibility bindings (X11, Wayland, Win32, Cocoa, Vulkan, Direct3D, Metal, AT-SPI, UI Automation) live in HyperPresentation. Ask the owner before adding any other native library. Skia stays only in `HyperPdfLibrary.Render.Skia`. Codec fixes go in the HyperCodecs repository.

## Layout

- The PDF engine and renderers come from published NuGet packages. Make engine changes in [HyperPDFLibrary](https://github.com/glennawatson/HyperPDFLibrary).
- `src/HyperPdf.Core`: viewer domain logic. `src/HyperPdf.Core/Pdf` uses the library's public API for the app. `HyperPdf.Engine` is deleted: general PDF work belongs in HyperPDFLibrary as public API, and so do benchmarks of library code.
- `src/HyperPdf.ViewModels`: toolkit-free view models and services; what a head supplies comes through `IRenderHead`.
- Windowing, render backends, platform windows, accessibility, controls, binding, page canvases and UI text come from the HyperPresentation NuGet packages. Report missing shared features in [HyperPresentation](https://github.com/glennawatson/HyperPresentation/issues) and add them there. HyperPDF may define its own controls composed from HyperPresentation's, with their dependencies passed in; each must add structure or behaviour, not just forward. Drawing, icon pipeline, accessibility machinery, canvas and platform code stay in HyperPresentation.
- `src/HyperPdf.Desktop`: the `.ui.json` views in `Views/`, each bound to a view model by HyperPresentation's generator, and the start-up the heads share.
- `src/HyperPdf.Head.Linux`, `.Windows`, `.MacOS`: the executables. Each references its system's `HyperPresentation.Platform.*` package, which supplies the window and render backends, and the start-up in `HyperPdf.Desktop` shows the main view.
- `HyperPdf.Presentation`, `HyperPdf.Viewer` and `HyperPdf.Viewer.Generator` are deleted for good. Do not bring them back.
- `src/HyperPdf.Platform.*`: operating system services (printing, audio, shell, spelling).
- Tests are in `src/tests`, benchmarks in `src/benchmarks`, single-file tools in `src/tools`.
- Tests for one operating system go in its own project (`HyperPdf.Platform.Linux.Tests`, `.Windows.Tests`, `.MacOS.Tests`, `HyperPdf.ViewModels.Linux.Tests`), never behind a runtime OS check. The project sets `TestHostPlatform`, so every system builds it and only that one runs it. Tests common to several platforms live in `HyperPdf.Platform.SharedTests` and are linked with `Compile Include`.

## HyperPdfLibrary

- Keep the released public API. Additive changes are fine; never change existing signatures.
- Read leniently, write strictly: every file written conforms to ISO 32000 and to any PDF/A or PDF/UA level it claims. Never add a feature that needs non-conforming output. Never copy from a PDF engine.
- Parse UTF-8 bytes directly; types are thread-safe. Text is UTF-8 by default, UTF-16 only where the PDF spec requires it. Saving preserves existing encodings.
- Async-first public API taking a `CancellationToken`. Async methods prefetch with real async I/O, then run the sync core inline. Pass the token explicitly; long loops check it per chunk. Never `Task.Run`.
- XML is streaming only (`XmlReader`/`XmlWriter`), DTDs prohibited, size bounded.
- Tests, scripts and docs contain no machine-specific paths. Optional inputs come from an environment variable or PATH and skip with a reason when absent.

## Verification

Always pass `-v q --nologo` (and `--no-restore` after the first build). Filter tests to the class or method being worked on until final verification. Warnings are failures. With SDK 11, use absolute paths for `--project`; runner arguments follow `--`. Never read raw `.pdf` fixtures, `.ttf.z` fonts, `verapdf-results.tsv`, `PdfARules.tsv`, `Fonts/Data/*Data.cs`, `src/licenses/notices/*` or the whole `allocations-explained.json` into context; query lines with `git grep`.

```console
dotnet build src/HyperPdf.slnx -v q --nologo
# Run tests from ./src, where global.json selects the test runner.
dotnet test --project "$PWD/tests/HyperPdf.Core.Tests/HyperPdf.Core.Tests.csproj" -f net11.0 -v q --nologo --no-restore -- --treenode-filter '/*/*/ClassName/*'
dotnet run -c Release -f net11.0 --project src/benchmarks/HyperPdf.Benchmarks -- --filter '*Relevant*'
dotnet run --file src/tools/AuditAllocations.cs -- '*Relevant*'
```

Every change to a writer, editor or the optimiser must keep PDF/A output valid. The standalone library repository owns the veraPDF conformance tests, test files and [tools](https://github.com/glennawatson/HyperPDFLibrary/tree/main/src/tools).

Keep `README.md` for end users. Follow the user's current commit and publishing instructions.
