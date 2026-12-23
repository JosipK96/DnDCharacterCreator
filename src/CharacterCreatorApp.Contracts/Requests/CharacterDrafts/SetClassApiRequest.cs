namespace CharacterCreatorApp.Contracts.Requests.CharacterDrafts
{
    public class SetClassApiRequest
    {
        public required string ClassId { get; set; }
        public string? SubclassId { get; set; }

        /// <summary>Whether a Cavalier or Samurai learns a language in place of its skill.</summary>
        public bool TakesLanguageInsteadOfSkill { get; set; }
    }
}
