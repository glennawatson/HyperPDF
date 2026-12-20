// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography.X509Certificates;
using HyperPdf.Core.Signatures.Signing;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Http.Signatures;

/// <summary>
/// Finds revocation data over HTTP from the addresses a certificate names: the OCSP responder and issuer in its authority
/// information access extension, and the list in its CRL distribution points extension (RFC 5280, 4.2.2.1 and 4.2.1.13).
/// Only <c>http</c> and <c>https</c> addresses are used, and a reply is read only up to a size limit.
/// </summary>
[DebuggerDisplay("RevocationSourceClient")]
public sealed class RevocationSourceClient : ISignatureRevocationSource, IDisposable
{
    /// <summary>How long a server may take to answer.</summary>
    private const int TimeoutSeconds = 15;

    /// <summary>The clients, one for each host, which Refit needs because it resolves paths against a base address.</summary>
    private readonly ConcurrentDictionary<string, Lazy<IRevocationApi>> _clients = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The handler every client sends through, or <see langword="null"/> for the default.</summary>
    private readonly HttpMessageHandler? _handler;

    /// <summary>The HTTP clients created, which are disposed with this object.</summary>
    private readonly ConcurrentBag<HttpClient> _httpClients = [];

    /// <summary>How long a server may take to answer.</summary>
    private readonly TimeSpan _timeout = TimeSpan.FromSeconds(TimeoutSeconds);

    /// <summary>1 once disposed.</summary>
    private int _disposed;

    /// <summary>Initializes a new instance of the <see cref="RevocationSourceClient"/> class.</summary>
    public RevocationSourceClient()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="RevocationSourceClient"/> class.</summary>
    /// <param name="handler">The handler every request is sent through; it is not disposed with this object.</param>
    public RevocationSourceClient(HttpMessageHandler handler) => _handler = handler;

    /// <summary>Initializes a new instance of the <see cref="RevocationSourceClient"/> class with its own limit on how long a server may take.</summary>
    /// <param name="handler">The handler every request is sent through; it is not disposed with this object.</param>
    /// <param name="timeout">How long a server may take to answer.</param>
    internal RevocationSourceClient(HttpMessageHandler handler, TimeSpan timeout)
    {
        _handler = handler;
        _timeout = timeout;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        foreach (var client in _httpClients)
        {
            client.Dispose();
        }
    }

    /// <inheritdoc/>
    public IObservable<byte[]?> GetOcspResponse(byte[] certificate, byte[] issuer)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        ArgumentNullException.ThrowIfNull(issuer);
        return Signal.Using(
            () => X509CertificateLoader.LoadCertificate(certificate),
            subject => Signal.Using(
                () => X509CertificateLoader.LoadCertificate(issuer),
                authority =>
                {
                    var request = RevocationRequests.BuildOcspRequest(subject, authority);
                    return RevocationRequests.FirstUsable(RevocationRequests.OcspAddresses(subject), address => Send(address, request), RevocationRequests.IsSuccessful);
                }));
    }

    /// <inheritdoc/>
    public IObservable<byte[]?> GetCrl(byte[] certificate)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        return Signal.Using(
            () => X509CertificateLoader.LoadCertificate(certificate),
            subject => RevocationRequests.FirstUsable(RevocationRequests.CrlAddresses(subject), address => Send(address, null), static _ => true));
    }

    /// <inheritdoc/>
    public IObservable<byte[]?> GetIssuer(byte[] certificate)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        return Signal.Using(
            () => X509CertificateLoader.LoadCertificate(certificate),
            subject => RevocationRequests.FirstUsable(RevocationRequests.IssuerAddresses(subject), address => Send(address, null), RevocationRequests.IsCertificate));
    }

    /// <summary>Sends a request and reads the reply, treating any network or server failure as no data.</summary>
    /// <param name="address">The address.</param>
    /// <param name="ocspRequest">The DER OCSP request, or <see langword="null"/> for a plain fetch.</param>
    /// <returns>A cold signal giving the reply, or <see langword="null"/> when none could be had, once; unsubscribing cancels the request.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<byte[]?> Send(Uri address, byte[]? ocspRequest) =>
        Signal.Defer(() =>
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

            // The client is made once for a host, even when requests for it start together.
            var api = _clients.GetOrAdd(address.GetLeftPart(UriPartial.Authority), static (authority, owner) => new(() => owner.CreateClient(authority)), this).Value;
            var path = address.PathAndQuery.TrimStart('/');
            var call = ocspRequest is null
                ? api.Fetch(path)
                : Signal.Using(
                    () => new ByteArrayContent(ocspRequest),
                    content =>
                    {
                        content.Headers.ContentType = new("application/ocsp-request");
                        return api.RequestOcsp(path, content);
                    });

            // A responder that cannot be reached, or that never answers, leaves a gap in the validation data, which the
            // caller reports; it is not an error here.
            return call
                .SwitchMap(response => Signal.Using(() => response, RevocationRequests.ReadReply))
                .Catch<byte[]?, Exception>(static error => RevocationRequests.IsGap(error) ? Signal.Return<byte[]?>(null) : Signal.Throw<byte[]?>(error));
        });

    /// <summary>Creates the client of a host.</summary>
    /// <param name="authority">The scheme and host.</param>
    /// <returns>The client.</returns>
    /// <exception cref="ObjectDisposedException">This object was disposed while the client was made.</exception>
    private IRevocationApi CreateClient(string authority)
    {
        var httpClient = _handler is null
            ? new HttpClient { BaseAddress = new(authority), Timeout = _timeout }
            : new HttpClient(_handler, false) { BaseAddress = new(authority), Timeout = _timeout };
        _httpClients.Add(httpClient);
        if (Volatile.Read(ref _disposed) != 0)
        {
            // Dispose may have listed the clients before this one was added.
            httpClient.Dispose();
            throw new ObjectDisposedException(GetType().FullName);
        }

        return RefitClients.CreateRevocationApi(httpClient);
    }
}
