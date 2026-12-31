// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Stationeers.BuildKit.DocGenerator;

internal static class PropsMetadataReader {
	private static readonly Regex PropsCommentFlagRegex = new(
		@"<([A-Za-z][A-Za-z0-9_]+)>([^<]+)</\1>\s*(?:\(([^)]+)\))?",
		RegexOptions.Compiled,
		TimeSpan.FromSeconds(2)
	);

	public static void ReadPropsMetadata(string kitDir, KitDocSite site) {
		string[] propsFiles = Directory.GetFiles(kitDir, "*.props", SearchOption.TopDirectoryOnly)
			.Where(p => !Path.GetFileName(p).Equals("Directory.Build.props", StringComparison.OrdinalIgnoreCase))
			.OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
			.ToArray();

		if (propsFiles.Length == 0) {
			return;
		}

		site.PropsFileName = Path.GetFileName(propsFiles[0]);
		Dictionary<string, PropsFlagDoc> flagsByName = new(StringComparer.Ordinal);

		foreach (string propsFile in propsFiles) {
			ExtractPropsFlags(propsFile, flagsByName);
		}

		foreach (PropsFlagDoc flag in flagsByName.Values.OrderBy(f => f.Name, StringComparer.Ordinal)) {
			site.PropsFlags.Add(flag);
		}
	}

	private static void ExtractPropsFlags(string propsFile, Dictionary<string, PropsFlagDoc> flags) {
		string fileName = Path.GetFileName(propsFile);
		string text = File.ReadAllText(propsFile);
		ExtractCommentFlags(text, fileName, flags);
		ExtractXmlPropertyFlags(text, fileName, flags);
	}

	private static void ExtractCommentFlags(string text, string fileName, Dictionary<string, PropsFlagDoc> flags) {
		foreach (GroupCollection groups in PropsCommentFlagRegex.Matches(text).Select(m => m.Groups)) {
			string name = groups[1].Value;
			if (!IsKitFlagName(name) || flags.ContainsKey(name)) {
				continue;
			}
			string val = groups[2].Value.Trim();
			string note = groups[3].Success ? groups[3].Value.Trim() : string.Empty;
			flags[name] = new PropsFlagDoc {
				Name = name,
				DefaultValue = note.Length > 0 ? note : val,
				Description = $"Optional MSBuild property in {fileName}."
			};
		}
	}

	private static void ExtractXmlPropertyFlags(string text, string fileName, Dictionary<string, PropsFlagDoc> flags) {
		try {
			XDocument doc = XDocument.Parse(text);
			IEnumerable<XElement> props = doc.Descendants()
				.Where(e => e.Parent?.Name.LocalName == "PropertyGroup" && IsKitFlagName(e.Name.LocalName));
			foreach (XElement prop in props) {
				string name = prop.Name.LocalName;
				if (!flags.TryGetValue(name, out PropsFlagDoc existing)) {
					flags[name] = new PropsFlagDoc {
						Name = name,
						DefaultValue = prop.Value.Trim(),
						Description = $"Default property declared in {fileName}."
					};
				} else if (string.IsNullOrEmpty(existing.DefaultValue)) {
					existing.DefaultValue = prop.Value.Trim();
				}
			}
		} catch {
			// Best-effort XML parse for optional props metadata.
		}
	}

	private static bool IsKitFlagName(string name) =>
		name.StartsWith("Stationeers", StringComparison.Ordinal)
		|| name.StartsWith("TestKit", StringComparison.Ordinal);
}
