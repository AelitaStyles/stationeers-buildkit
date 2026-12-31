// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Stationeers.BuildKit.DocGenerator;

internal static class KitMetadataReader {
	public static KitDocSite ScanKit(string kitDir) {
		string fullDir = Path.GetFullPath(kitDir);
		string slug = Path.GetFileName(fullDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

		KitDocSite site = new() {
			KitDir = fullDir,
			Slug = slug,
			Title = FormatDefaultTitle(slug)
		};

		ReadReadme(fullDir, site);
		PropsMetadataReader.ReadPropsMetadata(fullDir, site);
		ScanSourceModules(fullDir, site);
		return site;
	}

	private static void ReadReadme(string kitDir, KitDocSite site) {
		string readmePath = Path.Combine(kitDir, "README.md");
		if (!File.Exists(readmePath)) {
			return;
		}

		string[] lines = File.ReadAllLines(readmePath);
		int index = ExtractHeadingAndLead(lines, site);
		StringBuilder body = new();
		for (int i = index; i < lines.Length; i++) {
			body.AppendLine(lines[i]);
		}
		site.ReadmeBodyMarkdown = body.ToString().Trim();
	}

	private static int ExtractHeadingAndLead(string[] lines, KitDocSite site) {
		bool foundH1 = false;
		StringBuilder lead = new();

		for (int i = 0; i < lines.Length; i++) {
			string trimmed = lines[i].Trim();
			if (!foundH1) {
				if (trimmed.StartsWith("# ", StringComparison.Ordinal)) {
					site.Title = CleanTitle(trimmed.Substring(2).Trim(), site.Slug);
					foundH1 = true;
				}
				continue;
			}

			if (trimmed.StartsWith("##", StringComparison.Ordinal)) {
				site.Lead = lead.ToString().Trim();
				return i;
			}
			if (trimmed.Length == 0) {
				if (lead.Length > 0) {
					site.Lead = lead.ToString().Trim();
					return i + 1;
				}
				continue;
			}

			if (lead.Length > 0) lead.Append(' ');
			lead.Append(trimmed);
		}

		site.Lead = lead.ToString().Trim();
		return lines.Length;
	}

	private static void ScanSourceModules(string kitDir, KitDocSite site) {
		string srcDir = Path.Combine(kitDir, "src");
		if (!Directory.Exists(srcDir)) {
			return;
		}

		string[] files = Directory.GetFiles(srcDir, "*.cs", SearchOption.AllDirectories)
			.Where(f => !f.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase))
			.OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
			.ToArray();

		Dictionary<string, List<TypeDoc>> typesByModule = new(StringComparer.OrdinalIgnoreCase);

		foreach (string file in files) {
			string rel = Path.GetRelativePath(kitDir, file).Replace('\\', '/');
			string moduleName = ResolveModuleName(rel, site.Slug);
			List<TypeDoc> parsed = CSharpDocParser.ParseFile(File.ReadAllText(file), rel);
			if (parsed.Count == 0) continue;

			if (!typesByModule.TryGetValue(moduleName, out List<TypeDoc> bucket)) {
				bucket = new List<TypeDoc>();
				typesByModule[moduleName] = bucket;
			}
			bucket.AddRange(parsed);
		}

		foreach (KeyValuePair<string, List<TypeDoc>> kvp in OrderModules(typesByModule)) {
			List<TypeDoc> merged = MergePartialTypes(kvp.Value);
			if (merged.Count == 0) continue;

			ModuleDoc module = new() {
				Name = kvp.Key,
				Slug = XmlDocFormatter.Slugify(kvp.Key),
				Title = FormatModuleTitle(kvp.Key),
				Summary = $"Public API types in {kvp.Key} ({merged.Count} {(merged.Count == 1 ? "type" : "types")})."
			};
			module.Types.AddRange(merged);
			site.Modules.Add(module);
		}
	}

	private static string ResolveModuleName(string relativePath, string kitSlug) {
		string[] parts = relativePath.Split('/');
		if (parts.Length >= 3 && parts[0].Equals("src", StringComparison.OrdinalIgnoreCase)) {
			return parts[1];
		}
		if (kitSlug.Contains("testkit", StringComparison.OrdinalIgnoreCase)) return "Stubs";
		if (kitSlug.Contains("compiler", StringComparison.OrdinalIgnoreCase)) return "Compiler";
		return "API";
	}

	private static IEnumerable<KeyValuePair<string, List<TypeDoc>>> OrderModules(Dictionary<string, List<TypeDoc>> map) =>
		map.OrderBy(kvp => kvp.Key.Equals("Core", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
			.ThenBy(kvp => kvp.Key, StringComparer.OrdinalIgnoreCase);

	private static List<TypeDoc> MergePartialTypes(List<TypeDoc> rawTypes) {
		Dictionary<string, TypeDoc> merged = new(StringComparer.Ordinal);
		foreach (TypeDoc t in rawTypes) {
			string key = $"{t.Namespace}.{t.DisplayName}";
			if (!merged.TryGetValue(key, out TypeDoc existing)) {
				merged[key] = t;
				continue;
			}
			MergeTypeInto(existing, t);
		}

		List<TypeDoc> sorted = merged.Values
			.OrderBy(t => t.DisplayName, StringComparer.Ordinal)
			.ToList();

		EnsureUniqueAnchors(sorted);
		return sorted;
	}

	private static void MergeTypeInto(TypeDoc existing, TypeDoc incoming) {
		if (string.IsNullOrEmpty(existing.SummaryHtml) && !string.IsNullOrEmpty(incoming.SummaryHtml)) {
			existing.SummaryHtml = incoming.SummaryHtml;
			existing.SummaryPlain = incoming.SummaryPlain;
		}
		if (string.IsNullOrEmpty(existing.RemarksHtml) && !string.IsNullOrEmpty(incoming.RemarksHtml)) {
			existing.RemarksHtml = incoming.RemarksHtml;
		}
		foreach (string src in incoming.SourceFiles.Where(s => !existing.SourceFiles.Contains(s))) {
			existing.SourceFiles.Add(src);
		}
		existing.Members.AddRange(incoming.Members);
	}

	private static void EnsureUniqueAnchors(List<TypeDoc> types) {
		HashSet<string> used = new(StringComparer.Ordinal);
		foreach (TypeDoc t in types) {
			string baseId = t.AnchorId;
			string candidate = baseId;
			int n = 2;
			while (!used.Add(candidate)) {
				candidate = $"{baseId}-{n++}";
			}
			t.AnchorId = candidate;
		}
	}

	private static string CleanTitle(string rawTitle, string slug) {
		string clean = rawTitle.Replace("`", string.Empty).Trim();
		int paren = clean.IndexOf(" (Stationeers.", StringComparison.Ordinal);
		if (paren > 0 && clean.EndsWith(')')) {
			clean = clean.Substring(0, paren).Trim();
		}
		if (clean.Equals(slug, StringComparison.OrdinalIgnoreCase)) {
			return FormatDefaultTitle(slug);
		}
		return clean;
	}

	private static string FormatDefaultTitle(string slug) {
		string[] words = slug.Split('-', StringSplitOptions.RemoveEmptyEntries);
		for (int i = 0; i < words.Length; i++) {
			words[i] = words[i].ToLowerInvariant() switch {
				"modkit" => "Mod Kit",
				"prefabkit" => "Prefab Kit",
				"uikit" => "UI Kit",
				"screenkit" => "Screen Kit",
				"mediakit" => "Media Kit",
				"tradekit" => "Trade Kit",
				"sensorykit" => "Sensory Kit",
				"buildkit" => "Build Kit",
				"testkit" => "Test Kit",
				_ => char.ToUpperInvariant(words[i][0]) + words[i].Substring(1)
			};
		}
		return string.Join(" ", words);
	}

	private static string FormatModuleTitle(string folderName) => folderName switch {
		"Vm" => "Reference VM",
		"UI" => "UI",
		"Http" => "HTTP",
		"LogicUnits" => "Logic Units",
		_ => folderName
	};
}
