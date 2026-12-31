// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;

namespace Stationeers.BuildKit.DocGenerator;

internal static class CSharpMemberAnalyzer {
	public static bool IsMemberHeaderComplete(string line, int openBraces) =>
		openBraces > 0
		|| line.Contains("=>")
		|| line.EndsWith(";", StringComparison.Ordinal);

	public static MemberDoc BuildMemberDoc(TypeDoc owner, string raw, ParsedXmlDoc doc) {
		string clean = TrimMemberBody(raw);
		if (clean.Length == 0) {
			return null;
		}

		string kind = ClassifyMemberKind(owner, clean);
		string name = ExtractMemberName(owner, clean, kind);
		return new MemberDoc {
			Kind = kind,
			Name = name,
			Signature = clean,
			SummaryHtml = doc.SummaryHtml,
			SummaryPlain = doc.SummaryPlain
		};
	}

	public static string StripTrailingBraceOrSemicolon(string text) {
		int idx = text.IndexOf('{');
		if (idx >= 0) {
			text = text.Substring(0, idx);
		}
		return text.Trim().TrimEnd(';').Trim();
	}

	public static string StripGenericArgs(string name) {
		int idx = name.IndexOf('<');
		return idx >= 0 ? name.Substring(0, idx) : name;
	}

	public static (int Open, int Close) CountBraces(string line, ref bool inBlockComment) {
		int open = 0;
		int close = 0;
		bool inString = false;
		bool inChar = false;
		int idx = 0;

		while (idx < line.Length) {
			if (inBlockComment) {
				idx += AdvanceBlockComment(line, idx, ref inBlockComment);
				continue;
			}
			int commentStep = TryAdvanceComment(line, idx, inString, inChar, ref inBlockComment);
			if (commentStep < 0) break;
			if (commentStep > 0) {
				idx += commentStep;
				continue;
			}
			UpdateQuoteState(line, idx, ref inString, ref inChar);
			AccumulateBrace(line[idx], inString, inChar, ref open, ref close);
			idx++;
		}
		return (open, close);
	}

	private static int AdvanceBlockComment(string line, int idx, ref bool inBlockComment) {
		char next = idx + 1 < line.Length ? line[idx + 1] : '\0';
		if (line[idx] == '*' && next == '/') {
			inBlockComment = false;
			return 2;
		}
		return 1;
	}

	private static int TryAdvanceComment(string line, int idx, bool inString, bool inChar, ref bool inBlockComment) {
		if (inString || inChar || line[idx] != '/' || idx + 1 >= line.Length) {
			return 0;
		}
		if (line[idx + 1] == '/') {
			return -1;
		}
		if (line[idx + 1] == '*') {
			inBlockComment = true;
			return 2;
		}
		return 0;
	}

	private static void AccumulateBrace(char c, bool inString, bool inChar, ref int open, ref int close) {
		if (inString || inChar) {
			return;
		}
		if (c == '{') open++;
		else if (c == '}') close++;
	}

	private static void UpdateQuoteState(string line, int idx, ref bool inString, ref bool inChar) {
		if (idx > 0 && line[idx - 1] == '\\') {
			return;
		}
		char c = line[idx];
		if (!inChar && c == '"') {
			inString = !inString;
		} else if (!inString && c == '\'') {
			inChar = !inChar;
		}
	}

	private static string TrimMemberBody(string raw) {
		int braceIdx = FindTopLevelChar(raw, '{');
		int cut = FindBodyCutIndex(raw, braceIdx);
		string head = raw.Substring(0, cut).Trim();

		if (braceIdx >= 0 && braceIdx == cut) {
			string accessors = FormatPropertyAccessors(raw.Substring(braceIdx));
			if (accessors.Length > 0) {
				return $"{head} {accessors}";
			}
		}

		int eqIdx = FindTopLevelChar(head, '=');
		if (eqIdx > 0 && !head.Contains('(') && !head.Contains("const ")) {
			head = head.Substring(0, eqIdx).Trim();
		}
		return head;
	}

	private static int FindBodyCutIndex(string raw, int braceIdx) {
		int cut = raw.Length;
		int arrowIdx = FindTopLevelToken(raw, "=>");
		int semiIdx = FindTopLevelChar(raw, ';');
		if (arrowIdx >= 0 && arrowIdx < cut) cut = arrowIdx;
		if (braceIdx >= 0 && braceIdx < cut) cut = braceIdx;
		if (semiIdx >= 0 && semiIdx < cut) cut = semiIdx;
		return cut;
	}

	private static string FormatPropertyAccessors(string body) {
		if (!body.Contains("get;") && !body.Contains("set;") && !body.Contains("init;")) {
			return string.Empty;
		}
		bool hasGet = body.Contains("get");
		bool hasSet = body.Contains("set") && !body.Contains("private set");
		bool hasInit = body.Contains("init");
		if (hasGet && hasSet) return "{ get; set; }";
		if (hasGet && hasInit) return "{ get; init; }";
		if (hasGet) return "{ get; }";
		return "{ set; }";
	}

	private static string ClassifyMemberKind(TypeDoc owner, string sig) {
		if (sig.Contains(" const ")) return "Constant";
		if (sig.Contains(" event ")) return "Event";
		if (sig.Contains(" operator ")) return "Operator";
		if (sig.Contains(" this[")) return "Indexer";
		if (sig.Contains('(')) {
			return IsConstructorSignature(owner, sig) ? "Constructor" : "Method";
		}
		if (sig.EndsWith("}", StringComparison.Ordinal) || sig.Contains("=>")) return "Property";
		return sig.Contains(" readonly ") ? "Field" : "Property";
	}

	private static bool IsConstructorSignature(TypeDoc owner, string sig) {
		int paren = sig.IndexOf('(');
		string beforeParen = sig.Substring(0, paren).Trim();
		string simpleOwner = owner.Name.Contains('.')
			? owner.Name.Substring(owner.Name.LastIndexOf('.') + 1)
			: owner.Name;
		return beforeParen.EndsWith(" " + simpleOwner, StringComparison.Ordinal) || beforeParen == simpleOwner;
	}

	private static string ExtractMemberName(TypeDoc owner, string sig, string kind) {
		if (kind == "Constructor") {
			return owner.DisplayName;
		}
		int paren = sig.IndexOf('(');
		string head = paren > 0 ? sig.Substring(0, paren).Trim() : sig;
		int brace = head.IndexOf('{');
		if (brace > 0) head = head.Substring(0, brace).Trim();
		int eq = head.IndexOf('=');
		if (eq > 0) head = head.Substring(0, eq).Trim();

		string[] parts = head.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		return parts.Length > 0 ? parts[^1] : sig;
	}

	private static int FindTopLevelChar(string s, char target) {
		int paren = 0;
		int angle = 0;
		bool inString = false;
		for (int i = 0; i < s.Length; i++) {
			char c = s[i];
			if (c == '"' && (i == 0 || s[i - 1] != '\\')) {
				inString = !inString;
				continue;
			}
			if (inString) continue;
			if (c == '(') paren++;
			else if (c == ')') paren = Math.Max(0, paren - 1);
			else if (c == '<') angle++;
			else if (c == '>') angle = Math.Max(0, angle - 1);
			else if (c == target && paren == 0 && angle == 0) return i;
		}
		return -1;
	}

	private static int FindTopLevelToken(string s, string token) {
		int paren = 0;
		bool inString = false;
		for (int i = 0; i <= s.Length - token.Length; i++) {
			char c = s[i];
			if (c == '"' && (i == 0 || s[i - 1] != '\\')) {
				inString = !inString;
				continue;
			}
			if (inString) continue;
			if (c == '(') paren++;
			else if (c == ')') paren = Math.Max(0, paren - 1);
			else if (paren == 0 && string.CompareOrdinal(s, i, token, 0, token.Length) == 0) return i;
		}
		return -1;
	}
}
