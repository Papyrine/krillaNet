/// <summary>
/// <see cref="Font.Shape(string, TextDirection, string)"/>, with a font that has one ligature of each kind.
/// </summary>
public class ShapeTests
{
    static readonly Font font = Font.LoadFile(Path.Combine(TestFonts.Source, "Ligatures.ttf"));

    [Test]
    [Arguments("fi", "", 1)]
    [Arguments("fi", "liga=0", 2)]
    [Arguments("ct", "", 2)]
    [Arguments("ct", "dlig", 1)]
    [Arguments("fict", "liga=0,dlig", 3)]
    public async Task FeaturesDecideHowManyGlyphsThereAre(string text, string features, int glyphs) =>
        await Assert.That(font.Shape(text, TextDirection.Auto, features).Length).IsEqualTo(glyphs);

    [Test]
    public async Task AFeatureThatIsNotOneIsRefused() =>
        await Assert.That(() => font.Shape("fi", TextDirection.Auto, "ligatures")).Throws<KrillaException>();
}
