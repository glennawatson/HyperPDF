// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using HyperPdf.Core.Forms;
using HyperPdf.Core.Geometry;
using HyperPdfLibrary.Forms.Detection;

namespace HyperPdf.ViewModels.FormFilling;

/// <summary>Names new form fields and turns the places found on a page into them.</summary>
internal static class FormFieldPlans
{
    /// <summary>The words of a new text field's tooltip.</summary>
    private const string FieldPrefix = "Field";

    /// <summary>Finds a field name that no field of the form has: Field1, Field2 and on.</summary>
    /// <param name="fields">The form's fields.</param>
    /// <returns>The name.</returns>
    internal static string NextName(ReadOnlySpan<FormFieldInfo> fields)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in fields)
        {
            _ = taken.Add(field.Name);
        }

        var number = 1;
        var name = string.Concat(FieldPrefix, number.ToString(CultureInfo.InvariantCulture));
        while (taken.Contains(name))
        {
            number++;
            name = string.Concat(FieldPrefix, number.ToString(CultureInfo.InvariantCulture));
        }

        return name;
    }

    /// <summary>Builds definitions only for the fields the author selected.</summary>
    /// <param name="review">The approved areas.</param>
    /// <param name="existing">The fields that already have names.</param>
    /// <returns>The field definitions to add in one edit.</returns>
    internal static FormFieldDesign[] BuildDetectedFields(DetectedFormFieldsViewModel review, FormFieldInfo[] existing)
    {
        var taken = new HashSet<string>(existing.Length + review.SelectedCount, StringComparer.Ordinal);
        foreach (var field in existing)
        {
            _ = taken.Add(field.Name);
        }

        var designs = new FormFieldDesign[review.SelectedCount];
        var number = 1;
        var index = 0;
        foreach (var row in review.ChosenRows)
        {
            if ((uint)row >= (uint)review.Regions.Count)
            {
                continue;
            }

            var region = review.Regions[row];
            var name = NextDetectedName(taken, ref number);
            designs[index] = new(FormFieldKind.Text, name, [new(review.PageIndex, PageRect.FromEdges(region.Bounds.Left, region.Bounds.Top, region.Bounds.Right, region.Bounds.Bottom))])
            {
                Flags = region.Kind == PdfFormRegionKind.Comb ? FormDesignFlags.Comb : FormDesignFlags.None,
                MaxLength = region.Cells,
                FontSize = 0,
            };
            index++;
        }

        return index == designs.Length ? designs : designs[..index];
    }

    /// <summary>Checks whether a suggested area overlaps an existing widget.</summary>
    /// <param name="fields">The existing fields.</param>
    /// <param name="page">The page being detected.</param>
    /// <param name="area">The suggested area.</param>
    /// <returns>Whether an existing widget occupies the area.</returns>
    internal static bool OverlapsWidget(FormFieldInfo[] fields, int page, PageRect area)
    {
        foreach (var field in fields)
        {
            foreach (var widget in field.Widgets)
            {
                var box = widget.Bounds;
                if (widget.PageIndex == page && area.Left < box.Right && box.Left < area.Right && area.Top < box.Bottom && box.Top < area.Bottom)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Maps the stored navigation sequence to the fields and positions it contains.</summary>
    /// <param name="order">The form's ordering service.</param>
    /// <param name="fields">The form's fields.</param>
    /// <param name="page">The page being edited.</param>
    /// <returns>The visible tab stops, in order.</returns>
    internal static List<FormTabStop> GetTabStops(IFormOrder order, FormFieldInfo[] fields, int page)
    {
        var sequence = new List<int>();
        order.GetTabOrder(page, sequence);
        var byIndex = new Dictionary<int, FormTabStop>(sequence.Count);
        foreach (var field in fields)
        {
            foreach (var widget in field.Widgets)
            {
                if (widget.PageIndex == page)
                {
                    byIndex[widget.Index] = new(widget.Index, field.Tooltip ?? field.Name, widget.Bounds);
                }
            }
        }

        var stops = new List<FormTabStop>(sequence.Count);
        foreach (var index in sequence)
        {
            if (byIndex.TryGetValue(index, out var stop))
            {
                stops.Add(stop);
            }
        }

        return stops;
    }

    /// <summary>Finds the next free field name.</summary>
    /// <param name="taken">The names used by old and new fields.</param>
    /// <param name="number">The next suffix to try.</param>
    /// <returns>The reserved name.</returns>
    private static string NextDetectedName(HashSet<string> taken, ref int number)
    {
        while (true)
        {
            var name = string.Create(CultureInfo.InvariantCulture, $"{FieldPrefix}{number}");
            number++;
            if (taken.Add(name))
            {
                return name;
            }
        }
    }
}
