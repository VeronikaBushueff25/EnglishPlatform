using System.Text.Json;
using System.Text.Json.Serialization;
using EnglishPlatform.BuildingBlocks.Results;
using EnglishPlatform.Pets.Domain;
using Microsoft.EntityFrameworkCore;

namespace EnglishPlatform.Pets.Application;

/// <summary>Окрасы одного вида.</summary>
public sealed record PetSpeciesPalettesDto(PetSpecies Species, IReadOnlyList<PetPaletteDef> Palettes);

/// <summary>Каталог питомцев для клиента и админки.</summary>
public sealed record PetCatalogDto(
    IReadOnlyList<PetSpeciesPalettesDto> Species,
    IReadOnlyList<PetAccessoryDef> Accessories,
    IReadOnlyList<PetDecorDef> Decor,
    DateTimeOffset? UpdatedAt = null);

public sealed record PetCountDto(string Key, int Count);

public sealed record PetSpeciesStatsDto(string Species, int Count, IReadOnlyList<PetCountDto> Palettes);

/// <summary>Сводка по питомцам для админки.</summary>
public sealed record PetStatsDto(
    int Total,
    int StudiedThisWeek,
    int Away,
    double AverageLevel,
    int MaxLevel,
    IReadOnlyList<PetSpeciesStatsDto> Species,
    IReadOnlyList<PetCountDto> Levels,
    IReadOnlyList<PetCountDto> Wearing,
    IReadOnlyList<PetCountDto> AccessoriesUnlocked,
    IReadOnlyList<PetCountDto> DecorUnlocked);

public static class PetCatalogErrors
{
    public static Error Invalid(IReadOnlyList<string> problems) =>
        Error.Validation("pet_catalog.invalid", string.Join("; ", problems.Take(5)));
}

/// <summary>Последний прочитанный каталог — общий на приложение, обновляется при сохранении из админки.</summary>
public sealed class PetCatalogCache
{
    private volatile PetCatalog? _catalog;
    private DateTimeOffset? _updatedAt;

    public PetCatalog? Catalog => _catalog;

    public DateTimeOffset? UpdatedAt => _updatedAt;

    public void Set(PetCatalog catalog, DateTimeOffset? updatedAt)
    {
        _updatedAt = updatedAt;
        _catalog = catalog;
    }

    public void Reset() => _catalog = null;
}

/// <summary>Каталог питомцев: встроенный, с правками администратора поверх (хранятся одной записью JSON).</summary>
public sealed class PetCatalogs(IPetsDb db, PetCatalogCache cache, TimeProvider time)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public async Task<PetCatalog> GetAsync(CancellationToken cancellationToken)
    {
        if (cache.Catalog is { } cached)
        {
            return cached;
        }

        PetCatalogRecord? record = await db.Catalog.AsNoTracking().SingleOrDefaultAsync(c => c.Id == PetCatalogRecord.SingleId, cancellationToken);
        PetCatalog catalog = PetCatalog.Merge(record is null ? null : FromStored(Deserialize(record.Json)));
        cache.Set(catalog, record?.UpdatedAt);
        return catalog;
    }

    public async Task<PetCatalogDto> GetDtoAsync(CancellationToken cancellationToken) =>
        ToDto(await GetAsync(cancellationToken), cache.UpdatedAt);

    public async Task<Result<PetCatalogDto>> SaveAsync(PetCatalogDto dto, CancellationToken cancellationToken)
    {
        PetCatalog incoming = FromDto(dto);
        IReadOnlyList<string> problems = incoming.Problems();
        if (problems.Count > 0)
        {
            return PetCatalogErrors.Invalid(problems);
        }

        PetCatalog merged = PetCatalog.Merge(incoming);
        DateTimeOffset now = time.GetUtcNow();
        string json = JsonSerializer.Serialize(ToDto(merged, null), Json);
        PetCatalogRecord? record = await db.Catalog.SingleOrDefaultAsync(c => c.Id == PetCatalogRecord.SingleId, cancellationToken);
        if (record is null)
        {
            db.Catalog.Add(new PetCatalogRecord { Id = PetCatalogRecord.SingleId, Json = json, UpdatedAt = now });
        }
        else
        {
            record.Json = json;
            record.UpdatedAt = now;
        }

        await db.SaveChangesAsync(cancellationToken);
        cache.Set(merged, now);
        return ToDto(merged, now);
    }

    /// <summary>Вернуть всё как было в коде: правки администратора удаляются.</summary>
    public async Task<PetCatalogDto> ResetAsync(CancellationToken cancellationToken)
    {
        await db.Catalog.Where(c => c.Id == PetCatalogRecord.SingleId).ExecuteDeleteAsync(cancellationToken);
        cache.Set(PetCatalog.Default, null);
        return ToDto(PetCatalog.Default, null);
    }

    public static PetCatalogDto ToDto(PetCatalog catalog, DateTimeOffset? updatedAt) => new(
        catalog.Palettes.Select(p => new PetSpeciesPalettesDto(p.Key, p.Value)).ToList(),
        catalog.Accessories,
        catalog.Decor,
        updatedAt);

    public static PetCatalog FromDto(PetCatalogDto dto) => new(
        dto.Species.GroupBy(s => s.Species).ToDictionary(g => g.Key, g => (IReadOnlyList<PetPaletteDef>)g.SelectMany(s => s.Palettes).Select(Clean).ToList()),
        dto.Accessories.Select(a => a with { Label = a.Label.Trim() }).ToList(),
        dto.Decor.Select(d => d with { Label = d.Label.Trim() }).ToList());

    private static PetPaletteDef Clean(PetPaletteDef p) => p with
    {
        Key = p.Key.Trim().ToLowerInvariant(),
        Label = p.Label.Trim(),
        Colors = p.Colors.ToDictionary(c => c.Key, c => c.Value.Trim()),
    };

    private static PetCatalogDto? Deserialize(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<PetCatalogDto>(json, Json);
        }
        catch (JsonException)
        {
            return null; // испорченная запись — работаем на встроенном каталоге
        }
    }

    private static PetCatalog? FromStored(PetCatalogDto? dto) => dto is null ? null : FromDto(dto);
}

/// <summary>Сводка по питомцам для админки.</summary>
public sealed class PetStats(IPetsDb db, PetCatalogs catalogs, TimeProvider time)
{
    public async Task<PetStatsDto> GetAsync(CancellationToken cancellationToken)
    {
        PetCatalog catalog = await catalogs.GetAsync(cancellationToken);
        List<Pet> pets = await db.Pets.AsNoTracking().ToListAsync(cancellationToken);
        DateTimeOffset now = time.GetUtcNow();
        var levels = pets.Select(p => p.Level).ToList();

        static List<PetCountDto> Count(IEnumerable<string> keys) =>
            keys.GroupBy(k => k).Select(g => new PetCountDto(g.Key, g.Count())).OrderByDescending(c => c.Count).ThenBy(c => c.Key).ToList();

        return new PetStatsDto(
            pets.Count,
            pets.Count(p => p.DaysSinceStudy(now) < 7),
            pets.Count(p => p.MoodAt(now) == PetMood.Away),
            levels.Count == 0 ? 0 : Math.Round(levels.Average(), 1),
            levels.Count == 0 ? 0 : levels.Max(),
            catalog.Palettes.Keys
                .Select(s => new PetSpeciesStatsDto(s.ToString(), pets.Count(p => p.Species == s), Count(pets.Where(p => p.Species == s).Select(p => p.Palette))))
                .ToList(),
            levels.GroupBy(l => l).OrderBy(g => g.Key).Select(g => new PetCountDto(g.Key.ToString(System.Globalization.CultureInfo.InvariantCulture), g.Count())).ToList(),
            Count(pets.Where(p => p.Accessory is not null).Select(p => p.Accessory!)),
            catalog.Accessories.Select(a => new PetCountDto(a.Key, levels.Count(l => l >= a.Level))).ToList(),
            catalog.Decor.Select(d => new PetCountDto(d.Key, pets.Count(p => p.CounterValue(d.Counter) >= d.Target))).ToList());
    }
}
