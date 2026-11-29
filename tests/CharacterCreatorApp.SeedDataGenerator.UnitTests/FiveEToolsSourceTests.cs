using FluentAssertions;

namespace CharacterCreatorApp.SeedDataGenerator.UnitTests;

public class FiveEToolsSourceTests
{
    [Fact]
    public void Constructor_WithNoSuchFolder_Throws()
    {
        // Act
        var act = () => new FiveEToolsSource(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()));

        // Assert
        act.Should().Throw<DirectoryNotFoundException>();
    }

    [Fact]
    public void Load_AFileReadBefore_IsTheCopyReadThen()
    {
        // Arrange
        using var folder = new FiveEToolsFolder().With("races.json", """{"race": []}""");
        var source = folder.Source();
        var first = source.Load("races.json");
        folder.With("races.json", """{"subrace": []}""");

        // Act
        var second = source.Load("races.json");

        // Assert - the class files are looked through several times and read once
        second.Should().BeSameAs(first);
    }

    [Fact]
    public void Load_AFileThatIsNoObject_Throws()
    {
        // Arrange
        using var folder = new FiveEToolsFolder().With("races.json", "null");

        // Act
        var act = () => folder.Source().Load("races.json");

        // Assert
        act.Should().Throw<InvalidDataException>().WithMessage("*races.json is not a JSON object");
    }

    [Fact]
    public void SpellFiles_AreEveryBooksSpellFileInNameOrder()
    {
        // Arrange
        using var folder = new FiveEToolsFolder()
            .With(Path.Combine("spells", "spells-xphb.json"), """{"book": "xphb"}""")
            .With(Path.Combine("spells", "spells-phb.json"), """{"book": "phb"}""")
            .With(Path.Combine("spells", "sources.json"), """{"book": "index"}""");

        // Act
        var books = folder.Source().SpellFiles().Select(file => file.Str("book")).ToList();

        // Assert - sources.json is the class list index, not a spell file
        books.Should().Equal("phb", "xphb");
    }
}
