namespace CharacterCreatorApp.SeedDataGenerator.UnitTests;

/// <summary>
/// The tests that run an importer. SourceBooks and SrdText keep what they noted for the whole run,
/// as the generator needs, so these run one at a time and after the others rather than beside them.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ImporterRun
{
    public const string Name = "Importer run";
}
