using System.ComponentModel.DataAnnotations;
using EnglishPlatform.BuildingBlocks.Paging;
using EnglishPlatform.BuildingBlocks.Results;
using EnglishPlatform.BuildingBlocks.Security;
using EnglishPlatform.Vocabulary.Application.Dictionary;
using EnglishPlatform.Vocabulary.Application.Plus;
using EnglishPlatform.Vocabulary.Application.Subtitles;
using EnglishPlatform.Vocabulary.Domain;
using Microsoft.EntityFrameworkCore;

namespace EnglishPlatform.Vocabulary.Application.Reading;

/// <summary><c>ReadAt</c> — когда пользователь отметил текст прочитанным (null — ещё не читал).</summary>
public sealed record ReadingTextSummaryDto(Guid Id, string Title, CefrLevel Level, string? Topic, int WordCount, string Preview, bool IsPublished, DateTimeOffset? ReadAt = null);

/// <summary><c>Own</c> — свой текст пользователя (можно изменить и удалить).</summary>
public sealed record ReadingTextDto(Guid Id, string Title, CefrLevel Level, string? Topic, string Body, int WordCount, bool IsPublished, DateTimeOffset UpdatedAt, DateTimeOffset? ReadAt = null, bool Own = false);

/// <summary>Отметка «прочитано»: <c>FirstTime</c> — отмечен только что (питомец благодарит один раз).</summary>
public sealed record ReadingTextReadDto(DateTimeOffset ReadAt, bool FirstTime);

public sealed record SaveReadingTextRequest(
    [property: Required, MaxLength(ReadingText.MaxTitleLength)] string Title,
    CefrLevel Level,
    [property: MaxLength(ReadingText.MaxTopicLength)] string? Topic,
    [property: Required, MaxLength(ReadingText.MaxBodyLength)] string Body,
    bool IsPublished = true);

/// <summary>Свой текст: название и текст; уровень оценивается сам — по словам текста.</summary>
public sealed record SaveOwnTextRequest(
    [property: Required(ErrorMessage = "Придумайте название"), MaxLength(ReadingText.MaxTitleLength, ErrorMessage = "Название не длиннее 160 символов")] string Title,
    [property: Required(ErrorMessage = "Вставьте текст"), MaxLength(ReadingText.MaxBodyLength, ErrorMessage = "Текст не длиннее 20 000 символов")] string Body);

/// <summary>Слово для игр: текст, переводы, транскрипция. Игры не меняют расписание повторений.</summary>
public sealed record PracticeWordDto(Guid Id, string Text, IReadOnlyList<string> Translations, string? Transcription, LexemeType Type);

public static class ReadingErrors
{
    public static readonly Error TextNotFound = Error.NotFound("reading.text_not_found", "Текст не найден");

    public static readonly Error NotEnglish = Error.Validation("reading.not_english", "В тексте не нашлось английских слов");
}

/// <summary>Тексты для чтения и подборки слов для игр.</summary>
public sealed class ReadingService(IVocabularyDb db, ICurrentUser currentUser, TimeProvider time, PlusQuota quota, IWordFrequency frequency, ICefrLevels levels)
{
    public const int MaxPracticeWords = 60;

    /// <summary>Опубликованные тексты; <paramref name="all"/> — вместе со скрытыми (для админки).</summary>
    public async Task<PagedResult<ReadingTextSummaryDto>> ListAsync(CefrLevel? level, bool all, PageRequest page, CancellationToken cancellationToken)
    {
        IQueryable<ReadingText> query = db.ReadingTexts.AsNoTracking().Where(t => t.OwnerId == null);
        if (!all)
        {
            query = query.Where(t => t.IsPublished);
        }

        if (level is { } l)
        {
            query = query.Where(t => t.Level == l);
        }

        long total = await query.LongCountAsync(cancellationToken);
        List<ReadingText> items = await query.OrderBy(t => t.Level).ThenBy(t => t.Title)
            .Skip(page.Skip).Take(page.SafePageSize).ToListAsync(cancellationToken);
        Guid userId = currentUser.UserId;
        List<Guid> ids = items.Select(t => t.Id).ToList();
        Dictionary<Guid, DateTimeOffset> reads = await db.ReadingTextReads.AsNoTracking()
            .Where(r => r.UserId == userId && ids.Contains(r.ReadingTextId))
            .ToDictionaryAsync(r => r.ReadingTextId, r => r.ReadAt, cancellationToken);
        return new PagedResult<ReadingTextSummaryDto>(
            items.Select(t => Summary(t) with { ReadAt = reads.TryGetValue(t.Id, out DateTimeOffset at) ? at : null }).ToList(),
            page.SafePage,
            page.SafePageSize,
            total);
    }

    public async Task<Result<ReadingTextDto>> GetAsync(Guid id, bool allowHidden, CancellationToken cancellationToken)
    {
        // Свой текст виден только хозяину — администратору тоже нет.
        Guid userId = currentUser.UserId;
        ReadingText? text = await db.ReadingTexts.AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == id && ((t.OwnerId == null && (allowHidden || t.IsPublished)) || t.OwnerId == userId), cancellationToken);
        if (text is null)
        {
            return ReadingErrors.TextNotFound;
        }

        DateTimeOffset? readAt = await db.ReadingTextReads.AsNoTracking()
            .Where(r => r.UserId == userId && r.ReadingTextId == id)
            .Select(r => (DateTimeOffset?)r.ReadAt)
            .SingleOrDefaultAsync(cancellationToken);
        return ToDto(text) with { ReadAt = readAt };
    }

    /// <summary>Отметить опубликованный текст прочитанным. Повторная отметка не меняет время первой.</summary>
    public async Task<Result<ReadingTextReadDto>> MarkReadAsync(Guid id, CancellationToken cancellationToken)
    {
        Guid userId = currentUser.UserId;
        if (!await db.ReadingTexts.AnyAsync(t => t.Id == id && ((t.OwnerId == null && t.IsPublished) || t.OwnerId == userId), cancellationToken))
        {
            return ReadingErrors.TextNotFound;
        }

        ReadingTextRead? existing = await db.ReadingTextReads.AsNoTracking()
            .SingleOrDefaultAsync(r => r.UserId == userId && r.ReadingTextId == id, cancellationToken);
        if (existing is not null)
        {
            return new ReadingTextReadDto(existing.ReadAt, FirstTime: false);
        }

        // PostgreSQL хранит время с точностью до микросекунды — отдаём то же, что потом прочитаем из базы.
        DateTimeOffset now = time.GetUtcNow();
        var read = new ReadingTextRead(userId, id, now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond)));
        db.ReadingTextReads.Add(read);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Двойное нажатие: отметку уже сохранил параллельный запрос.
            return new ReadingTextReadDto(read.ReadAt, FirstTime: false);
        }

        return new ReadingTextReadDto(read.ReadAt, FirstTime: true);
    }

    public async Task<ReadingTextDto> CreateAsync(SaveReadingTextRequest request, CancellationToken cancellationToken)
    {
        ReadingText text = ReadingText.Create(ToData(request), time.GetUtcNow());
        db.ReadingTexts.Add(text);
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(text);
    }

    public async Task<Result<ReadingTextDto>> UpdateAsync(Guid id, SaveReadingTextRequest request, CancellationToken cancellationToken)
    {
        ReadingText? text = await db.ReadingTexts.SingleOrDefaultAsync(t => t.Id == id && t.OwnerId == null, cancellationToken);
        if (text is null)
        {
            return ReadingErrors.TextNotFound;
        }

        text.Update(ToData(request), time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(text);
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        ReadingText? text = await db.ReadingTexts.SingleOrDefaultAsync(t => t.Id == id && t.OwnerId == null, cancellationToken);
        if (text is null)
        {
            return ReadingErrors.TextNotFound;
        }

        db.ReadingTexts.Remove(text);
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <summary>Свои тексты пользователя — новые сверху.</summary>
    public async Task<IReadOnlyList<ReadingTextSummaryDto>> ListOwnAsync(CancellationToken cancellationToken)
    {
        Guid userId = currentUser.UserId;
        List<ReadingText> items = await db.ReadingTexts.AsNoTracking()
            .Where(t => t.OwnerId == userId)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(cancellationToken);
        List<Guid> ids = items.Select(t => t.Id).ToList();
        Dictionary<Guid, DateTimeOffset> reads = await db.ReadingTextReads.AsNoTracking()
            .Where(r => r.UserId == userId && ids.Contains(r.ReadingTextId))
            .ToDictionaryAsync(r => r.ReadingTextId, r => r.ReadAt, cancellationToken);
        return items.Select(t => Summary(t) with { ReadAt = reads.TryGetValue(t.Id, out DateTimeOffset at) ? at : null }).ToList();
    }

    /// <summary>Сохранить свой текст. Без Plus — несколько в месяц (удаление лимит не возвращает).</summary>
    public async Task<Result<ReadingTextDto>> CreateOwnAsync(SaveOwnTextRequest request, CancellationToken cancellationToken)
    {
        if (!HasEnglish(request.Body))
        {
            return ReadingErrors.NotEnglish;
        }

        DateTimeOffset now = time.GetUtcNow();
        ReadingText text = ReadingText.Create(OwnData(request), now, currentUser.UserId);
        Result used = await quota.UseAsync(PlusFeature.OwnText, text.Id.ToString("N"), cancellationToken);
        if (!used.IsSuccess)
        {
            return used.Error!;
        }

        db.ReadingTexts.Add(text);
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(text);
    }

    public async Task<Result<ReadingTextDto>> UpdateOwnAsync(Guid id, SaveOwnTextRequest request, CancellationToken cancellationToken)
    {
        if (!HasEnglish(request.Body))
        {
            return ReadingErrors.NotEnglish;
        }

        Guid userId = currentUser.UserId;
        ReadingText? text = await db.ReadingTexts.SingleOrDefaultAsync(t => t.Id == id && t.OwnerId == userId, cancellationToken);
        if (text is null)
        {
            return ReadingErrors.TextNotFound;
        }

        text.Update(OwnData(request), time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(text);
    }

    public async Task<Result> DeleteOwnAsync(Guid id, CancellationToken cancellationToken)
    {
        Guid userId = currentUser.UserId;
        ReadingText? text = await db.ReadingTexts.SingleOrDefaultAsync(t => t.Id == id && t.OwnerId == userId, cancellationToken);
        if (text is null)
        {
            return ReadingErrors.TextNotFound;
        }

        db.ReadingTexts.Remove(text);
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <summary>
    /// Нормализованные тексты всех слов личного словаря — чтобы в тексте подчеркнуть уже знакомые.
    /// </summary>
    public async Task<IReadOnlyList<string>> MyWordTextsAsync(CancellationToken cancellationToken)
    {
        Guid userId = currentUser.UserId;
        return await db.UserWords.AsNoTracking().Where(w => w.UserId == userId).Select(w => w.NormalizedText).Distinct().ToListAsync(cancellationToken);
    }

    /// <summary>Случайные слова личного словаря с переводом — для игр. Пусто, если в словаре меньше <paramref name="minimum"/> слов.</summary>
    public async Task<IReadOnlyList<PracticeWordDto>> PracticeWordsAsync(int count, CancellationToken cancellationToken)
    {
        Guid userId = currentUser.UserId;
        count = Math.Clamp(count, 4, MaxPracticeWords);
        List<UserWord> words = await db.UserWords.AsNoTracking()
            .Where(w => w.UserId == userId && w.Translations.Count > 0)
            .OrderBy(_ => EF.Functions.Random())
            .Take(count)
            .ToListAsync(cancellationToken);
        return words.Select(w => new PracticeWordDto(w.Id, w.Text, w.Translations, w.Transcription, w.Type)).ToList();
    }

    private static ReadingTextData ToData(SaveReadingTextRequest r) => new(r.Title, r.Level, r.Topic, r.Body, r.IsPublished);

    private ReadingTextData OwnData(SaveOwnTextRequest r) =>
        new(r.Title, TextLevel.Estimate(r.Body, frequency, text => levels.Find(text, null)), null, r.Body, IsPublished: false);

    private static bool HasEnglish(string body) => body.Count(char.IsAsciiLetter) >= 2;

    private static ReadingTextSummaryDto Summary(ReadingText t)
    {
        int cut = t.Body.Length > 160 ? t.Body.LastIndexOf(' ', 160) : -1;
        string preview = t.Body.Length > 160 ? t.Body[..(cut > 0 ? cut : 160)] + "…" : t.Body;
        return new ReadingTextSummaryDto(t.Id, t.Title, t.Level, t.Topic, t.WordCount, preview.Replace('\n', ' '), t.IsPublished);
    }

    private static ReadingTextDto ToDto(ReadingText t) => new(t.Id, t.Title, t.Level, t.Topic, t.Body, t.WordCount, t.IsPublished, t.UpdatedAt, Own: t.OwnerId != null);
}
