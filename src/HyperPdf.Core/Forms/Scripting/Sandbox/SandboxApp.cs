// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Forms.Scripting.Sandbox;

/// <summary>The <c>app</c> object of a form script. It can only leave a message for the reader.</summary>
/// <param name="context">The run, which receives the messages.</param>
internal sealed class SandboxApp(SandboxContext context) : SandboxObject
{
    /// <inheritdoc/>
    internal override SandboxValue Call(string name, ReadOnlySpan<SandboxValue> arguments)
    {
        if (name != "alert")
        {
            return base.Call($"app.{name}", arguments);
        }

        context.AddMessage(!arguments.IsEmpty ? arguments[0].ToText() : string.Empty);
        return SandboxValue.Of(1);
    }
}
