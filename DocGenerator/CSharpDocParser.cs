// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Stationeers.BuildKit.DocGenerator;

internal static class CSharpDocParser {
	private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(2);
	private static readonly Regex NamespaceRegex = new(@"^\s*namespace\s+([A-Za-z_][A-Za-z0-9_.]*)\s*(;|\{)?", RegexOptions.Compiled, RegexTimeout);
	private static readonly Regex TypeDeclRegex = new(
		@"^public\s+((?:(?:static|sealed|abstract|readonly|partial|ref|new)\s+)*)(class|struct|interface|enum|record(?:\s+struct|\s+class)?)\s+([A-Za-z_][A-Za-z0-9_]*(?:<[^>]+>)?)(.*)$",
		RegexOptions.Compiled,
		RegexTimeout
	);
	private static readonly Regex DelegateDeclRegex = new(
		@"^public\s+delegate\s+(.+?)\s+([A-Za-z_][A-Za-z0-9_]*(?:<[^>]+>)?)\s*(\([^)]*\))",
		RegexOptions.Compiled,
		RegexTimeout
	);
	private static readonly Regex MultiSpaceRegex = new(@"\s+", RegexOptions.Compiled, RegexTimeout);
	private static readonly Regex EnumMemberRegex = new(@"^([A-Za-z_][A-Za-z0-9_]*)\s*(?:=\s*([^,}]+))?", RegexOptions.Compiled, RegexTimeout);

	public static List<TypeDoc> ParseFile(string sourceText, string relativePath) {
		List<TypeDoc> types = new();
		string[] lines = sourceText.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
		ParserState state = new(relativePath, types);

		for (int i = 0; i < lines.Length; i++) {
			state.ProcessLine(lines[i]);
		}
		return types;
	}

	private sealed class ParserState {
		private readonly string _relativePath;
		private readonly List<TypeDoc> _types;
		private readonly List<string> _pendingDoc = new();
		private readonly StringBuilder _declBuffer = new();
		private readonly Stack<TypeScope> _scopeStack = new();

		private string _currentNamespace = string.Empty;
		private int _namespaceDepth;
		private int _braceDepth;
		private bool _inBlockComment;
		private bool _collectingMember;
		private bool _collectingType;
		private ParsedXmlDoc _bufferedDoc;

		public ParserState(string relativePath, List<TypeDoc> types) {
			_relativePath = relativePath;
			_types = types;
		}

		public void ProcessLine(string rawLine) {
			string trimmed = rawLine.Trim();
			if (TryHandleCommentOrBlank(trimmed)) {
				return;
			}

			int depthBefore = _braceDepth;
			(int openBraces, int closeBraces) = CSharpMemberAnalyzer.CountBraces(trimmed, ref _inBlockComment);

			if (TryHandleNamespace(trimmed, openBraces)) {
				_braceDepth = Math.Max(0, _braceDepth + openBraces - closeBraces);
				return;
			}

			if (_collectingType) {
				ContinueTypeDeclaration(trimmed, depthBefore, openBraces, closeBraces);
				return;
			}

			if (_collectingMember) {
				ContinueMemberDeclaration(trimmed, openBraces, closeBraces);
				return;
			}

			HandleLineAtDepth(trimmed, depthBefore, openBraces, closeBraces);
		}

		private bool TryHandleCommentOrBlank(string trimmed) {
			if (_inBlockComment) {
				if (trimmed.Contains("*/")) {
					_inBlockComment = false;
				}
				return true;
			}
			if (trimmed.StartsWith("///", StringComparison.Ordinal)) {
				_pendingDoc.Add(trimmed.Substring(3).TrimStart());
				return true;
			}
			if (trimmed.Length == 0 || trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith('#')) {
				return true;
			}
			if (trimmed.StartsWith("/*", StringComparison.Ordinal)) {
				if (!trimmed.Contains("*/")) {
					_inBlockComment = true;
				}
				return true;
			}
			return false;
		}

		private bool TryHandleNamespace(string trimmed, int openBraces) {
			if (_scopeStack.Count > 0 || !trimmed.StartsWith("namespace ", StringComparison.Ordinal)) {
				return false;
			}
			Match ns = NamespaceRegex.Match(trimmed);
			if (!ns.Success) {
				return false;
			}
			_currentNamespace = ns.Groups[1].Value;
			_namespaceDepth = openBraces > 0 ? 1 : 0;
			_pendingDoc.Clear();
			return true;
		}

		private void HandleLineAtDepth(string trimmed, int depthBefore, int openBraces, int closeBraces) {
			if (trimmed.StartsWith('[') && trimmed.EndsWith(']')) {
				UpdateDepthAndPopScopes(openBraces, closeBraces);
				return;
			}

			TypeScope activeType = _scopeStack.Count > 0 ? _scopeStack.Peek() : null;
			bool atTypeDeclarationDepth = activeType == null
				? depthBefore == _namespaceDepth
				: depthBefore == activeType.BodyDepth;

			if (atTypeDeclarationDepth && TryStartPublicTypeOrDelegate(trimmed, depthBefore, openBraces, closeBraces)) {
				return;
			}

			if (activeType != null && depthBefore == activeType.BodyDepth && trimmed != "}" && trimmed != "};") {
				TryStartMember(activeType, trimmed, openBraces, closeBraces);
				return;
			}

			if (!trimmed.StartsWith("using ", StringComparison.Ordinal)) {
				_pendingDoc.Clear();
			}
			UpdateDepthAndPopScopes(openBraces, closeBraces);
		}

		private bool TryStartPublicTypeOrDelegate(string trimmed, int depthBefore, int openBraces, int closeBraces) {
			if (!trimmed.StartsWith("public ", StringComparison.Ordinal)) {
				return false;
			}

			if (DelegateDeclRegex.IsMatch(trimmed)) {
				ParsedXmlDoc doc = ConsumeDoc();
				EmitDelegate(trimmed, doc);
				UpdateDepthAndPopScopes(openBraces, closeBraces);
				return true;
			}

			if (TypeDeclRegex.IsMatch(trimmed)) {
				_bufferedDoc = ConsumeDoc();
				_declBuffer.Clear();
				_declBuffer.Append(trimmed);
				if (openBraces > 0 || trimmed.EndsWith(';')) {
					FinishTypeDeclaration(depthBefore, openBraces, closeBraces);
				} else {
					_collectingType = true;
					UpdateDepthAndPopScopes(openBraces, closeBraces);
				}
				return true;
			}
			return false;
		}

		private void ContinueTypeDeclaration(string trimmed, int depthBefore, int openBraces, int closeBraces) {
			_declBuffer.Append(' ').Append(trimmed);
			if (openBraces > 0 || trimmed.EndsWith(';')) {
				_collectingType = false;
				FinishTypeDeclaration(depthBefore, openBraces, closeBraces);
			} else {
				UpdateDepthAndPopScopes(openBraces, closeBraces);
			}
		}

		private void FinishTypeDeclaration(int depthBefore, int openBraces, int closeBraces) {
			string header = CSharpMemberAnalyzer.StripTrailingBraceOrSemicolon(_declBuffer.ToString());
			_declBuffer.Clear();

			Match m = TypeDeclRegex.Match(header);
			if (m.Success) {
				TypeDoc typeDoc = CreateTypeDoc(m);
				_types.Add(typeDoc);

				int bodyDepth = depthBefore + openBraces;
				if (openBraces > closeBraces) {
					_scopeStack.Push(new TypeScope(typeDoc, bodyDepth));
				}
			}

			UpdateDepthAndPopScopes(openBraces, closeBraces);
		}

		private TypeDoc CreateTypeDoc(Match m) {
			string modifiers = MultiSpaceRegex.Replace(m.Groups[1].Value, " ").Trim();
			string kind = MultiSpaceRegex.Replace(m.Groups[2].Value, " ").Trim();
			string displayName = m.Groups[3].Value.Trim();
			string tail = MultiSpaceRegex.Replace(m.Groups[4].Value, " ").Trim();

			string qualifiedName = _scopeStack.Count > 0
				? $"{_scopeStack.Peek().Type.DisplayName}.{displayName}"
				: displayName;

			StringBuilder decl = new();
			decl.Append("public ");
			if (modifiers.Length > 0) decl.Append(modifiers).Append(' ');
			decl.Append(kind).Append(' ').Append(displayName);
			if (tail.Length > 0) decl.Append(' ').Append(tail);

			string stripped = CSharpMemberAnalyzer.StripGenericArgs(qualifiedName);
			TypeDoc typeDoc = new() {
				Name = stripped,
				DisplayName = qualifiedName,
				AnchorId = XmlDocFormatter.Slugify(stripped),
				Kind = kind,
				Declaration = decl.ToString(),
				Namespace = _currentNamespace,
				SummaryHtml = _bufferedDoc.SummaryHtml,
				SummaryPlain = _bufferedDoc.SummaryPlain,
				RemarksHtml = _bufferedDoc.RemarksHtml
			};
			typeDoc.SourceFiles.Add(_relativePath);
			return typeDoc;
		}

		private void EmitDelegate(string trimmed, ParsedXmlDoc doc) {
			string clean = CSharpMemberAnalyzer.StripTrailingBraceOrSemicolon(MultiSpaceRegex.Replace(trimmed, " ").Trim());
			Match m = DelegateDeclRegex.Match(clean);
			if (!m.Success) {
				return;
			}
			string displayName = m.Groups[2].Value.Trim();
			string qualifiedName = _scopeStack.Count > 0
				? $"{_scopeStack.Peek().Type.DisplayName}.{displayName}"
				: displayName;
			string stripped = CSharpMemberAnalyzer.StripGenericArgs(qualifiedName);

			TypeDoc typeDoc = new() {
				Name = stripped,
				DisplayName = qualifiedName,
				AnchorId = XmlDocFormatter.Slugify(stripped),
				Kind = "delegate",
				Declaration = clean,
				Namespace = _currentNamespace,
				SummaryHtml = doc.SummaryHtml,
				SummaryPlain = doc.SummaryPlain,
				RemarksHtml = doc.RemarksHtml
			};
			typeDoc.SourceFiles.Add(_relativePath);
			_types.Add(typeDoc);
		}

		private void TryStartMember(TypeScope scope, string trimmed, int openBraces, int closeBraces) {
			if (scope.Type.Kind == "enum") {
				ParseEnumValue(scope.Type, trimmed);
				UpdateDepthAndPopScopes(openBraces, closeBraces);
				return;
			}

			if (!IsDocumentedMemberVisibility(scope.Type.Kind == "interface", trimmed)) {
				_pendingDoc.Clear();
				UpdateDepthAndPopScopes(openBraces, closeBraces);
				return;
			}

			_bufferedDoc = ConsumeDoc();
			_declBuffer.Clear();
			_declBuffer.Append(trimmed);

			if (CSharpMemberAnalyzer.IsMemberHeaderComplete(trimmed, openBraces)) {
				FinishMemberDeclaration(scope.Type, openBraces, closeBraces);
			} else {
				_collectingMember = true;
				UpdateDepthAndPopScopes(openBraces, closeBraces);
			}
		}

		private static bool IsDocumentedMemberVisibility(bool isInterface, string trimmed) {
			if (isInterface) {
				return !trimmed.StartsWith("private ", StringComparison.Ordinal)
					&& !trimmed.StartsWith("internal ", StringComparison.Ordinal);
			}
			return trimmed.StartsWith("public ", StringComparison.Ordinal)
				|| (trimmed.StartsWith("protected ", StringComparison.Ordinal)
					&& !trimmed.StartsWith("protected internal ", StringComparison.Ordinal));
		}

		private void ContinueMemberDeclaration(string trimmed, int openBraces, int closeBraces) {
			_declBuffer.Append(' ').Append(trimmed);
			if (CSharpMemberAnalyzer.IsMemberHeaderComplete(trimmed, openBraces)) {
				_collectingMember = false;
				if (_scopeStack.Count > 0) {
					FinishMemberDeclaration(_scopeStack.Peek().Type, openBraces, closeBraces);
				} else {
					UpdateDepthAndPopScopes(openBraces, closeBraces);
				}
			} else {
				UpdateDepthAndPopScopes(openBraces, closeBraces);
			}
		}

		private void FinishMemberDeclaration(TypeDoc owner, int openBraces, int closeBraces) {
			string raw = MultiSpaceRegex.Replace(_declBuffer.ToString(), " ").Trim();
			_declBuffer.Clear();
			MemberDoc member = CSharpMemberAnalyzer.BuildMemberDoc(owner, raw, _bufferedDoc);
			if (member != null) {
				owner.Members.Add(member);
			}
			UpdateDepthAndPopScopes(openBraces, closeBraces);
		}

		private void ParseEnumValue(TypeDoc enumType, string trimmed) {
			ParsedXmlDoc doc = ConsumeDoc();
			Match m = EnumMemberRegex.Match(trimmed);
			if (!m.Success) {
				return;
			}
			string name = m.Groups[1].Value;
			string val = m.Groups[2].Success ? m.Groups[2].Value.Trim() : string.Empty;
			string sig = val.Length > 0 ? $"{name} = {val}" : name;
			enumType.Members.Add(new MemberDoc {
				Kind = "Value",
				Name = name,
				Signature = sig,
				SummaryHtml = doc.SummaryHtml,
				SummaryPlain = doc.SummaryPlain
			});
		}

		private ParsedXmlDoc ConsumeDoc() {
			ParsedXmlDoc doc = XmlDocFormatter.Parse(_pendingDoc);
			_pendingDoc.Clear();
			return doc;
		}

		private void UpdateDepthAndPopScopes(int openBraces, int closeBraces) {
			_braceDepth = Math.Max(0, _braceDepth + openBraces - closeBraces);
			while (_scopeStack.Count > 0 && _braceDepth < _scopeStack.Peek().BodyDepth) {
				_scopeStack.Pop();
			}
		}
	}

	private sealed class TypeScope {
		public TypeDoc Type { get; }
		public int BodyDepth { get; }

		public TypeScope(TypeDoc type, int bodyDepth) {
			Type = type;
			BodyDepth = bodyDepth;
		}
	}
}
