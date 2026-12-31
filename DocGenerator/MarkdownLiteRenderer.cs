// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Stationeers.BuildKit.DocGenerator;

internal static class MarkdownLiteRenderer {
	private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(2);
	private static readonly Regex InlineCodeRegex = new(@"`([^`]+)`", RegexOptions.Compiled, RegexTimeout);
	private static readonly Regex BoldRegex = new(@"\*\*([^*]+)\*\*", RegexOptions.Compiled, RegexTimeout);
	private static readonly Regex LinkRegex = new(@"\[([^\]]+)\]\(([^)]+)\)", RegexOptions.Compiled, RegexTimeout);

	public static (string Html, List<(string Id, string Title)> TocItems) Render(string markdown) {
		List<(string Id, string Title)> toc = new();
		if (string.IsNullOrWhiteSpace(markdown)) {
			return (string.Empty, toc);
		}

		string[] lines = markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
		MarkdownRenderState state = new(toc);
		for (int i = 0; i < lines.Length; i++) {
			state.ProcessLine(lines[i]);
		}
		return (state.Finish(), toc);
	}

	private sealed class MarkdownRenderState {
		private readonly StringBuilder _html = new();
		private readonly List<(string Id, string Title)> _toc;
		private readonly HashSet<string> _usedIds = new(StringComparer.Ordinal);
		private readonly StringBuilder _para = new();
		private bool _inCodeBlock;
		private bool _inList;
		private bool _skipSection;

		public MarkdownRenderState(List<(string Id, string Title)> toc) => _toc = toc;

		public void ProcessLine(string line) {
			string trimmed = line.Trim();
			if (TryHandleCodeBlock(line, trimmed)) {
				return;
			}
			if (trimmed.StartsWith("## ", StringComparison.Ordinal)) {
				HandleH2(trimmed.Substring(3).Trim());
				return;
			}
			if (_skipSection) {
				return;
			}
			HandleBlockLine(trimmed);
		}

		public string Finish() {
			FlushParagraph();
			CloseList();
			if (_inCodeBlock) {
				_html.AppendLine("</code></pre>");
			}
			return _html.ToString();
		}

		private bool TryHandleCodeBlock(string line, string trimmed) {
			if (_inCodeBlock) {
				if (trimmed.StartsWith("```", StringComparison.Ordinal)) {
					_html.AppendLine("</code></pre>");
					_inCodeBlock = false;
				} else if (!_skipSection) {
					_html.AppendLine(WebUtility.HtmlEncode(line));
				}
				return true;
			}

			if (!trimmed.StartsWith("```", StringComparison.Ordinal)) {
				return false;
			}

			FlushParagraph();
			CloseList();
			_inCodeBlock = true;
			if (!_skipSection) {
				_html.Append("<pre><code>");
			}
			return true;
		}

		private void HandleBlockLine(string trimmed) {
			if (trimmed.StartsWith("### ", StringComparison.Ordinal)) {
				FlushParagraph();
				CloseList();
				_html.Append("\t\t\t\t<h3>").Append(RenderInline(trimmed.Substring(4).Trim())).AppendLine("</h3>");
				return;
			}

			if (trimmed.StartsWith("- ", StringComparison.Ordinal) || trimmed.StartsWith("* ", StringComparison.Ordinal)) {
				FlushParagraph();
				if (!_inList) {
					_html.AppendLine("\t\t\t\t<ul>");
					_inList = true;
				}
				_html.Append("\t\t\t\t\t<li>").Append(RenderInline(trimmed.Substring(2).Trim())).AppendLine("</li>");
				return;
			}

			if (trimmed.Length == 0) {
				FlushParagraph();
				CloseList();
				return;
			}

			CloseList();
			if (_para.Length > 0) _para.Append(' ');
			_para.Append(trimmed);
		}

		private void HandleH2(string heading) {
			FlushParagraph();
			CloseList();
			if (heading.Equals("License", StringComparison.OrdinalIgnoreCase)
				|| heading.Equals("Licence", StringComparison.OrdinalIgnoreCase)) {
				_skipSection = true;
				return;
			}
			_skipSection = false;
			string id = UniqueId(XmlDocFormatter.Slugify(heading));
			_toc.Add((id, heading));
			_html.Append("\t\t\t\t<h2 id=\"").Append(id).Append("\">").Append(RenderInline(heading)).AppendLine("</h2>");
		}

		private void FlushParagraph() {
			if (_para.Length == 0) return;
			_html.Append("\t\t\t\t<p>").Append(RenderInline(_para.ToString())).AppendLine("</p>");
			_para.Clear();
		}

		private void CloseList() {
			if (!_inList) return;
			_html.AppendLine("\t\t\t\t</ul>");
			_inList = false;
		}

		private string UniqueId(string baseId) {
			string candidate = baseId;
			int n = 2;
			while (!_usedIds.Add(candidate)) {
				candidate = $"{baseId}-{n++}";
			}
			return candidate;
		}
	}

	public static string RenderInline(string text) {
		if (string.IsNullOrEmpty(text)) return string.Empty;
		List<string> stashed = new();
		string Stash(string html) {
			int idx = stashed.Count;
			stashed.Add(html);
			return $"\u0001MD{idx}\u0002";
		}

		string s = InlineCodeRegex.Replace(text, m => Stash($"<code>{WebUtility.HtmlEncode(m.Groups[1].Value)}</code>"));
		s = LinkRegex.Replace(s, m => {
			string href = m.Groups[2].Value.Trim();
			string label = WebUtility.HtmlEncode(m.Groups[1].Value);
			if (href.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
				|| href.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) {
				return Stash($"<a href=\"{WebUtility.HtmlEncode(href)}\">{label}</a>");
			}
			return Stash(label);
		});
		s = WebUtility.HtmlEncode(s);
		s = BoldRegex.Replace(s, "<strong>$1</strong>");

		for (int i = 0; i < stashed.Count; i++) {
			s = s.Replace($"\u0001MD{i}\u0002", stashed[i]);
		}
		return s;
	}
}
