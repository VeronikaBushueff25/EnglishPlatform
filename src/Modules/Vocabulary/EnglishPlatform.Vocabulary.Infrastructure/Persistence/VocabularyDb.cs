using EnglishPlatform.BuildingBlocks.Infrastructure.Persistence;
using EnglishPlatform.Vocabulary.Application;
using EnglishPlatform.Vocabulary.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EnglishPlatform.Vocabulary.Infrastructure.Persistence;

public sealed class VocabularyDb(DbContextOptions<VocabularyDb> options, IWordFrequency? frequency = null) : ModuleDbContext(options), IVocabularyDb
{
    public const string SchemaName = "vocabulary";

    public override string Schema => SchemaName;

    public DbSet<Lexeme> Lexemes => Set<Lexeme>();

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<UserWord> UserWords => Set<UserWord>();

    public DbSet<DictionaryCacheEntry> DictionaryCache => Set<DictionaryCacheEntry>();

    public DbSet<ReadingText> ReadingTexts => Set<ReadingText>();

    public DbSet<ReadingTextRead> ReadingTextReads => Set<ReadingTextRead>();

    public DbSet<PlusUsage> PlusUsages => Set<PlusUsage>();

    /// <summary>Перед сохранением считаем частотность новых слов и слов, у которых поменялся текст.</summary>
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        if (frequency is not null)
        {
            foreach (var entry in ChangeTracker.Entries<Lexeme>())
            {
                bool changed = entry.State == EntityState.Added
                    || (entry.State == EntityState.Modified && entry.Property(l => l.NormalizedText).IsModified)
                    || (entry.State != EntityState.Deleted && entry.Entity.Frequency == 0);
                if (changed)
                {
                    entry.Entity.SetFrequency(WordFrequencies.Of(frequency, entry.Entity.NormalizedText));
                }
            }
        }

        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }
}

internal sealed class ReadingTextConfiguration : IEntityTypeConfiguration<ReadingText>
{
    public void Configure(EntityTypeBuilder<ReadingText> text)
    {
        text.ToTable("reading_texts");
        text.HasKey(t => t.Id);
        text.Property(t => t.Id).ValueGeneratedNever();
        text.Property(t => t.Title).HasMaxLength(ReadingText.MaxTitleLength);
        text.Property(t => t.Topic).HasMaxLength(ReadingText.MaxTopicLength);
        text.Property(t => t.Level).HasConversion<string>().HasMaxLength(2);
        text.HasIndex(t => new { t.IsPublished, t.Level });
        text.HasIndex(t => new { t.OwnerId, t.CreatedAt });
    }
}

internal sealed class PlusUsageConfiguration : IEntityTypeConfiguration<PlusUsage>
{
    public void Configure(EntityTypeBuilder<PlusUsage> usage)
    {
        usage.ToTable("plus_usages");
        usage.HasKey(u => new { u.UserId, u.Feature, u.Key });
        usage.Property(u => u.Feature).HasConversion<string>().HasMaxLength(16);
        usage.Property(u => u.Key).HasMaxLength(PlusUsage.MaxKeyLength);
        usage.HasIndex(u => new { u.UserId, u.UsedAt });
    }
}

internal sealed class ReadingTextReadConfiguration : IEntityTypeConfiguration<ReadingTextRead>
{
    public void Configure(EntityTypeBuilder<ReadingTextRead> read)
    {
        read.ToTable("reading_text_reads");
        read.HasKey(r => new { r.UserId, r.ReadingTextId });
        read.HasOne<ReadingText>().WithMany().HasForeignKey(r => r.ReadingTextId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class DictionaryCacheConfiguration : IEntityTypeConfiguration<DictionaryCacheEntry>
{
    public void Configure(EntityTypeBuilder<DictionaryCacheEntry> entry)
    {
        entry.ToTable("dictionary_cache");
        entry.HasKey(e => e.Id);
        entry.Property(e => e.Id).HasColumnName("word").HasMaxLength(DictionaryCacheEntry.MaxKeyLength);
        entry.Property(e => e.Payload);
    }
}

internal sealed class LexemeConfiguration : IEntityTypeConfiguration<Lexeme>
{
    public void Configure(EntityTypeBuilder<Lexeme> lexeme)
    {
        lexeme.ToTable("lexemes");
        lexeme.HasKey(l => l.Id);
        lexeme.Property(l => l.Id).ValueGeneratedNever();
        lexeme.Property(l => l.Text).HasMaxLength(Lexeme.MaxTextLength);
        lexeme.Property(l => l.NormalizedText).HasMaxLength(Lexeme.MaxTextLength);
        lexeme.Property(l => l.SearchText);
        lexeme.Property(l => l.Type).HasConversion<string>().HasMaxLength(16);
        lexeme.Property(l => l.PartOfSpeech).HasConversion<string>().HasMaxLength(16);
        lexeme.Property(l => l.Level).HasConversion<string>().HasMaxLength(2);
        lexeme.Property(l => l.Transcription).HasMaxLength(Lexeme.MaxTranscriptionLength);
        lexeme.Property(l => l.AudioUrl).HasMaxLength(Lexeme.MaxAudioUrlLength);
        lexeme.PrimitiveCollection(l => l.CategoryIds);

        // Переводы и примеры читаются и пишутся только вместе со словом — храним их в jsonb.
        lexeme.OwnsMany(l => l.Translations, t => t.ToJson());
        lexeme.OwnsMany(l => l.Examples, e => e.ToJson());
        lexeme.OwnsMany(l => l.Senses, s =>
        {
            s.ToJson();
            s.Property(x => x.PartOfSpeech).HasConversion<string>();
            s.OwnsOne(x => x.Example);
        });

        // Одно и то же слово может быть разными частями речи (run — глагол и существительное), но не дважды одной.
        // Одно слово — одна запись: разные части речи — это переводы одной записи, а не повторы.
        lexeme.HasIndex(l => l.NormalizedText).IsUnique();
        lexeme.HasIndex(l => l.CategoryIds).HasMethod("gin");
        lexeme.HasIndex(l => l.Level);
        lexeme.Property(l => l.Source).HasConversion<string>().HasMaxLength(16).HasDefaultValue(LexemeSource.Manual).HasSentinel((LexemeSource)(-1));
        lexeme.HasIndex(l => l.NeedsReview).HasFilter("needs_review");
        lexeme.HasIndex(l => l.Frequency);
    }
}

internal sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> category)
    {
        category.ToTable("categories");
        category.HasKey(c => c.Id);
        category.Property(c => c.Id).ValueGeneratedNever();
        category.Property(c => c.Name).HasMaxLength(Category.MaxNameLength);
        category.Property(c => c.Slug).HasMaxLength(Category.MaxSlugLength);
        category.Property(c => c.Description).HasMaxLength(Category.MaxDescriptionLength);
        category.HasIndex(c => c.Slug).IsUnique();
    }
}

internal sealed class UserWordConfiguration : IEntityTypeConfiguration<UserWord>
{
    public void Configure(EntityTypeBuilder<UserWord> word)
    {
        word.ToTable("user_words");
        word.HasKey(w => w.Id);
        word.Property(w => w.Id).ValueGeneratedNever();
        word.Property(w => w.Text).HasMaxLength(Lexeme.MaxTextLength);
        word.Property(w => w.NormalizedText).HasMaxLength(Lexeme.MaxTextLength);
        word.Property(w => w.Type).HasConversion<string>().HasMaxLength(16);
        word.Property(w => w.Transcription).HasMaxLength(Lexeme.MaxTranscriptionLength);
        word.Property(w => w.Level).HasConversion<string>().HasMaxLength(2);
        word.Property(w => w.PartOfSpeech).HasConversion<string>().HasMaxLength(16);
        word.Property(w => w.Example).HasMaxLength(Lexeme.MaxExampleLength);
        word.Property(w => w.ExampleTranslation).HasMaxLength(Lexeme.MaxExampleLength);
        word.Property(w => w.Note).HasMaxLength(UserWord.MaxNoteLength);
        word.PrimitiveCollection(w => w.Translations);

        // Слово общей базы — не больше одного раза в словаре (или по разу на значение); свои слова — без повторов по тексту.
        word.HasIndex(w => new { w.UserId, w.LexemeId, w.Sense }).IsUnique().AreNullsDistinct(false).HasFilter("lexeme_id IS NOT NULL");
        word.HasIndex(w => new { w.UserId, w.NormalizedText }).IsUnique().HasFilter("lexeme_id IS NULL");
        word.HasIndex(w => new { w.UserId, w.AddedAt });
        word.HasIndex(w => w.LexemeId);
    }
}
