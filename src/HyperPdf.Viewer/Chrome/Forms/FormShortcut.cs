// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Windows.Input;
using HyperPdf.Presentation.Input;

namespace HyperPdf.Viewer.Chrome.Forms;

/// <summary>A key a dialog answers while it is open, and the command it runs.</summary>
/// <param name="Key">The key.</param>
/// <param name="Modifiers">The keys held with it.</param>
/// <param name="Command">The command it runs.</param>
internal sealed record FormShortcut(ViewerKey Key, ViewerModifiers Modifiers, ICommand Command);
