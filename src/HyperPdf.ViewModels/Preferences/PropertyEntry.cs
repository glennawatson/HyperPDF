// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>A name and value shown in the properties dialog.</summary>
/// <param name="Name">The property name.</param>
/// <param name="Value">The property value.</param>
[DebuggerDisplay("PropertyEntry: {Name}: {Value}")]
public sealed record PropertyEntry(string Name, string Value)
{
    /// <summary>Initializes a new instance of the <see cref="PropertyEntry"/> class in the language shown.</summary>
    /// <param name="name">The property label.</param>
    /// <param name="value">Its literal or translated value.</param>
    public PropertyEntry(in LocalizedMessage name, in LocalizedMessage value)
        : this(name.ToString(), value.ToString())
    {
    }
}
