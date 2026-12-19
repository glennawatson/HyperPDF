// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperCodecs.Images;
using HyperPdf.Desktop.Views;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Controls.Shapes;
using HyperPresentation.Controls.Theming;
using HyperPresentation.Rendering.Cpu;
using HyperPresentation.Text;

namespace HyperPdf.Desktop.Tests;

/// <summary>Opens every dialog in a small window, with all its parts shown, and checks its buttons can be reached.</summary>
public sealed class DialogSizeTests
{
    /// <summary>The width of a small laptop's window, in pixels.</summary>
    private const int Width = 1024;

    /// <summary>The height of a small laptop's window, in pixels, once the desktop's own bars are taken off.</summary>
    private const int Height = 600;

    /// <summary>Gets the views whose layout is a dialog.</summary>
    /// <returns>The types.</returns>
    public static IEnumerable<Type> Dialogs() =>
        typeof(ConfirmView).Assembly.GetTypes().Where(static type => type.GetProperty("Content")?.PropertyType == typeof(Dialog)).OrderBy(static type => type.Name, StringComparer.Ordinal);

    /// <summary>Verifies that the dialog and its row of buttons are inside the window, and nothing is drawn over the buttons.</summary>
    /// <param name="view">The view.</param>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [MethodDataSource(nameof(Dialogs))]
    public async Task TheButtons_StayInASmallWindow(Type view, CancellationToken cancellationToken)
    {
        using var backend = new CpuRenderBackend(static (_, _, _) => { });
        backend.Resize(new(Width, Height));
        using var shapes = new ShapeCache(backend.Surfaces);
        using var text = new FontTextPainter(backend.Surfaces);
        var dialog = (Dialog)view.GetProperty("Content")!.GetValue(Activator.CreateInstance(view))!;
        using var host = ElementHost.Attach(new Column(), new(SoftPalettes.Light, ControlMetrics.Default, shapes, text));
        host.Resize(new(0, 0, Width, Height));
        host.ShowDialog(dialog);
        _ = ElementLayout.Update(host);
        using (var pass = backend.BeginFrame())
        {
            ElementPainter.Paint(pass, host);
        }

        await ImageFiles.SaveAsync(
            Path.Combine(AppContext.BaseDirectory, $"dialog-{view.Name}.png"),
            RedGreenBlueAlphaImage.CopyFromPremultipliedBlueGreenRedAlpha(new(Width, Height), backend.FramePixels, backend.Stride, cancellationToken),
            cancellationToken);
        var buttons = FindButtons(dialog);
        var above = ((IPanel)buttons!.Parent!).Children.TakeWhile(child => child != buttons).Where(static child => child.IsVisible).Select(static child => child.Bounds.Bottom).DefaultIfEmpty().Max();

        using (Assert.Multiple())
        {
            await Assert.That(buttons.Bounds.Bottom).IsLessThanOrEqualTo(ElementLayout.ContentOf(host.Look, dialog, dialog.Bounds).Bottom);
            await Assert.That(above).IsLessThanOrEqualTo(buttons.Bounds.Y);
        }
    }

    /// <summary>Finds the row of buttons that answers a dialog.</summary>
    /// <param name="panel">The tree.</param>
    /// <returns>The row, or <see langword="null"/>.</returns>
    private static DialogButtons? FindButtons(IPanel panel)
    {
        foreach (var child in panel.Children)
        {
            if ((child as DialogButtons ?? (child is IPanel inside ? FindButtons(inside) : null)) is { } found)
            {
                return found;
            }
        }

        return null;
    }
}
