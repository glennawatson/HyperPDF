// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Engine;

/// <summary>The slot of each document service in a document's feature slots, grouped as document, editing and form services.</summary>
internal enum FeatureSlot
{
    /// <summary>Not a service the registry creates.</summary>
    None = -1,

    /// <summary>The attachment source.</summary>
    Attachments = 0,

    /// <summary>The signature source.</summary>
    Signatures = 1,

    /// <summary>The content check.</summary>
    ContentCheck = 2,

    /// <summary>The layer source.</summary>
    Layers = 3,

    /// <summary>The document optimizer.</summary>
    Optimizer = 4,

    /// <summary>The document redactor.</summary>
    Redactor = 5,

    /// <summary>The tagged structure source.</summary>
    TaggedStructure = 7,

    /// <summary>The PDF/A copy writer.</summary>
    ArchiveCopyWriter = 8,

    /// <summary>The separation source.</summary>
    Separations = 9,

    /// <summary>The PDF 2.0 copy writer.</summary>
    Pdf20CopyWriter = 10,

    /// <summary>The text layout source, the last document service.</summary>
    TextLayout = 11,

    /// <summary>The page management source, the first editing service.</summary>
    PageManagement = 12,

    /// <summary>The annotation editor.</summary>
    AnnotationEditor = 13,

    /// <summary>The text box editor.</summary>
    TextBoxEditor = 14,

    /// <summary>The image signature editor.</summary>
    ImageSignatureEditor = 15,

    /// <summary>The text layer writer.</summary>
    TextLayerWriter = 16,

    /// <summary>The page exporter, the last editing service.</summary>
    PageExporter = 17,

    /// <summary>The form order, the first form service.</summary>
    FormOrder = 18,

    /// <summary>The form actions.</summary>
    FormActions = 19,

    /// <summary>The form highlight.</summary>
    FormHighlight = 20,

    /// <summary>The form filler.</summary>
    FormFiller = 21,

    /// <summary>The document requirements check.</summary>
    Requirements = 23,

    /// <summary>The document protector.</summary>
    Protector = 24,

    /// <summary>The form field designer.</summary>
    FormDesigner = 27,

    /// <summary>The flattened copy writer.</summary>
    FlattenCopyWriter = 28,

    /// <summary>The certificate signer.</summary>
    Signer = 29,

    /// <summary>The tag editor, the last service.</summary>
    TagEditor = 30,

    /// <summary>The page sharpness choices, after the last service.</summary>
    RenderSharpness = 31,

    /// <summary>The document parts and article threads.</summary>
    PartSource = 33,

    /// <summary>What a page offers assistive technology beyond its reading blocks.</summary>
    PageSemantics = 34,

    /// <summary>Showing and hiding form fields by name.</summary>
    FormVisibility = 36,

    /// <summary>The sound and video a document carries.</summary>
    MediaSource = 37,

    /// <summary>Exporting pages as pictures and vector drawings.</summary>
    PageFileExporter = 38,

    /// <summary>Reading and changing the text, pictures and drawings of a page.</summary>
    PageContentEditor = 39,

    /// <summary>Stamping text, a background colour and a crop on pages.</summary>
    PageDecorator = 40,

    /// <summary>Taking hidden information out of the document.</summary>
    DocumentSanitizer = 42,

    /// <summary>Letting go of what is kept only to draw pages faster, while the document is not shown.</summary>
    IdleRenderMemory = 43,

    /// <summary>Writing the form's answers to an FDF or XFDF file.</summary>
    FormDataExporter = 45,

    /// <summary>Writing every page's text to a file.</summary>
    DocumentTextExporter = 46,

    /// <summary>Reading a form's answers from an FDF or XFDF file.</summary>
    FormDataImporter = 47,

    /// <summary>Reading and writing editable comments.</summary>
    CommentDataExchange = 48,

    /// <summary>Writing each embedded picture to a file.</summary>
    EmbeddedImageExporter = 49,

    /// <summary>Shows a local ink proof.</summary>
    PageInkPreview = 50,

    /// <summary>The writer for processed PDF copies.</summary>
    DocumentCopyWriter = 51,

    /// <summary>The page's declared measurement scale.</summary>

    /// <summary>Compares the document against another document.</summary>
    DocumentComparer = 53,
}
