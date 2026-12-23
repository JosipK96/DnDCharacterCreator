using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.DomainModels.Proficiencies;
using CharacterCreatorApp.Infrastructure.Persistence.Extensions;

using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;

namespace CharacterCreatorApp.Infrastructure.Persistence.EntityConfigurations.Classes
{
    public class ClassConfiguration : IEntityTypeConfiguration<Class>
    {
        public void Configure(EntityTypeBuilder<Class> builder)
        {
            builder.HasKey(c => c.Id);

            builder.Property(c => c.Id)
                .HasMaxLength(50);

            builder.Property(c => c.Name)
                .HasMaxLength(50);

            builder.Property(c => c.HitDie)
                .HasMaxLength(10);

            builder.Property(c => c.Edition)
                .HasMaxLength(4);

            builder.Property(c => c.Source)
                .HasMaxLength(20);

            // Plain Postgres arrays (integer[] and text[]); nothing queries inside them
            builder.Property(c => c.AsiLevels);
            builder.Property(c => c.SavingThrowAbilityIds);

            builder.Property(c => c.ToolChoices)
                .HasJsonConversion();

            builder.Property(c => c.AlwaysPreparedSpells)
                .HasJsonConversion();

            builder.Property(c => c.LanguageGrants)
                .HasJsonConversion();

            builder.Property(c => c.ExpertiseGrants)
                .HasJsonConversion();

            builder.Property(c => c.SkillGrants)
                .HasJsonConversion();

            builder.OwnsOne(c => c.UnarmoredArmorClass).ToJson();

            builder.HasIndex(c => c.Edition);

            builder.HasMany(c => c.ClassProficiencies)
                   .WithOne(cp => cp.Class)
                   .HasForeignKey(cp => cp.ClassId);

            builder.HasOne(c => c.ProficiencyChoice)
                   .WithOne(pc => pc.Class)
                   .HasForeignKey<ProficiencyChoice>(pc => pc.ClassId);
        }
    }
}
