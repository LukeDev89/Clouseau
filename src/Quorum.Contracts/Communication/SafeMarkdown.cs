using System.Text;
using System.Text.RegularExpressions;

namespace Quorum.Contracts.Communication;

/// <summary>
/// Small markdown renderer for the wall. Raw HTML is never allowed: every piece of text is HTML-encoded before any markup is added, links
/// only accept http, https, mailto and app-relative paths, and the output only uses a fixed set of tags (p, br, strong, em, del, code, pre,
/// a, ul, ol, li, blockquote, h3-h5, hr, span.q-mention). Shared by the API (mail digest) and the web (rendering), tested in UnitTests.
/// </summary>
public static partial class SafeMarkdown
{
	private const char Placeholder = '\u0001';

	/// <summary>Renders markdown to sanitized HTML.</summary>
	public static string ToHtml(string? markdown)
	{
		if (string.IsNullOrWhiteSpace(markdown))
			return string.Empty;
		var lines = StripControl(markdown).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
		var html = new StringBuilder();
		var paragraph = new List<string>();
		var i = 0;

		void FlushParagraph()
		{
			if (paragraph.Count == 0)
				return;
			html.Append("<p>").Append(string.Join("<br>", paragraph.Select(Inline))).Append("</p>");
			paragraph.Clear();
		}

		while (i < lines.Length)
		{
			var line = lines[i];
			var trimmed = line.Trim();

			if (trimmed.StartsWith("```", StringComparison.Ordinal))
			{
				FlushParagraph();
				var code = new List<string>();
				i++;
				while (i < lines.Length && !lines[i].Trim().StartsWith("```", StringComparison.Ordinal))
					code.Add(lines[i++]);
				i++; // closing fence (or end)
				html.Append("<pre><code>").Append(Encode(string.Join("\n", code))).Append("</code></pre>");
				continue;
			}
			if (trimmed.Length == 0)
			{
				FlushParagraph();
				i++;
				continue;
			}
			if (HorizontalRule().IsMatch(trimmed))
			{
				FlushParagraph();
				html.Append("<hr>");
				i++;
				continue;
			}
			if (Heading().Match(trimmed) is { Success: true } heading)
			{
				FlushParagraph();
				var level = heading.Groups[1].Value.Length + 2;
				html.Append("<h").Append(level).Append('>').Append(Inline(heading.Groups[2].Value.Trim())).Append("</h").Append(level).Append('>');
				i++;
				continue;
			}
			if (trimmed.StartsWith('>'))
			{
				FlushParagraph();
				var quote = new List<string>();
				while (i < lines.Length && lines[i].Trim().StartsWith('>'))
					quote.Add(Inline(lines[i++].Trim()[1..].TrimStart()));
				html.Append("<blockquote>").Append(string.Join("<br>", quote)).Append("</blockquote>");
				continue;
			}
			if (Bullet().IsMatch(trimmed) || Numbered().IsMatch(trimmed))
			{
				FlushParagraph();
				var ordered = Numbered().IsMatch(trimmed);
				var pattern = ordered ? Numbered() : Bullet();
				html.Append(ordered ? "<ol>" : "<ul>");
				while (i < lines.Length && pattern.Match(lines[i].Trim()) is { Success: true } item)
				{
					html.Append("<li>").Append(Inline(item.Groups[1].Value)).Append("</li>");
					i++;
				}
				html.Append(ordered ? "</ol>" : "</ul>");
				continue;
			}
			paragraph.Add(line.TrimEnd());
			i++;
		}
		FlushParagraph();
		return html.ToString();
	}

	/// <summary>Plain text version (for notifications and e-mails): markup removed, no HTML.</summary>
	public static string ToPlainText(string? markdown, int maxLength = 200)
	{
		if (string.IsNullOrWhiteSpace(markdown))
			return string.Empty;
		var text = StripControl(markdown).Replace("```", " ");
		text = MarkdownLink().Replace(text, "$1");
		text = PlainMarks().Replace(text, string.Empty);
		text = LeadingMarks().Replace(text, string.Empty);
		text = Whitespace().Replace(text, " ").Trim();
		return text.Length <= maxLength ? text : text[..Math.Max(0, maxLength - 1)].TrimEnd() + "…";
	}

	/// <summary>True if the URL can be used in a link (http, https, mailto or a path of the app).</summary>
	public static bool IsSafeUrl(string? url)
	{
		if (string.IsNullOrWhiteSpace(url))
			return false;
		url = url.Trim();
		if (url.StartsWith('/'))
			return !url.StartsWith("//", StringComparison.Ordinal) && !url.StartsWith("/\\", StringComparison.Ordinal);
		return url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
			|| url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
			|| url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase);
	}

	private static string Inline(string text)
	{
		var tokens = new List<string>();
		string Hold(string html)
		{
			tokens.Add(html);
			return $"{Placeholder}{tokens.Count - 1}{Placeholder}";
		}

		// Inline code first: nothing inside it is markup.
		text = InlineCode().Replace(text, m => Hold("<code>" + Encode(m.Groups[1].Value) + "</code>"));
		// Links [text](url), then bare URLs.
		text = MarkdownLink().Replace(text, m =>
		{
			var url = m.Groups[2].Value;
			return IsSafeUrl(url) ? Hold(Anchor(url, Encode(m.Groups[1].Value))) : m.Value;
		});
		text = BareUrl().Replace(text, m =>
		{
			var url = m.Value.TrimEnd('.', ',', ';', ':', '!', '?', ')');
			var rest = m.Value[url.Length..];
			return Hold(Anchor(url, Encode(url))) + rest;
		});

		var encoded = Encode(text);
		encoded = Bold().Replace(encoded, "<strong>$1</strong>");
		encoded = BoldUnderscore().Replace(encoded, "<strong>$1</strong>");
		encoded = Italic().Replace(encoded, "<em>$1</em>");
		encoded = ItalicUnderscore().Replace(encoded, "<em>$1</em>");
		encoded = Strike().Replace(encoded, "<del>$1</del>");
		encoded = MentionParser.Pattern().Replace(encoded, m => $"<span class=\"q-mention\">@{m.Groups[1].Value}</span>");

		return Restore().Replace(encoded, m => tokens[int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)]);
	}

	private static string Anchor(string url, string encodedText)
	{
		var external = !url.StartsWith('/');
		return $"<a href=\"{Encode(url)}\"{(external ? " target=\"_blank\" rel=\"noopener noreferrer nofollow\"" : string.Empty)}>{encodedText}</a>";
	}

	/// <summary>Encodes the five characters that matter in HTML text and attributes (accents stay readable).</summary>
	private static string Encode(string value)
	{
		var sb = new StringBuilder(value.Length + 16);
		foreach (var c in value)
		{
			sb.Append(c switch
			{
				'&' => "&amp;",
				'<' => "&lt;",
				'>' => "&gt;",
				'"' => "&quot;",
				'\'' => "&#39;",
				_ => c.ToString(),
			});
		}
		return sb.ToString();
	}

	private static string StripControl(string value) =>
		new(value.Where(c => !char.IsControl(c) || c is '\n' or '\r' or '\t').ToArray());

	[GeneratedRegex(@"^(-{3,}|\*{3,}|_{3,})$")]
	private static partial Regex HorizontalRule();

	[GeneratedRegex(@"^(#{1,3})\s+(.+)$")]
	private static partial Regex Heading();

	[GeneratedRegex(@"^[-*+]\s+(.*)$")]
	private static partial Regex Bullet();

	[GeneratedRegex(@"^\d{1,4}[.)]\s+(.*)$")]
	private static partial Regex Numbered();

	[GeneratedRegex(@"`([^`]+)`")]
	private static partial Regex InlineCode();

	[GeneratedRegex(@"\[([^\]\n]+)\]\(([^)\s]+)\)")]
	private static partial Regex MarkdownLink();

	[GeneratedRegex(@"(?<![\w/""'=])https?://[^\s<>""'\u0001]+", RegexOptions.IgnoreCase)]
	private static partial Regex BareUrl();

	[GeneratedRegex(@"\*\*(?=\S)(.+?)(?<=\S)\*\*")]
	private static partial Regex Bold();

	[GeneratedRegex(@"(?<![\w])__(?=\S)(.+?)(?<=\S)__(?![\w])")]
	private static partial Regex BoldUnderscore();

	[GeneratedRegex(@"(?<![*\w])\*(?=[^\s*])(.+?)(?<=[^\s*])\*(?![*\w])")]
	private static partial Regex Italic();

	[GeneratedRegex(@"(?<![\w])_(?=[^\s_])(.+?)(?<=[^\s_])_(?![\w])")]
	private static partial Regex ItalicUnderscore();

	[GeneratedRegex(@"~~(?=\S)(.+?)(?<=\S)~~")]
	private static partial Regex Strike();

	[GeneratedRegex("\u0001(\\d+)\u0001")]
	private static partial Regex Restore();

	[GeneratedRegex(@"(\*\*|__|~~|`|\*)")]
	private static partial Regex PlainMarks();

	[GeneratedRegex(@"(?m)^\s*(#{1,3}\s+|>\s?|[-*+]\s+|\d{1,4}[.)]\s+)")]
	private static partial Regex LeadingMarks();

	[GeneratedRegex(@"\s+")]
	private static partial Regex Whitespace();
}

/// <summary>@mentions in a text: <c>@username</c> (letters, digits, dot, dash and underscore; never ending in a dot).</summary>
public static partial class MentionParser
{
	/// <summary>User names mentioned (distinct, case-insensitive), ignoring code blocks and inline code.</summary>
	public static IReadOnlyList<string> Extract(string? text)
	{
		if (string.IsNullOrWhiteSpace(text))
			return [];
		var withoutCode = FencedCode().Replace(text, " ");
		withoutCode = InlineCode().Replace(withoutCode, " ");
		return Pattern().Matches(withoutCode).Select(m => m.Groups[1].Value).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
	}

	/// <summary>The token being typed at the end of the text when it is a mention ("hello @an" gives "an"); null otherwise.</summary>
	public static string? TrailingMention(string? text)
	{
		if (string.IsNullOrEmpty(text))
			return null;
		var match = Trailing().Match(text);
		return match.Success ? match.Groups[1].Value : null;
	}

	/// <summary>Replaces the trailing mention being typed with the complete user name (and a space).</summary>
	public static string CompleteTrailing(string text, string userName)
	{
		var match = Trailing().Match(text);
		return match.Success ? text[..match.Groups[1].Index] + userName + " " : text + "@" + userName + " ";
	}

	[GeneratedRegex(@"(?<![\w@.])@([A-Za-z0-9_](?:[A-Za-z0-9._-]{0,62}[A-Za-z0-9_])?)")]
	internal static partial Regex Pattern();

	[GeneratedRegex(@"(?:^|\s)@([A-Za-z0-9._-]{0,64})$")]
	private static partial Regex Trailing();

	[GeneratedRegex(@"```[\s\S]*?(```|$)")]
	private static partial Regex FencedCode();

	[GeneratedRegex(@"`[^`]*`")]
	private static partial Regex InlineCode();
}
