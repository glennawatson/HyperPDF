// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using System.Text;
using HyperPdf.Vision;

namespace HyperPdf.Core.Tests.Vision;

/// <summary>Writes a captioning model small enough to make by hand: each word it says decides the next, whatever the picture shows.</summary>
internal static class TinyCaptionModel
{
    /// <summary>How many tokens the model knows. The token that starts a caption counts as the first.</summary>
    internal const int Tokens = 4;

    /// <summary>The token that ends a caption.</summary>
    internal const int EndToken = 3;

    /// <summary>The ONNX number of the float type.</summary>
    private const int FloatType = 1;

    /// <summary>The ONNX number of the 64 bit integer type.</summary>
    private const int LongType = 7;

    /// <summary>The ways Protocol Buffers writes a field, which share a number with the field.</summary>
    private const int ProtocolKinds = 8;

    /// <summary>The decoder's input of tokens.</summary>
    private const string Ids = "input_ids";

    /// <summary>The decoder's input from the encoder.</summary>
    private const string Seen = "encoder_hidden_states";

    /// <summary>The decoder's output.</summary>
    private const string Scores = "logits";

    /// <summary>Writes the files of the model.</summary>
    /// <param name="folder">Where they go.</param>
    /// <param name="next">The token that follows each token.</param>
    /// <param name="maximum">The most tokens of a caption, with the one that starts it.</param>
    internal static void Write(string folder, int[] next, int maximum)
    {
        File.WriteAllBytes(Path.Combine(folder, DistilVitModel.VocabularyFile), """{"_":0,"a":1,"Ġdog":2,"<end>":3}"""u8);
        File.WriteAllText(Path.Combine(folder, DistilVitModel.GenerationFile), $$"""{"max_length":{{maximum}},"eos_token_id":{{EndToken}}}""");
        File.WriteAllBytes(Path.Combine(folder, DistilVitModel.EncoderFile), Encoder());
        File.WriteAllBytes(Path.Combine(folder, DistilVitModel.DecoderFile), Decoder(next));
    }

    /// <summary>Makes the encoder: the mean of each colour of the picture.</summary>
    /// <returns>The model file.</returns>
    private static byte[] Encoder() => Model(
    [
        .. Part(GraphField.Node, Node("GlobalAveragePool", ["pixel_values"], "seen")),
        .. Part(GraphField.Input, Value("pixel_values", FloatType)),
        .. Part(GraphField.Output, Value("seen", FloatType)),
    ]);

    /// <summary>Makes the decoder: a table with the score of each token after each other token.</summary>
    /// <param name="next">The token that follows each token.</param>
    /// <returns>The model file.</returns>
    private static byte[] Decoder(int[] next)
    {
        var table = new float[Tokens * Tokens];
        for (var token = 0; token < Tokens; token++)
        {
            table[(token * Tokens) + next[token]] = 1;
        }

        return Model(
        [
            .. Part(GraphField.Node, Node("Mod", [Ids, "count"], "row")),
            .. Part(GraphField.Node, Node("Gather", ["rows", "row"], Scores)),
            .. Part(GraphField.Initializer, Tensor("count", LongType, [1], MemoryMarshal.AsBytes<long>([Tokens]))),
            .. Part(GraphField.Initializer, Tensor("rows", FloatType, [Tokens, Tokens], MemoryMarshal.AsBytes(table))),
            .. Part(GraphField.Input, Value(Ids, LongType)),
            .. Part(GraphField.Input, Value(Seen, FloatType)),
            .. Part(GraphField.Output, Value(Scores, FloatType)),
        ]);
    }

    /// <summary>Wraps a graph as a model.</summary>
    /// <param name="graph">The graph's fields.</param>
    /// <returns>The model file.</returns>
    private static byte[] Model(byte[] graph)
    {
        const int FormatField = 1;
        const int Format = 8;
        const int GraphOfModel = 7;
        const int OperatorsField = 8;
        const int VersionField = 2;
        const int Operators = 13;
        return [.. Number(FormatField, Format), .. Bytes(GraphOfModel, [.. Text((int)GraphField.Name, "tiny"), .. graph]), .. Bytes(OperatorsField, Number(VersionField, Operators))];
    }

    /// <summary>Makes an operation.</summary>
    /// <param name="operation">Its name.</param>
    /// <param name="inputs">What it reads.</param>
    /// <param name="output">What it makes.</param>
    /// <returns>The fields.</returns>
    private static byte[] Node(string operation, string[] inputs, string output)
    {
        const int OutputField = 2;
        const int OperationField = 4;
        return [.. inputs.SelectMany(static name => Text(1, name)), .. Text(OutputField, output), .. Text(OperationField, operation)];
    }

    /// <summary>Makes an input or output of any shape.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="type">Its element type.</param>
    /// <returns>The fields.</returns>
    private static byte[] Value(string name, int type)
    {
        const int TypeField = 2;
        return [.. Text(1, name), .. Bytes(TypeField, Bytes(1, Number(1, type)))];
    }

    /// <summary>Makes a constant.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="type">Its element type.</param>
    /// <param name="shape">Its shape.</param>
    /// <param name="data">Its values.</param>
    /// <returns>The fields.</returns>
    private static byte[] Tensor(string name, int type, int[] shape, ReadOnlySpan<byte> data)
    {
        const int TypeField = 2;
        const int NameField = 8;
        const int DataField = 9;
        return [.. shape.SelectMany(static size => Number(1, size)), .. Number(TypeField, type), .. Text(NameField, name), .. Bytes(DataField, data)];
    }

    /// <summary>Makes one part of a graph.</summary>
    /// <param name="field">The kind of part.</param>
    /// <param name="content">The part.</param>
    /// <returns>The field.</returns>
    private static byte[] Part(GraphField field, byte[] content) => Bytes((int)field, content);

    /// <summary>Makes a field of text.</summary>
    /// <param name="field">The field's number.</param>
    /// <param name="text">The text.</param>
    /// <returns>The field.</returns>
    private static byte[] Text(int field, string text) => Bytes(field, Encoding.UTF8.GetBytes(text));

    /// <summary>Makes a field of bytes, which is how Protocol Buffers nests messages.</summary>
    /// <param name="field">The field's number.</param>
    /// <param name="content">The bytes.</param>
    /// <returns>The field.</returns>
    private static byte[] Bytes(int field, ReadOnlySpan<byte> content)
    {
        const int LengthKind = 2;
        return [.. Variable((field * ProtocolKinds) + LengthKind), .. Variable(content.Length), .. content];
    }

    /// <summary>Makes a field of a whole number.</summary>
    /// <param name="field">The field's number.</param>
    /// <param name="value">The number.</param>
    /// <returns>The field.</returns>
    private static byte[] Number(int field, int value) => [.. Variable(field * ProtocolKinds), .. Variable(value)];

    /// <summary>Writes a number seven bits at a time, lowest first.</summary>
    /// <param name="value">The number.</param>
    /// <returns>The bytes.</returns>
    private static byte[] Variable(int value)
    {
        const int Bits = 7;
        const int More = 0x80;
        var bytes = new List<byte>();
        for (; value >= More; value >>= Bits)
        {
            bytes.Add((byte)(value | More));
        }

        bytes.Add((byte)value);
        return [.. bytes];
    }
}
