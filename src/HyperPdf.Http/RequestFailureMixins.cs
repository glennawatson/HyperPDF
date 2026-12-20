// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using Refit;

namespace HyperPdf.Http;

/// <summary>Gives requests that never got an answer the failure the rest of the app knows.</summary>
internal static class RequestFailureMixins
{
    /// <summary>Extends a web request.</summary>
    /// <typeparam name="T">What the request gives.</typeparam>
    /// <param name="request">The request.</param>
    extension<T>(IObservable<T> request)
    {
        /// <summary>Turns Refit's failure for a server that could not be reached, or did not answer in time, into an <see cref="HttpRequestException"/>.</summary>
        /// <returns>The request, failing with <see cref="HttpRequestException"/> when it got no answer.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal IObservable<T> WithHttpFailures() => request.Catch<T, ApiRequestException>(static error => Signal.Throw<T>(Unwrap(error)));
    }

    /// <summary>Gets the failure Refit wrapped, as an <see cref="HttpRequestException"/>.</summary>
    /// <param name="error">Refit's failure.</param>
    /// <returns>The failure to pass on.</returns>
    internal static HttpRequestException Unwrap(ApiRequestException error) => error.InnerException switch
    {
        HttpRequestException http => http,
        { } inner => new(inner.Message, inner),
        null => new(error.Message, error),
    };
}
