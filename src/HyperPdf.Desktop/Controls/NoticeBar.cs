// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.ComponentModel;
using System.Diagnostics;
using HyperPdf.ViewModels.Services;
using HyperPresentation.Controls.Elements;
using ReactiveUI.Binding;

namespace HyperPdf.Desktop.Controls;

/// <summary>
/// The behaviour of the notice declared in <c>NoticeBar.ui.json</c>: the whole notice takes no room until it has a message,
/// gives it up when the reader closes it, and comes back for each new message.
/// </summary>
[DebuggerDisplay("NoticeBar: {Message}")]
public sealed partial class NoticeBar : INotifyPropertyChanged
{
    /// <summary>Gets or sets what the notice says; empty hides it.</summary>
    public partial string? Message { get; set; }

    /// <summary>Takes the whole notice away and reports that the reader closed it.</summary>
    private void Close()
    {
        IsVisible = false;
        RaiseDismissed();
    }

    /// <summary>Follows the message, so the notice shows only while it has one.</summary>
    /// <param name="content">The notice's parts.</param>
    private partial void OnBuilt(Column content)
    {
        IsVisible = false;

        // The notice watches only itself, so the watch lives exactly as long as the notice does.
        _ = this.WhenChanged(static notice => notice.Message).SubscribeSafe(message => IsVisible = !string.IsNullOrEmpty(message), ErrorTrace.Write);
    }
}
