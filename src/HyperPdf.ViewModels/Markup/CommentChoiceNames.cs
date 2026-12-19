// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Finds the names of the chosen widths, sizes and colours.</summary>
internal static class CommentChoiceNames
{
    /// <summary>Finds the name of a value in a list of named choices.</summary>
    /// <param name="choices">The choices.</param>
    /// <param name="value">The value.</param>
    /// <returns>The name, or the value in points when it is not one of the choices.</returns>
    internal static string NameOf(ReadOnlySpan<AnnotationValueOption> choices, float value)
    {
        foreach (var (name, choice) in choices)
        {
            if (Math.Abs(choice - value) < float.Epsilon)
            {
                return name;
            }
        }

        return UiText.Format("{0:0.#} pt", value);
    }

    /// <summary>Finds the name of a colour among named choices.</summary>
    /// <param name="choices">The choices.</param>
    /// <param name="color">The colour.</param>
    /// <returns>The name, or the colour in hexadecimal.</returns>
    internal static string NameOf(ReadOnlySpan<TextColorOption> choices, uint color)
    {
        foreach (var (name, choice) in choices)
        {
            if (choice == color)
            {
                return name;
            }
        }

        return string.Create(CultureInfo.InvariantCulture, $"#{color:X6}");
    }

    /// <summary>Finds the name of a line-spacing value among its choices.</summary>
    /// <param name="choices">The available choices.</param>
    /// <param name="value">The spacing value.</param>
    /// <returns>The matching name, or the value in points.</returns>
    internal static string NameOf(ReadOnlySpan<LineSpacingOption> choices, float value)
    {
        foreach (var choice in choices)
        {
            if (System.Math.Abs(choice.Value - value) < float.Epsilon)
            {
                return choice.Name;
            }
        }

        return UiText.Format("{0:0.#} pt", value);
    }

    /// <summary>Makes the change the words ask for, when any were typed.</summary>
    /// <param name="text">The words typed, or <see langword="null"/> when the question was given up.</param>
    /// <param name="add">Makes the change from the words typed.</param>
    /// <returns>The completion value.</returns>
    internal static RxVoid Typed(string? text, Action<string> add)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            add(text);
        }

        return RxVoid.Default;
    }
}
