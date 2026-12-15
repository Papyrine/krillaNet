using TUnit.Assertions.Enums;

/// <summary>
/// The ways a document is finished: to bytes, to a stream, and to a file.
/// </summary>
public class FinishTests
{
    static KrillaDocument Drawn()
    {
        var document = new KrillaDocument();

        using (var page = document.StartPage(PageSettings.A4))
        {
            page.Surface.FillRectangle(new(10, 10, 100, 100), Color.Gray(128));
        }

        return document;
    }

    /// <summary>
    /// PDF/A requires an ICC profile for CMYK content and krilla ships none, so this is
    /// rejected when it is finished.
    /// </summary>
    static KrillaDocument Rejected()
    {
        var document = new KrillaDocument(
            new()
            {
                Archival = PdfArchival.A2B,
                XmpMetadata = true
            });

        using (var page = document.StartPage(100, 100))
        {
            page.Surface.FillRectangle(new(10, 10, 90, 90), Color.Cmyk(20, 40, 0, 10));
        }

        return document;
    }

    static string TempPath() =>
        Path.Combine(Path.GetTempPath(), $"krilla-{Guid.NewGuid():N}.pdf");

    [Test]
    public async Task FinishToAStreamWritesWhatFinishReturns()
    {
        using var expected = Drawn();
        using var document = Drawn();
        using var stream = new MemoryStream();
        stream.Write("prefix"u8);

        document.Finish(stream);

        // Written from the stream's position, after what was already there.
        await Assert.That(stream.ToArray()[..6]).IsEquivalentTo("prefix"u8.ToArray(), CollectionOrdering.Matching);
        await Assert.That(stream.ToArray()[6..]).IsEquivalentTo(expected.Finish(), CollectionOrdering.Matching);
    }

    [Test]
    public async Task SaveWritesWhatFinishReturns()
    {
        var path = TempPath();

        try
        {
            using var expected = Drawn();
            using var document = Drawn();

            document.Save(path);

            await Assert.That(await File.ReadAllBytesAsync(path)).IsEquivalentTo(expected.Finish(), CollectionOrdering.Matching);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task FinishToAStreamWritesNothingForARejectedDocument()
    {
        using var document = Rejected();
        using var stream = new MemoryStream();

        await Assert.That(() => document.Finish(stream)).Throws<KrillaException>();
        await Assert.That(stream.Length).IsEqualTo(0);
    }

    [Test]
    public async Task SaveLeavesNoFileForARejectedDocument()
    {
        var path = TempPath();

        try
        {
            using var document = Rejected();

            await Assert.That(() => document.Save(path)).Throws<KrillaException>();
            await Assert.That(File.Exists(path)).IsFalse();
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task FinishingToAStreamConsumesTheDocument()
    {
        using var document = Drawn();
        using var stream = new MemoryStream();
        document.Finish(stream);

        await Assert.That(() => document.Finish(stream)).Throws<KrillaException>();
        await Assert.That(() => document.StartPage(100, 100)).Throws<KrillaException>();
    }

    /// <summary>
    /// Two whole pieces and one byte over, in a pattern whose period (251) does not divide the
    /// piece size, so a piece written from the wrong offset shows.
    /// </summary>
    [Test]
    public async Task ANativeBufferIsWrittenAPieceAtATime()
    {
        var length = KrillaNative.WriteChunk * 2 + 1;
        var expected = new byte[length];

        for (var index = 0; index < length; index++)
        {
            expected[index] = (byte) (index % 251);
        }

        var buffer = Marshal.AllocHGlobal(length);

        try
        {
            Marshal.Copy(expected, 0, buffer, length);
            using var stream = new RecordingStream();

            KrillaNative.WriteBuffer(buffer, (nuint) length, stream);

            await Assert.That(stream.Writes).IsEquivalentTo([KrillaNative.WriteChunk, KrillaNative.WriteChunk, 1], CollectionOrdering.Matching);
            await Assert.That(stream.ToArray().AsSpan().SequenceEqual(expected)).IsTrue();
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    [Test]
    public async Task AnEmptyNativeBufferWritesNothing()
    {
        using var stream = new RecordingStream();

        KrillaNative.WriteBuffer(IntPtr.Zero, 0, stream);

        await Assert.That(stream.Writes).IsEmpty();
    }

    class RecordingStream : MemoryStream
    {
        public List<int> Writes { get; } = [];

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            Writes.Add(buffer.Length);
            base.Write(buffer);
        }
    }
}
