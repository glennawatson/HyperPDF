// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.ViewModels.Services;
using HyperPdf.Viewer.Icons;
using HyperPresentation.Controls.Elements;
using ReactiveUI.Primitives.Disposables;

namespace HyperPdf.Viewer.Chrome;

/// <summary>Connects persistent toolbar controls to the commands of the currently selected PDF.</summary>
internal sealed class PdfCommandButtons : IDisposable
{
    /// <summary>The active target of each button.</summary>
    private readonly Dictionary<ToolButton, ChromeItem?> _targets = [];

    /// <summary>The click handlers, attached once per button.</summary>
    private readonly MultipleDisposable _bindings = [];

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _bindings.Dispose();

    /// <summary>Releases document commands while keeping each reusable button's click subscription.</summary>
    internal void ClearTargets()
    {
        foreach (var button in _targets.Keys)
        {
            _targets[button] = null;
        }
    }

    /// <summary>Updates the target and the button's visual and accessible state.</summary>
    /// <param name="button">The generated button.</param>
    /// <param name="item">The current document action.</param>
    /// <returns>The matching target in the viewer's keyboard and screen-reader order.</returns>
    internal ChromeItem Bind(ToolButton button, ChromeItem item)
    {
        if (_targets.TryAdd(button, item))
        {
            _bindings.Add(button.Clicked.SubscribeSafe(_ => _targets[button]?.ExecuteCommand(), ErrorTrace.Write));
        }
        else
        {
            _targets[button] = item;
        }

        var decorated = item.Icon != ChromeIcon.None || item.ShowsMenuMark;
        button.Text = decorated ? string.Empty : item.Text;
        button.IsEnabled = item.Enabled;
        button.IsChecked = item.Selected;
        button.ToolTip = item.Help ?? item.Text;
        return item with { Control = button, Hosted = true, DecoratedByViewer = decorated };
    }
}
