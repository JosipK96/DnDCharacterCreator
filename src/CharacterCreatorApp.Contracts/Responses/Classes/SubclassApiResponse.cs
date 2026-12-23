namespace CharacterCreatorApp.Contracts.Responses.Classes;

// SpellListClassId is a class whose whole spell list the subclass picks from, such as the
// Wizard's for an Eldritch Knight; null for most subclasses. LanguageInsteadOfSkillLevel is the
// level from which a Cavalier or Samurai may learn a language in place of its skill; null for a
// subclass that offers none.
public record SubclassApiResponse(
    string Id,
    string Name,
    string ClassId,
    string Source,
    string? SpellListClassId,
    List<SpellProgressionApiResponse> SpellProgression,
    int? LanguageInsteadOfSkillLevel = null
);
