using EnglishPlatform.Identity.Domain;
using EnglishPlatform.Identity.Infrastructure.Email;
using Shouldly;

namespace EnglishPlatform.Identity.Tests;

public sealed class MailTemplateTests
{
    [Fact]
    public void Body_supports_paragraphs_bold_links_and_lists()
    {
        string html = MailTemplate.BodyHtml("Привет!\nКак дела?\n\n**Новое:** игра [«Найди ошибку»](https://owlish.ru/practice)\n\n- раз\n- два");
        html.ShouldContain("Привет!<br>Как дела?");
        html.ShouldContain("<b>Новое:</b>");
        html.ShouldContain("href=\"https://owlish.ru/practice\"");
        html.ShouldContain("«Найди ошибку»</a>");
        html.ShouldContain("<li style=\"margin:0 0 6px\">раз</li>");
    }

    [Fact]
    public void Html_in_the_text_is_escaped_and_bad_links_are_not_linked()
    {
        string html = MailTemplate.BodyHtml("<script>alert(1)</script> [тык](javascript:alert(1)) https://owlish.ru/a?b=1&c=2.");
        html.ShouldNotContain("<script>");
        html.ShouldContain("&lt;script&gt;");
        html.ShouldNotContain("href=\"javascript");
        html.ShouldContain("href=\"https://owlish.ru/a?b=1&amp;c=2\"");
    }

    [Fact]
    public void Letter_has_title_button_note_text_version_and_unsubscribe()
    {
        var content = new MailContent("Тема", "Заголовок письма", "Текст с [ссылкой](https://owlish.ru)", "Открыть Owlish", "https://owlish.ru", "P.S. мелко");
        (string html, string text) = MailTemplate.Render(content, "https://owlish.ru", "https://owlish.ru/api/v1/mail/unsubscribe?u=1&t=2");
        html.ShouldContain("Заголовок письма");
        html.ShouldContain(">Открыть Owlish</a>");
        html.ShouldContain("P.S. мелко");
        html.ShouldContain("Отписаться от рассылок");
        text.ShouldContain("Текст с ссылкой (https://owlish.ru)");
        text.ShouldContain("Открыть Owlish: https://owlish.ru");
        text.ShouldContain("Отписаться от рассылок: https://owlish.ru/api/v1/mail/unsubscribe");
    }
}
