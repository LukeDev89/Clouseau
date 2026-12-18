using Quorum.Contracts.Communication;

namespace Quorum.UnitTests.Communication;

public class SafeMarkdownTests
{
	[Fact]
	public void Raw_html_is_always_escaped()
	{
		var html = SafeMarkdown.ToHtml("<script>alert('x')</script> <img src=x onerror=alert(1)>");
		Assert.DoesNotContain("<script", html);
		Assert.DoesNotContain("<img", html);
		Assert.Contains("&lt;script&gt;", html);
	}

	[Fact]
	public void Bold_italic_strike_and_inline_code_are_rendered()
	{
		var html = SafeMarkdown.ToHtml("**negrita** y *cursiva* y _otra_ y ~~tachado~~ y `x < y`");
		Assert.Equal("<p><strong>negrita</strong> y <em>cursiva</em> y <em>otra</em> y <del>tachado</del> y <code>x &lt; y</code></p>", html);
	}

	[Fact]
	public void Markup_inside_inline_code_is_not_interpreted()
	{
		Assert.Equal("<p><code>**no** @nadie</code></p>", SafeMarkdown.ToHtml("`**no** @nadie`"));
	}

	[Theory]
	[InlineData("[clic](javascript:alert(1))")]
	[InlineData("[clic](data:text/html;base64,PHNjcmlwdD4=)")]
	[InlineData("[clic](//evil.example/x)")]
	[InlineData("[clic](vbscript:msgbox)")]
	public void Dangerous_links_are_left_as_text(string markdown)
	{
		var html = SafeMarkdown.ToHtml(markdown);
		Assert.DoesNotContain("<a ", html);
		Assert.DoesNotContain("href", html);
	}

	[Fact]
	public void Safe_links_open_outside_and_app_links_inside()
	{
		Assert.Equal("<p><a href=\"https://quorum.test/a?b=1&amp;c=2\" target=\"_blank\" rel=\"noopener noreferrer nofollow\">doc</a></p>",
			SafeMarkdown.ToHtml("[doc](https://quorum.test/a?b=1&c=2)"));
		Assert.Equal("<p><a href=\"/reports/rag/1\">RAG</a></p>", SafeMarkdown.ToHtml("[RAG](/reports/rag/1)"));
	}

	[Fact]
	public void Bare_urls_become_links_without_the_final_punctuation()
	{
		var html = SafeMarkdown.ToHtml("Mirá https://quorum.test/x.");
		Assert.Equal("<p>Mirá <a href=\"https://quorum.test/x\" target=\"_blank\" rel=\"noopener noreferrer nofollow\">https://quorum.test/x</a>.</p>", html);
	}

	[Fact]
	public void Quotes_cannot_break_out_of_the_href()
	{
		var html = SafeMarkdown.ToHtml("[x](https://a.test/\"onmouseover=\"alert(1))");
		Assert.DoesNotContain("\"onmouseover", html);
	}

	[Fact]
	public void Blocks_lists_quotes_headings_and_code()
	{
		var html = SafeMarkdown.ToHtml("# Título\n\n- uno\n- dos\n\n1. a\n2. b\n\n> cita\n> sigue\n\n```\n<b>code</b>\n```\n---\nlínea 1\nlínea 2");
		Assert.Equal(
			"<h3>Título</h3><ul><li>uno</li><li>dos</li></ul><ol><li>a</li><li>b</li></ol><blockquote>cita<br>sigue</blockquote>"
			+ "<pre><code>&lt;b&gt;code&lt;/b&gt;</code></pre><hr><p>línea 1<br>línea 2</p>",
			html);
	}

	[Fact]
	public void Mentions_are_highlighted_but_emails_are_not()
	{
		var html = SafeMarkdown.ToHtml("Hola @ana.perez, escribí a ana@quorum.test");
		Assert.Contains("<span class=\"q-mention\">@ana.perez</span>,", html);
		Assert.DoesNotContain("q-mention\">@quorum", html);
	}

	[Fact]
	public void Control_characters_cannot_forge_placeholders()
	{
		var html = SafeMarkdown.ToHtml("\u00010\u0001 [a](https://x.test)");
		Assert.StartsWith("<p>0 <a", html);
	}

	[Fact]
	public void Empty_text_renders_nothing()
	{
		Assert.Equal(string.Empty, SafeMarkdown.ToHtml("   "));
		Assert.Equal(string.Empty, SafeMarkdown.ToHtml(null));
	}

	[Fact]
	public void Plain_text_removes_markup_and_truncates()
	{
		Assert.Equal("Hola mundo y link", SafeMarkdown.ToPlainText("## Hola **mundo** y [link](https://x.test)"));
		Assert.Equal("abcd…", SafeMarkdown.ToPlainText("abcdefghij", 5));
	}
}

public class MentionParserTests
{
	[Fact]
	public void Extracts_distinct_user_names_ignoring_case_code_and_emails()
	{
		var names = MentionParser.Extract("@ana y @ANA y @juan.p. Mail: x@y.com `@codigo`\n```\n@bloque\n```");
		Assert.Equal(["ana", "juan.p"], names);
	}

	[Theory]
	[InlineData("hola @an", "an")]
	[InlineData("@", "")]
	[InlineData("hola @ana ", null)]
	[InlineData("correo@an", null)]
	[InlineData("", null)]
	public void Detects_the_mention_being_typed(string text, string? expected)
	{
		Assert.Equal(expected, MentionParser.TrailingMention(text));
	}

	[Fact]
	public void Completes_the_mention_being_typed()
	{
		Assert.Equal("hola @ana.perez ", MentionParser.CompleteTrailing("hola @an", "ana.perez"));
		Assert.Equal("hola @ana.perez ", MentionParser.CompleteTrailing("hola", "ana.perez").Replace("hola@", "hola @"));
	}
}
