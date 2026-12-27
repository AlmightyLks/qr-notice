namespace QrNotice.Tests;

public class QrReaderTests
{
    [Fact]
    public void Finds_every_code_and_its_position()
    {
        string[] texts = ["https://one.example", "https://two.example/?x=1", "WIFI:S:Home;;"];

        var codes = QrReader.Read(TestImage.Jpeg(texts))!.OrderBy(c => c.Corners[0].X).ToArray();

        Assert.Equal(texts, codes.Select(c => c.Text));
        for (var i = 0; i < codes.Length; i++)
        {
            Assert.InRange(codes[i].Corners.Average(p => p.X), 190 + i * 420, 210 + i * 420);
            Assert.InRange(codes[i].Corners.Average(p => p.Y), 350, 370);
        }
    }

    [Fact]
    public void Reads_unicode_text() =>
        Assert.Equal("https://two.example/ä?x=1", Assert.Single(QrReader.Read(UnicodePng)!).Text);

    [Fact]
    public void Returns_nothing_for_an_image_without_codes() => Assert.Empty(QrReader.Read(TestImage.Jpeg())!);

    [Fact]
    public void Rejects_data_that_is_not_an_image() => Assert.Null(QrReader.Read([1, 2, 3]));

    [Fact]
    public void Rejects_an_image_cut_off_after_its_header() => Assert.Null(QrReader.Read(BrokenPng));

    // Made with qrencode, because ZXingCpp 0.5.6 cuts non-ASCII text short when writing.
    private static byte[] UnicodePng => Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAIQAAACEAQMAAABrihHkAAAABlBMVEUAAAD///+l2Z/dAAAAAnRSTlP//8i138cAAAAJcEhZcwAACxIAAAsSAdLdfvwAAADISURBVEiJ7dRBjoQwDETRf4O6/y3rBjWqRMzQ7DruXY+FRHhIVhwbyDP4l1uQADLRWgxEvSztxUBQM3sthiKcj4gUTSWRCy+1vy+wU+ulF+9Lwztx41iIsbheH0tE2kMbJiJZfUK2BoI7TJZ7H4hIK/Wtp0fC2qUsxxmI3Jm03QaMJCbd5trkQNRvNx3QDKTRLarnNRBAsGdcA9FqYm6ZDwUpPfe/2o/FrIm6OngsUX8ivx08k+xvl13rsdCTXyV6JI/gCflm+QE3As8sW+GTKgAAAABJRU5ErkJggg==");

    // Valid signature and header, but a corrupt pixel stream.
    private static byte[] BrokenPng => Convert.FromHexString(
        "89504E470D0A1A0A0000000D4948445200000001000000010802000000907753DE" +
        "0000000449444154FFFFFFFF00000000");
}
