// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.IO;
using Stationeers.BuildKit.DocGenerator;
using Xunit;

namespace Stationeers.BuildKit.Tests;

public sealed class DocGeneratorTests {
	[Fact]
	public void XmlDocFormatter_ConvertsInlineTagsAndEscapesHtml() {
		ParsedXmlDoc parsed = XmlDocFormatter.Parse(new[] {
			"<summary>Clamps <paramref name=\"value\"/> to <c>0..1</c> via <see cref=\"T:Stationeers.ModKit.Mathf\"/> when &lt; 0.</summary>",
			"<remarks>Thread-safe.</remarks>"
		});

		Assert.Contains("<code>value</code>", parsed.SummaryHtml);
		Assert.Contains("<code>0..1</code>", parsed.SummaryHtml);
		Assert.Contains("<code>Stationeers.ModKit.Mathf</code>", parsed.SummaryHtml);
		Assert.Contains("&lt; 0.", parsed.SummaryHtml);
		Assert.Equal("Clamps value to 0..1 via Stationeers.ModKit.Mathf when < 0.", parsed.SummaryPlain);
		Assert.Equal("Thread-safe.", parsed.RemarksHtml);
		Assert.Equal("mod-lifecycle", XmlDocFormatter.Slugify("ModLifecycle"));
	}

	[Fact]
	public void CSharpDocParser_ExtractsPublicTypesEnumsAndMembersIgnoringPrivate() {
		const string code = """
		namespace Stationeers.SampleKit;

		/// <summary>Sample status mode.</summary>
		public enum SampleMode {
			/// <summary>Idle mode.</summary>
			Idle = 0,
			/// <summary>Running mode.</summary>
			Active = 1
		}

		internal static class HiddenHelper {
			public static void Ignored() { }
		}

		/// <summary>Public service with brace string literals.</summary>
		public sealed class SampleService {
			private int _hidden;

			/// <summary>Formats braces safely.</summary>
			public string Format(
				string input,
				int maxLen = 16
			) {
				string dummy = "{ not a real brace }";
				return dummy + input;
			}

			/// <summary>Current enabled state.</summary>
			public bool Enabled { get; set; }
		}
		""";

		List<TypeDoc> types = CSharpDocParser.ParseFile(code, "src/Core/SampleService.cs");

		Assert.Equal(2, types.Count);
		Assert.Equal("SampleMode", types[0].DisplayName);
		Assert.Equal("enum", types[0].Kind);
		Assert.Equal(2, types[0].Members.Count);
		Assert.Equal("Idle = 0", types[0].Members[0].Signature);

		Assert.Equal("SampleService", types[1].DisplayName);
		Assert.Equal(2, types[1].Members.Count);
		Assert.Equal("Method", types[1].Members[0].Kind);
		Assert.Contains("Format( string input, int maxLen = 16 )", types[1].Members[0].Signature);
		Assert.Equal("Property", types[1].Members[1].Kind);
		Assert.Equal("public bool Enabled { get; set; }", types[1].Members[1].Signature);
	}

	[Fact]
	public void EndToEnd_MergesPartialsWritesAccessibleHtmlAndRemovesStalePages() {
		string tempDir = Path.Combine(Path.GetTempPath(), $"DocGenTest_{Guid.NewGuid():N}");
		try {
			Directory.CreateDirectory(Path.Combine(tempDir, "src", "Core"));
			Directory.CreateDirectory(Path.Combine(tempDir, "docs"));
			File.WriteAllText(Path.Combine(tempDir, "docs", "obsolete-page.html"), "old");

			File.WriteAllText(Path.Combine(tempDir, "README.md"), "# Sample Kit\n\nShared sample helpers.\n\n## Usage\n\nImport `SampleKit.props`.\n");
			File.WriteAllText(Path.Combine(tempDir, "SampleKit.props"), "<Project><PropertyGroup><StationeersSampleFlag>true</StationeersSampleFlag></PropertyGroup></Project>");
			File.WriteAllText(Path.Combine(tempDir, "src", "Core", "Widget.cs"), "namespace Stationeers.Sample;\n/// <summary>Widget part A.</summary>\npublic partial class Widget {\n\t/// <summary>Runs A.</summary>\n\tpublic void RunA() { }\n}\n");
			File.WriteAllText(Path.Combine(tempDir, "src", "Core", "Widget.Extra.cs"), "namespace Stationeers.Sample;\npublic partial class Widget {\n\t/// <summary>Runs B.</summary>\n\tpublic void RunB() { }\n}\n");

			KitDocSite site = KitMetadataReader.ScanKit(tempDir);
			string assetsDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "DocGenerator", "Assets"));
			(int pages, int types, int entries) = HtmlDocRenderer.WriteSite(site, assetsDir);

			Assert.Equal(2, pages);
			Assert.Equal(1, types);
			Assert.True(entries >= 4);
			Assert.False(File.Exists(Path.Combine(tempDir, "docs", "obsolete-page.html")));

			string indexHtml = File.ReadAllText(Path.Combine(tempDir, "docs", "index.html"));
			Assert.Contains("lang=\"en-GB\"", indexHtml);
			Assert.Contains("<h1 id=\"main-content\" tabindex=\"-1\">Sample Kit</h1>", indexHtml);
			Assert.Contains("StationeersSampleFlag", indexHtml);

			string coreHtml = File.ReadAllText(Path.Combine(tempDir, "docs", "core.html"));
			Assert.Contains("RunA", coreHtml);
			Assert.Contains("RunB", coreHtml);
			Assert.Contains("src/Core/Widget.cs, src/Core/Widget.Extra.cs", coreHtml);
		} finally {
			if (Directory.Exists(tempDir)) {
				Directory.Delete(tempDir, recursive: true);
			}
		}
	}
}
