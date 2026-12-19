// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using HyperPdf.Core;

namespace HyperPdf.Desktop;

/// <summary>Names the app's pipe, and sends and reads what a second start asks for.</summary>
internal static class InstanceRequests
{
    /// <summary>The start of the pipe's name; the user's name follows, so each user has a pipe of their own.</summary>
    private const string PipePrefix = "HyperPdfViewer-";

    /// <summary>The longest user name that goes into the pipe's name as it is.</summary>
    private const int LongestUserName = 20;

    /// <summary>The bytes of a hash that name the pipe of a user with a long name.</summary>
    private const int HashBytes = 8;

    /// <summary>The longest a second launch waits for the first to answer, in milliseconds.</summary>
    private const int ConnectMilliseconds = 250;

    /// <summary>Gets the pipe name of a user. macOS limits a socket path to 104 characters and puts the pipe in a long temporary folder, so a long user name becomes a hash of itself.</summary>
    /// <param name="user">The user's name.</param>
    /// <returns>The pipe's name.</returns>
    internal static string NameFor(string user) => user.Length <= LongestUserName
        ? PipePrefix + user
        : PipePrefix + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(user)), 0, HashBytes);

    /// <summary>Writes the token and the files to the running viewer, one on each line.</summary>
    /// <param name="name">The pipe's name.</param>
    /// <param name="paths">The files or addresses.</param>
    /// <param name="takeForegroundRight">Gets the token that lets the running window come to the front.</param>
    /// <returns><see langword="true"/> when a viewer was running and took them.</returns>
    internal static bool Forward(string name, ReadOnlySpan<string> paths, Func<string> takeForegroundRight)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", name, PipeDirection.Out, PipeOptions.CurrentUserOnly);

            // With no files most launches are the first, so it looks once and does not hold the window up.
            client.Connect(paths.IsEmpty ? 0 : ConnectMilliseconds);
            using var writer = new StreamWriter(client, Encoding.UTF8);
            writer.WriteLine(takeForegroundRight());
            for (var i = 0; i < paths.Length; i++)
            {
                // A relative name means a place in this launch's folder, which the running viewer does not share.
                writer.WriteLine(Uri.TryCreate(paths[i], UriKind.Absolute, out var address) && address.Scheme != Uri.UriSchemeFile ? paths[i] : Path.GetFullPath(paths[i]));
            }

            writer.Flush();
            return true;
        }
        catch (Exception error) when (error is TimeoutException or IOException or UnauthorizedAccessException)
        {
            // Nothing is running, or what runs cannot be reached: this launch becomes the viewer.
            return false;
        }
    }

    /// <summary>Waits for a launch to connect and reads what it writes.</summary>
    /// <param name="server">The pipe.</param>
    /// <param name="ended">Ends the wait, which closes the pipe so the blocked call ends.</param>
    /// <returns>The token and the files.</returns>
    internal static LaunchRequest ReadRequest(NamedPipeServerStream server, CancellationToken ended)
    {
        using var stop = ended.UnsafeRegister(static state => ((NamedPipeServerStream)Required.Value(state)).Dispose(), server);
        server.WaitForConnection();
        using var reader = new StreamReader(server, Encoding.UTF8);
        var token = reader.ReadLine() ?? string.Empty;
        var files = new List<string>();
        while (reader.ReadLine() is { Length: > 0 } line)
        {
            files.Add(line);
        }

        return new(token, files);
    }
}
