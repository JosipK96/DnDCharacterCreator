using System.Text.Json.Nodes;

using FluentAssertions;

namespace CharacterCreatorApp.SeedDataGenerator.UnitTests;

public sealed class SeedWriterTests : IDisposable
{
    private readonly FiveEToolsFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task WriteAsync_TheRows_AreIndentedJsonWithApostrophesAsThemselves()
    {
        // Act
        await SeedWriter.WriteAsync(_folder.Root, "Rows.json", ["thieves' tools", "lute"], id => id);

        // Assert
        var text = await File.ReadAllTextAsync(Path.Combine(_folder.Root, "Rows.json"), TestContext.Current.CancellationToken);
        text.Should().Be($"[{Environment.NewLine}  \"thieves' tools\",{Environment.NewLine}  \"lute\"{Environment.NewLine}]{Environment.NewLine}");
    }

    [Fact]
    public async Task WriteAsync_OverAFile_ReplacesIt()
    {
        // Arrange - a file in an older shape counts as having no rows rather than stopping the run
        _folder.With("Rows.json", """{"older": "shape"}""");

        // Act
        await SeedWriter.WriteAsync(_folder.Root, "Rows.json", [new Row("dwarf", ["hill_dwarf"])], r => r.Id, r => r.Subraces);
        await SeedWriter.WriteAsync(_folder.Root, "Rows.json", [new Row("elf", [])], r => r.Id, r => r.Subraces);

        // Assert
        var rows = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(_folder.Root, "Rows.json"), TestContext.Current.CancellationToken))!.AsArray();
        rows.Select(r => r.Str("Id")).Should().Equal("elf");
    }

    [Fact]
    public async Task WriteAsync_AnIdTwice_ThrowsAndWritesNothing()
    {
        // Act
        var act = () => SeedWriter.WriteAsync(_folder.Root, "Rows.json", ["lute", "lute"], id => id);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("Rows.json would have these ids twice: lute");
        File.Exists(Path.Combine(_folder.Root, "Rows.json")).Should().BeFalse();
    }

    private sealed record Row(string Id, List<string> Subraces);
}
