// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using HyperPdf.Core;
using HyperPdf.Core.Documents;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Replaces, crops, links and saves the picked picture.</summary>
internal static class PagePictureMixins
{
    /// <summary>The separator between the side and the percent in the words a crop command takes, such as <c>left:10</c>.</summary>
    private const char CropSeparator = ':';

    /// <summary>The name that stands for every side in the words a crop command takes.</summary>
    private const string EverySide = "all";

    /// <summary>The percent that means the whole of the picture.</summary>
    private const float WholePicture = 100F;

    /// <summary>The percent that, cut off two opposite sides, would leave nothing of the picture.</summary>
    private const float HalfPicture = 50F;

    /// <summary>Reads the side and percent a crop command is given.</summary>
    /// <param name="how">The words, such as <c>left:10</c>.</param>
    /// <param name="shares">Receives the shares of the picture cut off each side.</param>
    /// <returns><see langword="true"/> when the words name a side and a percent that leaves some of the picture.</returns>
    internal static bool TryReadCrop(string how, out PageMargins shares)
    {
        shares = default;
        var parts = how.Split(CropSeparator);
        if (parts.Length != 2 || !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var percent) || percent is <= 0 or >= HalfPicture)
        {
            return false;
        }

        var share = percent / WholePicture;
        shares = parts[0] switch
        {
            "left" => new(share, 0, 0, 0),
            "top" => new(0, share, 0, 0),
            "right" => new(0, 0, share, 0),
            "bottom" => new(0, 0, 0, share),
            EverySide => new(share, share, share, share),
            _ => default,
        };
        return shares != default;
    }

    /// <summary>Writes the extracted picture to a file.</summary>
    /// <param name="path">Where to save it.</param>
    /// <param name="data">The picture's bytes.</param>
    /// <returns>The completion value.</returns>
    private static RxVoid WriteFile(string path, byte[] data)
    {
        File.WriteAllBytes(path, data);
        return RxVoid.Default;
    }

    /// <summary>Replaces, crops, links and saves the picked picture.</summary>
    /// <param name="editing">The editing of the page's own text, pictures and shapes.</param>
    extension(PageContentEditViewModel editing)
    {
        /// <summary>Makes the picked object a link to the target typed.</summary>
        /// <param name="picked">The picked object.</param>
        /// <param name="target">What was typed.</param>
        /// <returns>The completion value.</returns>
        internal RxVoid LinkChosen(PageObjectPick picked, string target)
        {
            if (editing.Owner.Annotations.AddLink(picked.Page, picked.Object.Bounds, target.Trim()))
            {
                editing.Owner.ReportPageChange(picked.Page);
                editing.Status = UiText.Get("Added the link.");
                return RxVoid.Default;
            }

            editing.Owner.SetNotice(LocalizedMessage.Literal(UiText.Get(
                "That is not a web address or a page of this document. Type an address such as https://example.com, or page: and a page number.")));
            return RxVoid.Default;
        }

        /// <summary>Reads the chosen picture file and draws it in place of the picked picture.</summary>
        /// <param name="picked">The picked picture.</param>
        /// <param name="path">The picture file.</param>
        /// <returns>A cold signal that ends when the picture is replaced or could not be read.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal IObservable<RxVoid> ReplaceWith(PageObjectPick picked, string path) =>
            Signal.Start(() => File.ReadAllBytes(path), TaskPoolSequencer.Default)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .SwitchMap(bytes => editing.Edit(
                    picked,
                    _ => Required.Value(editing.Editor).ReplacePicture(picked.Page, picked.Object.Index, bytes),
                    picked.Object.Bounds,
                    UiText.Get("Replaced the picture.")))
                .Catch<RxVoid, IOException>(editing.Unreadable);

        /// <summary>Writes the extracted picture on the pool.</summary>
        /// <param name="path">Where to save it.</param>
        /// <param name="data">The picture's bytes.</param>
        /// <returns>A cold signal that ends once the picture is saved.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal IObservable<RxVoid> WritePicture(string path, byte[] data) =>
            Signal.Start(() => WriteFile(path, data), TaskPoolSequencer.Default)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Select(_ => editing.PictureSaved());

        /// <summary>Says why the picture was not saved, or passes on a failure that is not expected.</summary>
        /// <param name="error">The failure.</param>
        /// <returns>A signal that ends for an expected failure, or fails with the same error.</returns>
        internal IObservable<RxVoid> SaveFailed(Exception error)
        {
            if (error is OperationCanceledException && editing.Lifetime.IsCancellationRequested)
            {
                return Signal.Return(RxVoid.Default);
            }

            if (error is not (InvalidOperationException or NotSupportedException or IOException or UnauthorizedAccessException))
            {
                return Signal.Throw<RxVoid>(error);
            }

            editing.Owner.SetNotice(LocalizedMessage.Literal($"{UiText.Get("Could not save the picture.")} {error.Message}"));
            return Signal.Return(RxVoid.Default);
        }

        /// <summary>Says the picture could not be read.</summary>
        /// <param name="error">The failure.</param>
        /// <returns>A signal that ends at once.</returns>
        private IObservable<RxVoid> Unreadable(IOException error)
        {
            editing.Owner.SetNotice(LocalizedMessage.Literal($"{UiText.Get("That picture could not be read.")} {error.Message}"));
            return Signal.Return(RxVoid.Default);
        }

        /// <summary>Says the picture was saved.</summary>
        /// <returns>The completion value.</returns>
        private RxVoid PictureSaved()
        {
            editing.Status = UiText.Get("Saved the picture.");
            return RxVoid.Default;
        }
    }
}
