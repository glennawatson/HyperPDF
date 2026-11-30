// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;
using HyperPdf.Core.Forms.Detection;
using HyperPdf.Core.Geometry;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels.FormFilling;
using HyperPdf.ViewModels.Tests;
using HyperPdfLibrary.Interchange;
using ReactiveUI.Primitives;

namespace HyperPdf.Benchmarks;

/// <summary>Measures the offline form authoring and response export tools.</summary>
public class OfflineFormToolsBenchmarks
{
    /// <summary>The new widget on the form.</summary>
    private static readonly PageRect FieldBounds = new(100, 200, 100, 20);

    /// <summary>The settings and files created for the run.</summary>
    private TestServices _test = null!;

    /// <summary>The form printed as drawing instructions.</summary>
    private IDocument _flat = null!;

    /// <summary>The document with editable text fields.</summary>
    private IDocument _form = null!;

    /// <summary>The responses brought together by the CSV tool.</summary>
    private string[] _responses = [];

    /// <summary>Creates the local inputs outside the measurement.</summary>
    /// <returns>A task.</returns>
    [GlobalSetup]
    public async Task Setup()
    {
        _test = new();
        _flat = Open("flat.pdf", TestPdf.CreateFlatForm());
        _form = Open("form.pdf", TestPdf.CreateForm());
        var designer = DocumentFeature<IFormDesigner>.Get(_form)!;
        _ = await designer.CreateField(new(FormFieldKind.Text, "BenchmarkField", [new(0, FieldBounds)])).ToTask(CancellationToken.None).ConfigureAwait(false);
        _responses = [Path.Combine(_test.Directory, "answer.fdf"), Path.Combine(_test.Directory, "answer.xfdf")];
        var response = new PdfInterchangeData();
        response.Fields.Add(new("Name", ["Ada"]));
        await File.WriteAllBytesAsync(_responses[0], FdfWriter.Write(response), CancellationToken.None).ConfigureAwait(false);
        await File.WriteAllBytesAsync(_responses[1], XfdfWriter.Write(response), CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>Closes the documents and removes their generated files.</summary>
    [GlobalCleanup]
    public void Cleanup()
    {
        _flat.Dispose();
        _form.Dispose();
        _test.Dispose();
    }

    /// <summary>Finds candidate widgets on a printed form.</summary>
    /// <returns>The number of fields found.</returns>
    [Benchmark]
    public int DetectFormFields()
    {
        var regions = new List<FormRegion>();
        new FlatFormFinder().Find(_flat, 0, regions, CancellationToken.None);
        return regions.Count;
    }

    /// <summary>Moves the last form field before the other fields.</summary>
    /// <returns>The result of the document edit.</returns>
    [Benchmark]
    public Task<DocumentEditResult> ChangeFormTabOrder()
    {
        var order = DocumentFeature<IFormOrder>.Get(_form)!;
        var widgets = new List<int>();
        order.GetTabOrder(0, widgets);
        widgets.Reverse();
        return order.SetTabOrder(0, [.. widgets]).ToTask(CancellationToken.None);
    }

    /// <summary>Writes two local answers to the same CSV.</summary>
    /// <returns>The bytes written.</returns>
    [Benchmark]
    public async Task<long> CombineFormResponses()
    {
        await using var csv = new MemoryStream();
        _ = await FormResponsesCsv.WriteAsync(csv, _responses, CancellationToken.None).ConfigureAwait(false);
        return csv.Length;
    }

    /// <summary>Opens a generated local fixture.</summary>
    /// <param name="name">The new file name.</param>
    /// <param name="bytes">The generated PDF.</param>
    /// <returns>The open PDF.</returns>
    private IDocument Open(string name, byte[] bytes) => _test.Services.Engine.Open(_test.CreateDocument(name, bytes), null);
}
