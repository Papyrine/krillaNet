namespace Krilla;

/// <summary>
/// A PDF document under construction. The entry point to the library.
/// </summary>
/// <remarks>
/// <para>
/// Pages are added one at a time: krilla keeps global serialization state, so only one page
/// can be open at a time and a second <see cref="StartPage(Size)"/> throws until the first is
/// closed. <see cref="Page"/> implements <see cref="IDisposable"/>, so a <c>using</c>
/// statement handles that.
/// </para>
/// <para>
/// <see cref="Finish()"/>, <see cref="Finish(Stream)"/> and <see cref="Save"/> serialize and
/// consume the document; nothing can be added afterwards.
/// </para>
/// <para>
/// Not thread safe. A document and everything reachable from it must be used from one thread
/// at a time. Separate documents are genuinely independent and can be built in parallel.
/// </para>
/// </remarks>
public sealed class KrillaDocument :
    IDisposable
{
    IntPtr handle;
    Page? openPage;
    readonly List<IDisposable> tracked = [];

    /// <summary>
    /// Creates an empty document with default settings: PDF 1.7, compressed, no conformance
    /// profile.
    /// </summary>
    public KrillaDocument()
    {
        KrillaNative.EnsureLoaded();
        Status.Check(KrillaNative.krilla_document_new(out handle), "Creating a document");
    }

    /// <summary>
    /// Creates an empty document with explicit settings.
    /// </summary>
    /// <exception cref="KrillaException">
    /// The combination is invalid — for instance a conformance level needing a newer PDF
    /// version than the one requested.
    /// </exception>
    public KrillaDocument(DocumentOptions options)
    {
        KrillaNative.EnsureLoaded();
        Status.Check(
            KrillaNative.krilla_document_new_with(options.ToNative(), out handle),
            "Creating a document");
    }

    internal IntPtr Handle
    {
        get
        {
            ObjectDisposedException.ThrowIf(handle == IntPtr.Zero, this);
            return handle;
        }
    }

    /// <summary>
    /// Keeps a resource alive for the document's lifetime.
    /// </summary>
    /// <remarks>
    /// Used for paints created implicitly by convenience overloads, which the caller never
    /// sees and therefore cannot dispose.
    /// </remarks>
    internal void Track(IDisposable resource) =>
        tracked.Add(resource);

    /// <summary>
    /// Opens a page of the given size, in points.
    /// </summary>
    /// <exception cref="KrillaException">
    /// Another page is already open, the document has been finished, or the size is not
    /// strictly positive.
    /// </exception>
    public Page StartPage(Size size) =>
        StartPage(new PageSettings(size));

    /// <inheritdoc cref="StartPage(Size)" />
    public Page StartPage(float width, float height) =>
        StartPage(new Size(width, height));

    /// <inheritdoc cref="StartPage(Size)" />
    public Page StartPage(PageSettings settings)
    {
        Status.Check(
            KrillaNative.krilla_document_start_page(Handle, settings.ToNative(), out var token),
            "Starting a page");

        var page = new Page(this, token);
        openPage = page;
        return page;
    }

    internal void ClosePage(Page page, ulong token)
    {
        if (!ReferenceEquals(openPage, page))
        {
            return;
        }

        openPage = null;
        Status.Check(KrillaNative.krilla_document_close_page(Handle, token), "Closing a page");
    }

    /// <summary>
    /// Applies document metadata.
    /// </summary>
    /// <remarks>
    /// Cannot be called while a page is open.
    /// </remarks>
    public KrillaDocument SetMetadata(DocumentMetadata metadata)
    {
        var built = metadata.Build();

        try
        {
            Status.Check(
                KrillaNative.krilla_document_set_metadata(Handle, built),
                "Setting the metadata");
        }
        finally
        {
            KrillaNative.krilla_metadata_free(built);
        }

        return this;
    }

    /// <summary>
    /// Sets the document outline, shown in a viewer's bookmark pane.
    /// </summary>
    /// <remarks>
    /// Cannot be called while a page is open. Entries may reference pages that do not exist
    /// yet.
    /// </remarks>
    public KrillaDocument SetOutline(params IReadOnlyList<OutlineItem> items)
    {
        Status.Check(KrillaNative.krilla_outline_new(out var outline), "Creating an outline");

        try
        {
            foreach (var item in items)
            {
                var node = item.Build();

                try
                {
                    Status.Check(
                        KrillaNative.krilla_outline_push(outline, node),
                        "Adding an outline entry");
                }
                finally
                {
                    KrillaNative.krilla_outline_node_free(node);
                }
            }

            Status.Check(
                KrillaNative.krilla_document_set_outline(Handle, outline),
                "Setting the outline");
        }
        finally
        {
            KrillaNative.krilla_outline_free(outline);
        }

        return this;
    }

    /// <summary>
    /// Applies the logical structure tree.
    /// </summary>
    /// <remarks>
    /// Cannot be called while a page is open — annotation identifiers do not resolve until
    /// their page closes. Requires <see cref="DocumentOptions.EnableTagging"/>.
    /// </remarks>
    public KrillaDocument SetTagTree(TagTree tree)
    {
        // The structure was recorded on the managed side so tags stayed mutable while it was
        // being built; this is where it is actually pushed down.
        tree.Flatten();

        Status.Check(
            KrillaNative.krilla_document_set_tag_tree(Handle, tree.Handle),
            "Setting the tag tree");
        return this;
    }

    /// <summary>
    /// Registers a named destination other documents can link to.
    /// </summary>
    public KrillaDocument RegisterDestination(string name, int pageIndex, Point target = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
        var utf8 = Encoding.UTF8.GetBytes(name);

        Status.Check(
            KrillaNative.krilla_document_register_named_destination(
                Handle,
                utf8,
                (nuint) utf8.Length,
                (uint) pageIndex,
                target.ToNative()),
            "Registering a named destination");
        return this;
    }

    /// <summary>
    /// Attaches a file to the document.
    /// </summary>
    /// <param name="path">The name the attachment appears under. Must be unique.</param>
    /// <param name="data">The file contents.</param>
    /// <param name="mimeType">The media type, such as <c>text/plain</c>.</param>
    /// <param name="description">A human-readable description.</param>
    /// <param name="association">How the attachment relates to the document.</param>
    /// <param name="modified">When the attachment was last changed.</param>
    /// <remarks>
    /// PDF/A-3 and PDF/A-4f require <paramref name="association"/> to be meaningful rather
    /// than left at its default.
    /// </remarks>
    public KrillaDocument EmbedFile(
        string path,
        ReadOnlySpan<byte> data,
        string? mimeType = null,
        string? description = null,
        FileAssociation association = FileAssociation.Unspecified,
        DateTimeOffset? modified = null)
    {
        var pathUtf8 = Encoding.UTF8.GetBytes(path);
        var mimeUtf8 = Tag.Utf8(mimeType);
        var descriptionUtf8 = Tag.Utf8(description);

        Status.Check(
            KrillaNative.krilla_document_embed_file(
                Handle,
                pathUtf8,
                (nuint) pathUtf8.Length,
                mimeUtf8,
                Tag.Length(mimeType, mimeUtf8),
                descriptionUtf8,
                Tag.Length(description, descriptionUtf8),
                data,
                (nuint) data.Length,
                (int) association,
                modified is { } value ? DocumentMetadata.ToNative(value) : default,
                modified is not null,
                -1),
            "Embedding a file");
        return this;
    }

    /// <summary>
    /// Appends pages from an existing PDF to this document.
    /// </summary>
    /// <remarks>
    /// To paint a page into an area of a page being composed instead, use
    /// <see cref="Surface.DrawPdfPage"/>.
    /// </remarks>
    public KrillaDocument EmbedPdfPages(PdfSource source, params IReadOnlyList<int> pageIndices)
    {
        var indices = new nuint[pageIndices.Count];

        for (var index = 0; index < pageIndices.Count; index++)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(pageIndices[index]);
            indices[index] = (nuint) pageIndices[index];
        }

        Status.Check(
            KrillaNative.krilla_document_embed_pdf_pages(
                Handle,
                source.Handle,
                indices,
                (nuint) indices.Length),
            "Embedding PDF pages");
        return this;
    }

    /// <summary>
    /// Serializes the document to PDF bytes.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Consumes the document: nothing can be added afterwards, though
    /// <see cref="Dispose"/> must still be called.
    /// </para>
    /// <para>
    /// The PDF is held twice for a moment, in krilla's native buffer and in the array copied
    /// from it. For a large document, <see cref="Finish(Stream)"/> and <see cref="Save"/> write
    /// from the native buffer instead.
    /// </para>
    /// </remarks>
    /// <exception cref="KrillaException">
    /// A page is still open, the document has already been finished, krilla rejected the
    /// document — most often a validation failure against a PDF/A or PDF/UA profile — or the
    /// PDF is larger than a byte array holds.
    /// </exception>
    public byte[] Finish()
    {
        var (ptr, len) = Serialize();

        if (len > (nuint) Array.MaxLength)
        {
            KrillaNative.krilla_buffer_free(ptr, len);
            throw new KrillaException(
                $"The PDF is {len} bytes, more than a byte array holds. Finish it to a stream or save it to a file instead.");
        }

        return KrillaNative.TakeBuffer(ptr, len);
    }

    /// <summary>
    /// Serializes the document and writes the PDF to a stream.
    /// </summary>
    /// <remarks>
    /// <para>
    /// krilla serializes the whole document into one native buffer, and this writes the stream
    /// straight from it, so the PDF is not copied into managed memory as well, and is not
    /// limited to what a byte array holds as <see cref="Finish()"/> is. The stream is written to
    /// from its current position, and is neither flushed nor closed.
    /// </para>
    /// <para>
    /// Consumes the document: nothing can be added afterwards, though <see cref="Dispose"/>
    /// must still be called. Nothing is written when the document is rejected.
    /// </para>
    /// </remarks>
    /// <exception cref="KrillaException">
    /// A page is still open, the document has already been finished, or krilla rejected the
    /// document — most often a validation failure against a PDF/A or PDF/UA profile.
    /// </exception>
    public void Finish(Stream output)
    {
        ArgumentNullException.ThrowIfNull(output);
        var (ptr, len) = Serialize();

        try
        {
            KrillaNative.WriteBuffer(ptr, len, output);
        }
        finally
        {
            KrillaNative.krilla_buffer_free(ptr, len);
        }
    }

    /// <summary>
    /// Serializes the document and writes it to a file.
    /// </summary>
    /// <remarks>
    /// The file is written as <see cref="Finish(Stream)"/> writes a stream, and is created only
    /// once the document has serialized, so a document krilla rejects leaves no file behind.
    /// </remarks>
    public void Save(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        var (ptr, len) = Serialize();

        try
        {
            using var file = File.Create(path);
            KrillaNative.WriteBuffer(ptr, len, file);
        }
        finally
        {
            KrillaNative.krilla_buffer_free(ptr, len);
        }
    }

    /// <summary>
    /// Serializes the document into a native buffer, which the caller frees with
    /// <c>krilla_buffer_free</c>.
    /// </summary>
    (IntPtr Pointer, nuint Length) Serialize()
    {
        var status = KrillaNative.krilla_document_finish(
            Handle,
            out var ptr,
            out var len,
            out var error);

        if (status == Status.KrillaError)
        {
            throw BuildError(error);
        }

        Status.Check(status, "Finishing the document");
        return (ptr, len);
    }

    static KrillaException BuildError(IntPtr error)
    {
        if (error == IntPtr.Zero)
        {
            return new("The document could not be finished.");
        }

        try
        {
            if (KrillaNative.krilla_error_message(error, out var ptr, out var len) == Status.Ok &&
                ptr != IntPtr.Zero)
            {
                var message = Encoding.UTF8.GetString(KrillaNative.TakeBuffer(ptr, len));
                return new($"The document could not be finished: {message}");
            }

            return new("The document could not be finished.");
        }
        finally
        {
            KrillaNative.krilla_error_free(error);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var resource in tracked)
        {
            resource.Dispose();
        }

        tracked.Clear();

        if (handle == IntPtr.Zero)
        {
            return;
        }

        KrillaNative.krilla_document_free(handle);
        handle = IntPtr.Zero;
    }
}