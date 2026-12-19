// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;

namespace HyperPdf.Core.Platform;

/// <summary>Sends the files a second copy of the app was started with to the first over a named pipe.</summary>
internal static class InstancePipe
{
    /// <summary>The longest path a Unix domain socket takes on macOS, the shortest limit of the Unix platforms.</summary>
    private const int MaxSocketPath = 104;

    /// <summary>The prefix .NET puts before a pipe's name to make its socket file in the temporary folder.</summary>
    private const string SocketPrefix = "CoreFxPipe_";

    /// <summary>The prefix of a shortened pipe name.</summary>
    private const string ShortPrefix = "pvl-";

    /// <summary>How many bytes of the name's hash a shortened pipe name keeps.</summary>
    private const int ShortHashBytes = 8;

    /// <summary>How long a forwarding launch waits for the running instance.</summary>
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(2);

    /// <summary>Encodes a request as the message sent down the pipe.</summary>
    /// <param name="request">The request.</param>
    /// <returns>The message.</returns>
    internal static string Encode(OpenRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var builder = new StringBuilder().Append(request.ActivationToken).Append('\n');
        foreach (var uri in request.Uris)
        {
            if (uri.AsSpan().IndexOfAny('\r', '\n') < 0)
            {
                _ = builder.Append(uri).Append('\n');
            }
        }

        return builder.ToString();
    }

    /// <summary>Decodes a message received from the pipe.</summary>
    /// <param name="message">The message.</param>
    /// <returns>The request.</returns>
    internal static OpenRequest Decode(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        var lines = message.Split('\n');
        var uris = new List<string>(Math.Max(0, lines.Length - 1));
        for (var i = 1; i < lines.Length; i++)
        {
            if (lines[i].Length > 0)
            {
                uris.Add(lines[i]);
            }
        }

        return new([..uris], lines[0].Length > 0 ? lines[0] : null);
    }

    /// <summary>
    /// Gets the pipe name for a claim name. On Unix the pipe is a socket file in the temporary folder, whose path
    /// macOS limits to 104 characters and whose folder there is already long, so a name that would not fit is
    /// replaced by a short one made from its hash; both launches compute the same name.
    /// </summary>
    /// <param name="name">The claim name.</param>
    /// <returns>The pipe name.</returns>
    internal static string PipeNameFor(string name)
    {
        if (OperatingSystem.IsWindows() || Path.GetTempPath().Length + SocketPrefix.Length + name.Length <= MaxSocketPath)
        {
            return name;
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(name));
        return ShortPrefix + Convert.ToHexStringLower(hash.AsSpan(0, ShortHashBytes));
    }

    /// <summary>Creates a pipe ready for the next launch.</summary>
    /// <param name="name">The claim name.</param>
    /// <returns>The pipe.</returns>
    internal static NamedPipeServerStream CreateServer(string name) =>
        new(PipeNameFor(name), PipeDirection.In, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

    /// <summary>Writes a request down the pipe of the running instance.</summary>
    /// <param name="name">The pipe name.</param>
    /// <param name="request">The documents and activation token.</param>
    /// <returns><see langword="true"/> once the request is written.</returns>
    internal static bool Send(string name, OpenRequest request)
    {
        using var client = new NamedPipeClientStream(".", PipeNameFor(name), PipeDirection.Out, PipeOptions.CurrentUserOnly);
        client.Connect((int)ConnectTimeout.TotalMilliseconds);
        client.Write(Encoding.UTF8.GetBytes(Encode(request)));
        client.Flush();
        return true;
    }

    /// <summary>Waits for a launch to connect and reads the message it writes.</summary>
    /// <param name="server">The pipe.</param>
    /// <param name="token">Stops the wait, which closes the pipe so the blocked call ends.</param>
    /// <returns>The message.</returns>
    internal static string ReadMessage(NamedPipeServerStream server, CancellationToken token)
    {
        using var stop = token.UnsafeRegister(static state => ((NamedPipeServerStream)Required.Value(state)).Dispose(), server);
        server.WaitForConnection();
        using var reader = new StreamReader(server, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
