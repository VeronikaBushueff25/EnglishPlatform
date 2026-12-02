using System.IO.Compression;
using System.Security;
using System.Text;
using EnglishPlatform.BuildingBlocks.Security;
using EnglishPlatform.SpacedRepetition.Contracts;
using EnglishPlatform.Vocabulary.Application.Import;
using EnglishPlatform.Vocabulary.Domain;
using Microsoft.EntityFrameworkCore;

namespace EnglishPlatform.Vocabulary.Application.Export;

/// <summary>Готовый файл для скачивания.</summary>
public sealed record ExportFile(byte[] Content, string ContentType, string FileName);

/// <summary>
/// Выгрузка личного словаря. <c>csv</c> — тот же формат, что принимает импорт (английские заголовки, «;», UTF-8 с BOM):
/// файл можно загрузить обратно в Owlish на другом аккаунте или после правки. <c>xlsx</c> — таблица Excel для просмотра:
/// русские заголовки и значения, этап слова, дата добавления.
/// </summary>
public sealed class WordExport(IVocabularyDb db, IReviewStats reviews, ICurrentUser currentUser, TimeProvider time)
{
    public const string Csv = "csv";
    public const string Xlsx = "xlsx";

    private static readonly string[] CsvHeader =
    [
        CsvTable.Columns.Text, CsvTable.Columns.Translation, CsvTable.Columns.Level, CsvTable.Columns.Type, CsvTable.Columns.PartOfSpeech,
        CsvTable.Columns.Transcription, CsvTable.Columns.Example, CsvTable.Columns.ExampleTranslation, CsvTable.Columns.Note,
    ];

    private static readonly Dictionary<LexemeType, string> TypeLabels = new()
    {
        [LexemeType.Word] = "слово",
        [LexemeType.Phrase] = "выражение",
        [LexemeType.Idiom] = "идиома",
        [LexemeType.PhrasalVerb] = "фразовый глагол",
    };

    private static readonly Dictionary<PartOfSpeech, string> PartLabels = new()
    {
        [PartOfSpeech.Noun] = "существительное",
        [PartOfSpeech.Verb] = "глагол",
        [PartOfSpeech.Adjective] = "прилагательное",
        [PartOfSpeech.Adverb] = "наречие",
        [PartOfSpeech.Pronoun] = "местоимение",
        [PartOfSpeech.Preposition] = "предлог",
        [PartOfSpeech.Conjunction] = "союз",
        [PartOfSpeech.Determiner] = "определитель",
        [PartOfSpeech.Interjection] = "междометие",
        [PartOfSpeech.Numeral] = "числительное",
    };

    private static readonly Dictionary<string, string> StageLabels = new()
    {
        ["New"] = "ещё не начато",
        ["Learning"] = "учу",
        ["Passive"] = "узнаю",
        ["Active"] = "использую",
    };

    public async Task<ExportFile> ExportAsync(string? format, double activeStabilityDays, CancellationToken cancellationToken)
    {
        Guid userId = currentUser.UserId;
        List<UserWord> words = await db.UserWords.AsNoTracking()
            .Where(w => w.UserId == userId)
            .OrderBy(w => w.AddedAt)
            .ToListAsync(cancellationToken);
        string date = time.GetUtcNow().ToString("yyyy-MM-dd");

        if (format?.ToLowerInvariant() == Xlsx)
        {
            Dictionary<Guid, string> stages = (await reviews.GetWordProgressAsync(userId, activeStabilityDays, cancellationToken))
                .ToDictionary(p => p.UserWordId, p => p.Stage);
            return new ExportFile(
                Workbook(words, stages),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"owlish-words-{date}.xlsx");
        }

        return new ExportFile(CsvFile(words), "text/csv; charset=utf-8", $"owlish-words-{date}.csv");
    }

    /// <summary>Значение типа так, как его понимает импорт: phrasal verb — с пробелом, остальное — имя в нижнем регистре.</summary>
    public static string TypeForImport(LexemeType type) => type == LexemeType.PhrasalVerb ? "phrasal verb" : type.ToString().ToLowerInvariant();

    public static byte[] CsvFile(IEnumerable<UserWord> words)
    {
        var sb = new StringBuilder();
        sb.Append(string.Join(';', CsvHeader)).Append("\r\n");
        foreach (UserWord w in words)
        {
            string?[] cells =
            [
                w.Text,
                string.Join(" | ", w.Translations),
                w.Level?.ToString(),
                TypeForImport(w.Type),
                w.PartOfSpeech?.ToString().ToLowerInvariant(),
                w.Transcription,
                w.Example,
                w.ExampleTranslation,
                w.Note,
            ];
            sb.Append(string.Join(';', cells.Select(CsvCell))).Append("\r\n");
        }

        // BOM — чтобы Excel открыл кириллицу правильно; импорт его пропускает.
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(sb.ToString())];
    }

    private static string CsvCell(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value.IndexOfAny([';', '"', '\n', '\r']) >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
    }

    /// <summary>
    /// Минимальная книга Excel (OOXML): один лист, жирная закреплённая шапка, автофильтр, ширина колонок.
    /// Строки — inline-строки, без общей таблицы строк: так проще и для нескольких тысяч слов достаточно.
    /// </summary>
    public static byte[] Workbook(IReadOnlyList<UserWord> words, IReadOnlyDictionary<Guid, string> stages)
    {
        string[] header = ["Слово", "Транскрипция", "Перевод", "Уровень", "Тип", "Часть речи", "Этап", "Пример", "Перевод примера", "Заметка", "Добавлено"];
        int[] widths = [24, 18, 36, 9, 16, 16, 14, 44, 44, 30, 12];

        var rows = new StringBuilder();
        rows.Append(Row(1, header, bold: true));
        int r = 2;
        foreach (UserWord w in words)
        {
            rows.Append(Row(r++,
            [
                w.Text,
                w.Transcription,
                string.Join(", ", w.Translations),
                w.Level?.ToString(),
                TypeLabels.GetValueOrDefault(w.Type),
                w.PartOfSpeech is { } pos ? PartLabels.GetValueOrDefault(pos) : null,
                StageLabels.GetValueOrDefault(stages.GetValueOrDefault(w.Id, "New")),
                w.Example,
                w.ExampleTranslation,
                w.Note,
                w.AddedAt.ToString("dd.MM.yyyy"),
            ], bold: false));
        }

        string lastColumn = Column(header.Length - 1);
        string cols = string.Concat(widths.Select((width, i) => $"<col min=\"{i + 1}\" max=\"{i + 1}\" width=\"{width}\" customWidth=\"1\"/>"));
        string sheet =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
            "<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews>" +
            $"<cols>{cols}</cols><sheetData>{rows}</sheetData>" +
            $"<autoFilter ref=\"A1:{lastColumn}{Math.Max(1, words.Count + 1)}\"/></worksheet>";

        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            Add(zip, "[Content_Types].xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
                "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
                "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>" +
                "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>" +
                "</Types>");
            Add(zip, "_rels/.rels",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
                "</Relationships>");
            Add(zip, "xl/workbook.xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">" +
                "<sheets><sheet name=\"Мои слова\" sheetId=\"1\" r:id=\"rId1\"/></sheets>" +
                $"<definedNames><definedName name=\"_xlnm._FilterDatabase\" localSheetId=\"0\" hidden=\"1\">'Мои слова'!$A$1:${lastColumn}${Math.Max(1, words.Count + 1)}</definedName></definedNames>" +
                "</workbook>");
            Add(zip, "xl/_rels/workbook.xml.rels",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>" +
                "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>" +
                "</Relationships>");
            // Стиль 0 — обычный (с переносом строк), 1 — жирная шапка с заливкой.
            Add(zip, "xl/styles.xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
                "<fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts>" +
                "<fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill>" +
                "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFEDE9FE\"/><bgColor indexed=\"64\"/></patternFill></fill></fills>" +
                "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders>" +
                "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
                "<cellXfs count=\"2\">" +
                "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyAlignment=\"1\"><alignment vertical=\"top\" wrapText=\"1\"/></xf>" +
                "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"0\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\"/>" +
                "</cellXfs>" +
                "<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles>" +
                "</styleSheet>");
            Add(zip, "xl/worksheets/sheet1.xml", sheet);
        }

        return stream.ToArray();
    }

    private static string Row(int index, IReadOnlyList<string?> values, bool bold)
    {
        var sb = new StringBuilder($"<row r=\"{index}\">");
        for (int i = 0; i < values.Count; i++)
        {
            if (string.IsNullOrEmpty(values[i]))
            {
                continue;
            }

            sb.Append($"<c r=\"{Column(i)}{index}\" t=\"inlineStr\" s=\"{(bold ? 1 : 0)}\"><is><t xml:space=\"preserve\">{SecurityElement.Escape(Clean(values[i]!))}</t></is></c>");
        }

        return sb.Append("</row>").ToString();
    }

    /// <summary>Управляющие символы недопустимы в XML — убираем (переводы строк оставляем).</summary>
    private static string Clean(string value) => new(value.Where(ch => ch is '\n' or '\t' || !char.IsControl(ch)).ToArray());

    private static string Column(int index)
    {
        string name = string.Empty;
        for (int n = index + 1; n > 0; n = (n - 1) / 26)
        {
            name = (char)('A' + ((n - 1) % 26)) + name;
        }

        return name;
    }

    private static void Add(ZipArchive zip, string path, string content)
    {
        ZipArchiveEntry entry = zip.CreateEntry(path, CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(content);
    }
}
