// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System.Collections.Generic;

namespace Stationeers.BuildKit.DocGenerator;

internal sealed class KitDocSite {
	public string KitDir { get; set; } = string.Empty;
	public string Slug { get; set; } = string.Empty;
	public string Title { get; set; } = string.Empty;
	public string Lead { get; set; } = string.Empty;
	public string PropsFileName { get; set; } = string.Empty;
	public string ReadmeBodyMarkdown { get; set; } = string.Empty;
	public List<PropsFlagDoc> PropsFlags { get; } = new();
	public List<ModuleDoc> Modules { get; } = new();
}

internal sealed class PropsFlagDoc {
	public string Name { get; set; } = string.Empty;
	public string DefaultValue { get; set; } = string.Empty;
	public string Description { get; set; } = string.Empty;
}

internal sealed class ModuleDoc {
	public string Name { get; set; } = string.Empty;
	public string Slug { get; set; } = string.Empty;
	public string Title { get; set; } = string.Empty;
	public string Summary { get; set; } = string.Empty;
	public List<TypeDoc> Types { get; } = new();
}

internal sealed class TypeDoc {
	public string Name { get; set; } = string.Empty;
	public string DisplayName { get; set; } = string.Empty;
	public string AnchorId { get; set; } = string.Empty;
	public string Kind { get; set; } = string.Empty;
	public string Declaration { get; set; } = string.Empty;
	public string Namespace { get; set; } = string.Empty;
	public string SummaryHtml { get; set; } = string.Empty;
	public string SummaryPlain { get; set; } = string.Empty;
	public string RemarksHtml { get; set; } = string.Empty;
	public List<string> SourceFiles { get; } = new();
	public List<MemberDoc> Members { get; } = new();
}

internal sealed class MemberDoc {
	public string Kind { get; set; } = string.Empty;
	public string Name { get; set; } = string.Empty;
	public string Signature { get; set; } = string.Empty;
	public string SummaryHtml { get; set; } = string.Empty;
	public string SummaryPlain { get; set; } = string.Empty;
}

internal sealed class SearchEntry {
	public string Title { get; set; } = string.Empty;
	public string Page { get; set; } = string.Empty;
	public string Href { get; set; } = string.Empty;
	public string Summary { get; set; } = string.Empty;
}

internal readonly struct ParsedXmlDoc {
	public string SummaryHtml { get; }
	public string SummaryPlain { get; }
	public string RemarksHtml { get; }

	public ParsedXmlDoc(string summaryHtml, string summaryPlain, string remarksHtml) {
		SummaryHtml = summaryHtml;
		SummaryPlain = summaryPlain;
		RemarksHtml = remarksHtml;
	}
}
