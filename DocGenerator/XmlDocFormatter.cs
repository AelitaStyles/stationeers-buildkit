// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Stationeers.BuildKit.DocGenerator;

internal static class XmlDocFormatter {
	private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(2);
	private static readonly Regex SummaryTagRegex = new(@"<summary>(.*?)</summary>", RegexOptions.Singleline | RegexOptions.Compiled, RegexTimeout);
	private static readonly Regex RemarksTagRegex = new(@"<remarks>(.*?)</remarks>", RegexOptions.Singleline | RegexOptions.Compiled, RegexTimeout);
	private static readonly Regex CodeTagRegex = new(@"<c>(.*?)</c>", RegexOptions.Singleline | RegexOptions.Compiled, RegexTimeout);
	private static readonly Regex SeeCrefRegex = new(@"<see\s+cref=""([^""]+)""\s*/?>", RegexOptions.Compiled, RegexTimeout);
	private static readonly Regex SeeLangwordRegex = new(@"<see\s+langword=""([^""]+)""\s*/?>", RegexOptions.Compiled, RegexTimeout);
	private static readonly Regex ParamRefRegex = new(@"<(?:paramref|typeparamref)\s+name=""([^""]+)""\s*/?>", RegexOptions.Compiled, RegexTimeout);
	private static readonly Regex InheritDocRegex = new(@"<inheritdoc\s*/?>", RegexOptions.Compiled, RegexTimeout);
	private static readonly Regex XmlTagRegex = new(@"</?[a-zA-Z][^>]*>", RegexOptions.Compiled, RegexTimeout);
	private static readonly Regex MultiSpaceRegex = new(@"\s+", RegexOptions.Compiled, RegexTimeout);

	public static ParsedXmlDoc Parse(IReadOnlyList<string> commentLines) {
		if (commentLines == null || commentLines.Count == 0) {
			return default;
		}

		string raw = string.Join("\n", commentLines).Trim();
		if (raw.Length == 0) {
			return default;
		}

		string summaryRaw = ExtractSummaryRaw(raw);
		Match remarksMatch = RemarksTagRegex.Match(raw);
		string remarksRaw = remarksMatch.Success ? remarksMatch.Groups[1].Value : string.Empty;

		return new ParsedXmlDoc(
			FormatInlineHtml(summaryRaw),
			FormatPlainText(summaryRaw),
			FormatInlineHtml(remarksRaw)
		);
	}

	private static string ExtractSummaryRaw(string raw) {
		Match summaryMatch = SummaryTagRegex.Match(raw);
		if (summaryMatch.Success) {
			return summaryMatch.Groups[1].Value;
		}
		return InheritDocRegex.IsMatch(raw) ? string.Empty : raw;
	}

	public static string FormatInlineHtml(string xmlFragment) {
		if (string.IsNullOrWhiteSpace(xmlFragment)) {
			return string.Empty;
		}

		string s = xmlFragment;
		List<string> codeSpans = new();
		string StashCode(string text) {
			int idx = codeSpans.Count;
			codeSpans.Add($"<code>{WebUtility.HtmlEncode(text)}</code>");
			return $"\u0001CODE{idx}\u0002";
		}

		s = CodeTagRegex.Replace(s, m => StashCode(WebUtility.HtmlDecode(m.Groups[1].Value.Trim())));
		s = SeeCrefRegex.Replace(s, m => StashCode(SimplifyCref(m.Groups[1].Value)));
		s = SeeLangwordRegex.Replace(s, m => StashCode(m.Groups[1].Value));
		s = ParamRefRegex.Replace(s, m => StashCode(m.Groups[1].Value));
		s = XmlTagRegex.Replace(s, " ");
		s = WebUtility.HtmlDecode(s);
		s = MultiSpaceRegex.Replace(s, " ").Trim();
		s = WebUtility.HtmlEncode(s);

		for (int i = 0; i < codeSpans.Count; i++) {
			s = s.Replace($"\u0001CODE{i}\u0002", codeSpans[i]);
		}
		return s;
	}

	public static string FormatPlainText(string xmlFragment) {
		if (string.IsNullOrWhiteSpace(xmlFragment)) {
			return string.Empty;
		}

		string s = xmlFragment;
		s = CodeTagRegex.Replace(s, m => m.Groups[1].Value);
		s = SeeCrefRegex.Replace(s, m => SimplifyCref(m.Groups[1].Value));
		s = SeeLangwordRegex.Replace(s, m => m.Groups[1].Value);
		s = ParamRefRegex.Replace(s, m => m.Groups[1].Value);
		s = XmlTagRegex.Replace(s, " ");
		s = WebUtility.HtmlDecode(s);
		return MultiSpaceRegex.Replace(s, " ").Trim();
	}

	public static string SimplifyCref(string cref) {
		string clean = cref.Trim().Replace('{', '<').Replace('}', '>');
		if (clean.Length > 2 && clean[1] == ':') {
			clean = clean.Substring(2);
		}
		return clean;
	}

	public static string Slugify(string value) {
		if (string.IsNullOrWhiteSpace(value)) {
			return "section";
		}

		StringBuilder sb = new(value.Length + 8);
		bool lastDash = false;
		for (int i = 0; i < value.Length; i++) {
			char c = value[i];
			if (char.IsLetterOrDigit(c)) {
				if (char.IsUpper(c) && sb.Length > 0 && !lastDash && i > 0 && char.IsLower(value[i - 1])) {
					sb.Append('-');
				}
				sb.Append(char.ToLowerInvariant(c));
				lastDash = false;
			} else if (!lastDash && sb.Length > 0) {
				sb.Append('-');
				lastDash = true;
			}
		}
		return sb.ToString().Trim('-');
	}
}
