using CharacterCreatorApp.Domain.DomainModels.Languages;

using FluentAssertions;

namespace CharacterCreatorApp.SeedDataGenerator.UnitTests;

public class LanguageImporterTests
{
    [Fact]
    public void Import_EveryBooksLanguages_AreNameAndBookIdsInIdOrder()
    {
        // Arrange
        const string Languages = """
            {"language": [
                {"name": "Gnomish", "source": "XPHB", "type": "standard", "script": "Dwarvish"},
                {"name": "Gnomish", "source": "PHB", "type": "standard", "script": "Dwarvish"},
                {"name": "Gnomish", "source": "XGE", "_copy": {"name": "Gnomish", "source": "PHB"}}
            ]}
            """;
        using var folder = new FiveEToolsFolder().With("languages.json", Languages);

        // Act
        var languages = new LanguageImporter(folder.Source()).Import();

        // Assert - a 5etools copy is left out
        languages.Should().BeEquivalentTo(
            [
                new Language { Id = "gnomish-phb", Name = "Gnomish", Type = Language.StandardType, Script = "Dwarvish", Source = "PHB" },
                new Language { Id = "gnomish-xphb", Name = "Gnomish", Type = Language.StandardType, Script = "Dwarvish", Source = "XPHB" },
            ],
            options => options.WithStrictOrdering());
    }

    [Theory]
    [InlineData("""{"name": "Sylvan", "source": "PHB", "type": "exotic"}""", Language.ExoticType)]
    [InlineData("""{"name": "Sylvan", "source": "XPHB", "type": "rare"}""", Language.ExoticType)]
    [InlineData("""{"name": "Sylvan", "source": "PHB"}""", Language.StandardType)]
    [InlineData("""{"name": "Sylvan", "source": "PHB", "type": "secret"}""", Language.SecretType)]
    public void Import_ALanguagesType_IsTheAppsName(string language, string expected)
    {
        // Arrange - a language without a type is a creature's; the 2024 book's "rare" is the 2014 "exotic"
        using var folder = new FiveEToolsFolder().With("languages.json", $$"""{"language": [{{language}}]}""");

        // Act
        var languages = new LanguageImporter(folder.Source()).Import();

        // Assert
        languages.Should().ContainSingle().Which.Type.Should().Be(expected);
    }
}
