using System.Text;
using System.Text.RegularExpressions;
using EnglishPlatform.Identity.Domain;

namespace EnglishPlatform.Identity.Infrastructure.Email;

/// <summary>
/// Оформление писем Owlish. Вёрстка «как для почтовиков»: таблицы и инлайн-стили, ширина до 560 px, без внешних картинок,
/// поэтому одинаково выглядит в Mail.ru, Яндексе, Gmail и Outlook.
/// </summary>
public static partial class MailTemplate
{
    private const string Brand = "#4f46e5";

    /// <summary>Каркас письма: шапка с совой, карточка с заголовком и содержимым, подвал (ссылка на сайт, отписка).</summary>
    public static string Wrap(string title, string bodyHtml, string siteUrl, string? unsubscribeUrl = null, string? preheader = null)
    {
        string unsubscribe = unsubscribeUrl is null
            ? "Письмо отправлено автоматически, отвечать на него не нужно."
            : $"""Вы получили это письмо, потому что учитесь в Owlish. <a href="{Attr(unsubscribeUrl)}" style="color:#9ca3af;text-decoration:underline">Отписаться от рассылок</a>""";
        return $"""
            <!doctype html>
            <html lang="ru">
            <head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>{Html(title)}</title></head>
            <body style="margin:0;padding:0;background:#f4f3fb;font-family:Arial,Helvetica,sans-serif;color:#111827">
              <div style="display:none;max-height:0;overflow:hidden;opacity:0">{Html(preheader ?? string.Empty)}</div>
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#f4f3fb">
                <tr><td align="center" style="padding:24px 12px">
                  <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:560px">
                    <tr><td style="padding:0 4px 16px;font-size:20px;font-weight:700;color:{Brand}">🦉 Owlish</td></tr>
                    <tr><td style="background:#ffffff;border-radius:20px;padding:32px 28px;border-top:6px solid {Brand}">
                      <h1 style="margin:0 0 18px;font-size:24px;line-height:1.3;color:#111827">{Html(title)}</h1>
                      {bodyHtml}
                    </td></tr>
                    <tr><td style="padding:18px 8px 0;font-size:12px;line-height:1.6;color:#9ca3af;text-align:center">
                      {unsubscribe}<br>
                      <a href="{Attr(siteUrl)}" style="color:#9ca3af">{Html(siteUrl)}</a>
                    </td></tr>
                  </table>
                </td></tr>
              </table>
            </body>
            </html>
            """;
    }

    /// <summary>Письмо рассылки: HTML и простой текст из содержимого конструктора.</summary>
    public static (string Html, string Text) Render(MailContent content, string siteUrl, string? unsubscribeUrl)
    {
        var body = new StringBuilder(BodyHtml(content.Body));
        if (!string.IsNullOrWhiteSpace(content.ButtonText) && IsLink(content.ButtonUrl))
        {
            body.Append($"""
                <table role="presentation" cellpadding="0" cellspacing="0" style="margin:24px 0 8px"><tr>
                  <td style="background:{Brand};border-radius:12px">
                    <a href="{Attr(content.ButtonUrl!)}" style="display:inline-block;padding:14px 26px;font-size:16px;font-weight:700;color:#ffffff;text-decoration:none">{Html(content.ButtonText!)}</a>
                  </td>
                </tr></table>
                """);
        }

        if (!string.IsNullOrWhiteSpace(content.Note))
        {
            body.Append($"""<p style="margin:24px 0 0;padding-top:16px;border-top:1px solid #eeeef5;font-size:13px;line-height:1.6;color:#6b7280">{Inline(content.Note!)}</p>""");
        }

        string preheader = PlainBody(content.Body).Replace('\n', ' ');
        string html = Wrap(content.Title, body.ToString(), siteUrl, unsubscribeUrl, preheader.Length > 120 ? preheader[..120] + "…" : preheader);

        var text = new StringBuilder($"{content.Title}\n\n{PlainBody(content.Body)}\n");
        if (!string.IsNullOrWhiteSpace(content.ButtonText) && IsLink(content.ButtonUrl))
        {
            text.Append($"\n{content.ButtonText}: {content.ButtonUrl}\n");
        }

        if (!string.IsNullOrWhiteSpace(content.Note))
        {
            text.Append($"\n{PlainBody(content.Note!)}\n");
        }

        text.Append($"\n— Owlish, {siteUrl}");
        if (unsubscribeUrl is not null)
        {
            text.Append($"\nОтписаться от рассылок: {unsubscribeUrl}");
        }

        return (html, text.ToString());
    }

    /// <summary>Текст конструктора → HTML: абзацы через пустую строку, переносы строк, список из строк «- », **жирный**, ссылки.</summary>
    public static string BodyHtml(string body)
    {
        var html = new StringBuilder();
        foreach (string block in Paragraphs(body))
        {
            string[] lines = block.Split('\n');
            if (lines.All(l => l.TrimStart().StartsWith("- ", StringComparison.Ordinal)))
            {
                html.Append("<ul style=\"margin:0 0 16px;padding-left:22px;font-size:16px;line-height:1.6\">");
                foreach (string line in lines)
                {
                    html.Append($"<li style=\"margin:0 0 6px\">{Inline(line.TrimStart()[2..])}</li>");
                }

                html.Append("</ul>");
            }
            else
            {
                html.Append($"<p style=\"margin:0 0 16px;font-size:16px;line-height:1.6\">{string.Join("<br>", lines.Select(Inline))}</p>");
            }
        }

        return html.ToString();
    }

    /// <summary>Тот же текст без разметки — для текстовой версии письма.</summary>
    public static string PlainBody(string body) =>
        string.Join("\n\n", Paragraphs(body).Select(p => MarkdownLink().Replace(Bold().Replace(p, "$1"), "$1 ($2)")));

    /// <summary>Адрес для кнопки и ссылок: только http(s).</summary>
    public static bool IsLink(string? url) =>
        Uri.TryCreate(url?.Trim(), UriKind.Absolute, out Uri? uri) && uri.Scheme is "http" or "https";

    private static IEnumerable<string> Paragraphs(string body) =>
        Regex.Split(body.Replace("\r\n", "\n").Trim(), @"\n\s*\n").Select(p => p.Trim('\n')).Where(p => p.Trim().Length > 0);

    /// <summary>Строка: экранируем, затем **жирный**, [текст](url) и голые https-ссылки.</summary>
    private static string Inline(string line)
    {
        // Ссылки вида [текст](url) — сначала вынимаем, чтобы адрес не испортило экранирование и автоссылки.
        var links = new List<string>();
        string marked = MarkdownLink().Replace(line, m =>
        {
            if (!IsLink(m.Groups[2].Value))
            {
                return m.Value;
            }

            links.Add($"""<a href="{Attr(m.Groups[2].Value)}" style="color:{Brand};text-decoration:underline">{Html(m.Groups[1].Value)}</a>""");
            return $"\u0001{links.Count - 1}\u0002";
        });

        string html = Html(marked);
        html = Bold().Replace(html, "<b>$1</b>");
        html = BareUrl().Replace(html, m => $"""<a href="{m.Value}" style="color:{Brand};text-decoration:underline">{m.Value}</a>""");
        return LinkSlot().Replace(html, m => links[int.Parse(m.Groups[1].Value)]);
    }

    /// <summary>Только то, что ломает HTML: «ёлочки», эмодзи и кириллица остаются как есть.</summary>
    private static string Html(string s) =>
        s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

    private static string Attr(string s) => Html(s.Trim());

    [GeneratedRegex(@"\*\*(.+?)\*\*")]
    private static partial Regex Bold();

    [GeneratedRegex(@"\[([^\]]+)\]\(([^)\s]+)\)")]
    private static partial Regex MarkdownLink();

    [GeneratedRegex(@"(?<![""=/\w])https?://[^\s<]+[^\s<.,;:!?)]")]
    private static partial Regex BareUrl();

    [GeneratedRegex("\u0001(\\d+)\u0002")]
    private static partial Regex LinkSlot();
}
