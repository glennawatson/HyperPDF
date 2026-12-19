// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json;

namespace HyperPdf.ViewModels.Output;

/// <summary>Writes the recipe of a batch to a file.</summary>
internal static class BatchRecipes
{
    /// <summary>Saves the current recipe into the temporary stream.</summary>
    /// <param name="stream">The JSON destination.</param>
    /// <param name="recipe">The chosen operations.</param>
    /// <param name="token">Cancels the save.</param>
    /// <returns>Whether writing finished.</returns>
    internal static async Task<bool> WriteRecipeAsync(Stream stream, BatchActionRecipe recipe, CancellationToken token)
    {
        await JsonSerializer.SerializeAsync(stream, recipe, BatchActionJsonContext.Default.BatchActionRecipe, token).ConfigureAwait(false);
        return true;
    }
}
