// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Stationeers.BuildKit.DocGenerator;

internal static class Program {
	private static int Main(string[] args) {
		if (args.Length == 0 || args.Contains("-h") || args.Contains("--help")) {
			PrintUsage();
			return args.Length == 0 ? 1 : 0;
		}

		List<string> kitDirs = ResolveTargetDirectories(args);
		if (kitDirs.Count == 0) {
			Console.Error.WriteLine("No kit directories found.");
			return 1;
		}

		string assetsDir = ResolveAssetsDirectory();
		foreach (string kitDir in kitDirs) {
			if (!Directory.Exists(kitDir)) {
				Console.Error.WriteLine($"Skipping missing directory: {kitDir}");
				continue;
			}

			KitDocSite site = KitMetadataReader.ScanKit(kitDir);
			(int pages, int types, int entries) = HtmlDocRenderer.WriteSite(site, assetsDir);
			Console.WriteLine($"Generated {site.Slug}/docs: {pages} pages, {types} public types, {entries} search entries.");
		}
		return 0;
	}

	private static List<string> ResolveTargetDirectories(string[] args) {
		List<string> targets = new();
		int idx = 0;
		while (idx < args.Length) {
			if (args[idx] == "--all") {
				string root = idx + 1 < args.Length ? args[idx + 1] : Directory.GetCurrentDirectory();
				idx += idx + 1 < args.Length ? 2 : 1;
				if (Directory.Exists(root)) {
					targets.AddRange(
						Directory.GetDirectories(root, "stationeers-*", SearchOption.TopDirectoryOnly)
							.OrderBy(d => d, StringComparer.OrdinalIgnoreCase)
					);
				}
			} else {
				targets.Add(args[idx]);
				idx++;
			}
		}
		return targets;
	}

	private static string ResolveAssetsDirectory() {
		string dir = AppContext.BaseDirectory;
		for (int i = 0; i < 5 && !string.IsNullOrEmpty(dir); i++) {
			string candidate = Path.Combine(dir, "Assets");
			if (File.Exists(Path.Combine(candidate, "style.css"))) {
				return candidate;
			}
			string sibling = Path.Combine(dir, "DocGenerator", "Assets");
			if (File.Exists(Path.Combine(sibling, "style.css"))) {
				return sibling;
			}
			dir = Path.GetDirectoryName(dir);
		}
		return Path.Combine(Directory.GetCurrentDirectory(), "stationeers-buildkit", "DocGenerator", "Assets");
	}

	private static void PrintUsage() {
		Console.WriteLine("Usage: DocGenerator <kit-dir> [<kit-dir2> ...]");
		Console.WriteLine("       DocGenerator --all [workspace-root]");
	}
}
