// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using HyperPdf.Core.Ocr;
using HyperPdf.Ocr.Layout;
using HyperPdf.Ocr.Lstm;

namespace HyperPdf.Ocr;

/// <summary>
/// Recognises text in managed code, with the recurrent networks stored in Tesseract language data files. When the
/// language data is missing or unusable the engine reports <see cref="IsAvailable"/> as <see langword="false"/> and
/// recognises nothing.
/// </summary>
[DebuggerDisplay("ManagedOcrEngine: {Language} available={IsAvailable}")]
public sealed class ManagedOcrEngine : IOcrEngine
{
    /// <summary>Words recognised with less confidence than this are noise, not text.</summary>
    private const float MinimumConfidence = 20;

    /// <summary>The extension of a language data file.</summary>
    private const string DataExtension = ".traineddata";

    /// <summary>The models, one for each language.</summary>
    private readonly List<LstmModel> _models = [];

    /// <summary>The working memory, kept between pages so reading a page does not allocate.</summary>
    private readonly RecognitionScratch _scratch = new();

    /// <summary>The words found on the page being read, before the unsure ones are dropped.</summary>
    private readonly List<OcrWord> _found = [];

    /// <summary>Initializes a new instance of the <see cref="ManagedOcrEngine"/> class, using installed language data.</summary>
    /// <param name="language">The language, for example <c>eng</c> or <c>eng+deu</c>.</param>
    public ManagedOcrEngine(string language)
        : this(language, null)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ManagedOcrEngine"/> class.</summary>
    /// <param name="language">The language, for example <c>eng</c> or <c>eng+deu</c>.</param>
    /// <param name="packDirectory">The folder of downloaded language packs, searched first; <see langword="null"/> for none.</param>
    public ManagedOcrEngine(string language, string? packDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(language);
        Language = language;
        if (OcrDataFolders.FindDataDirectory(language, packDirectory) is not { } directory)
        {
            Status = OcrEngineStatus.LanguageMissing;
            return;
        }

        DataDirectory = directory;
        Status = TryLoad(directory, language) ? OcrEngineStatus.Ready : OcrEngineStatus.StartFailed;
    }

    /// <summary>Gets the folder holding the language data shipped with the app, or <see langword="null"/> when there is none.</summary>
    public static string? BundledDataDirectory { get; } = OcrDataFolders.FindBundledDataDirectory();

    /// <summary>Gets the language the engine recognises.</summary>
    public string Language { get; }

    /// <summary>Gets the folder the language data was read from, or <see langword="null"/> when none was found.</summary>
    public string? DataDirectory { get; }

    /// <inheritdoc/>
    public bool IsAvailable => _models.Count > 0;

    /// <inheritdoc/>
    public OcrEngineStatus Status { get; }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _models.Clear();

    /// <inheritdoc/>
    public void Recognize(ReadOnlySpan<byte> image, int width, int height, float pixelsPerPoint, List<OcrWord> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelsPerPoint);
        ArgumentOutOfRangeException.ThrowIfLessThan(image.Length, width * height);
        if (_models.Count == 0)
        {
            return;
        }

        _found.Clear();
        PageReader.Read(CollectionsMarshal.AsSpan(_models), image, width, height, new(pixelsPerPoint, _found, _scratch));
        foreach (var word in _found)
        {
            if (word.Confidence >= MinimumConfidence)
            {
                output.Add(word);
            }
        }
    }

    /// <summary>Loads the model of every language in a language string.</summary>
    /// <param name="directory">The folder holding the data.</param>
    /// <param name="language">The languages separated by <c>+</c>.</param>
    /// <returns><see langword="true"/> when every model loaded.</returns>
    private bool TryLoad(string directory, string language)
    {
        try
        {
            foreach (var range in language.AsSpan().Split('+'))
            {
                var path = Path.Combine(directory, string.Concat(language.AsSpan()[range], DataExtension));
                _models.Add(LstmModel.Load(TrainedData.Open(File.ReadAllBytes(path))));
            }

            return true;
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            _models.Clear();
            return false;
        }
    }
}
