// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdfLibrary.Metadata;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>The document properties dialog.</summary>
[DebuggerDisplay("PropertiesViewModel: {Title}")]
public sealed partial class PropertiesViewModel : ReactiveObject
{
    /// <summary>Millimetres per PDF point.</summary>
    private const double MillimetresPerPoint = 25.4 / 72;

    /// <summary>Initializes a new instance of the <see cref="PropertiesViewModel"/> class.</summary>
    /// <param name="tab">The tab.</param>
    public PropertiesViewModel(DocumentTabViewModel tab)
    {
        ArgumentNullException.ThrowIfNull(tab);
        Title = tab.Title;
        var metadata = tab.Source.Metadata;
        var info = new FileInfo(tab.FilePath);
        var entries = new List<PropertyEntry>
        {
            new(LocalizedMessage.Get(UiText, "Location"), LocalizedMessage.Literal(tab.FilePath)),
            new(LocalizedMessage.Get(UiText, "File size"), info.Exists ? DocumentFacts.FormatSize(info.Length) : LocalizedMessage.Literal(string.Empty)),
            new(LocalizedMessage.Get(UiText, "Pages"), LocalizedMessage.Literal(tab.PageCount.ToString(CultureInfo.CurrentCulture))),
        };

        if (!string.IsNullOrWhiteSpace(tab.Separations.Summary))
        {
            entries.Add(new(LocalizedMessage.Get(UiText, "Colour separations"), tab.Separations.SummaryMessage));
        }

        if (metadata is not null)
        {
            DocumentFacts.AddMetadata(entries, metadata);
        }

        if (tab.Source.PageSizes is [var first, ..])
        {
            entries.Add(new(LocalizedMessage.Get(UiText, "Page size"), LocalizedMessage.Format(UiText, "{0:0} × {1:0} mm", first.Width * MillimetresPerPoint, first.Height * MillimetresPerPoint)));
        }

        // Every property of the XMP packet is listed, so none needs the file's bytes to be read.
        foreach (var property in DocumentFacts.ListXmp(tab.TryGetDocument()?.Library))
        {
            if (!string.IsNullOrWhiteSpace(property.Value))
            {
                entries.Add(new(LocalizedMessage.Format(UiText, "XMP {0}", property.Name), LocalizedMessage.Literal(property.Value)));
            }
        }

        Entries = [..entries];
    }

    /// <summary>Gets the dialog title.</summary>
    public string Title { get; }

    /// <summary>Gets the properties.</summary>
    public PropertyEntry[] Entries { get; }

    /// <summary>Asks the window to close.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Close()
    {
    }
}
