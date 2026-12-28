using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace AppTrace;

/// <summary>命令行 JSON 输出：--json &lt;目标&gt; &lt;输出文件&gt; / --json-apps &lt;输出文件&gt;。</summary>
public static class CliJson
{
	private static string E(string s)
	{
		if (s == null)
		{
			return "\"\"";
		}
		StringBuilder stringBuilder = new StringBuilder("\"");
		foreach (char c in s)
		{
			switch (c)
			{
			case '"':
				stringBuilder.Append("\\\"");
				break;
			case '\\':
				stringBuilder.Append("\\\\");
				break;
			case '\n':
				stringBuilder.Append("\\n");
				break;
			case '\r':
				stringBuilder.Append("\\r");
				break;
			case '\t':
				stringBuilder.Append("\\t");
				break;
			default:
				if (c < ' ')
				{
					stringBuilder.Append("\\u").Append(((int)c).ToString("x4"));
				}
				else
				{
					stringBuilder.Append(c);
				}
				break;
			}
		}
		stringBuilder.Append('"');
		return stringBuilder.ToString();
	}

	private static string N(long v)
	{
		return v.ToString(CultureInfo.InvariantCulture);
	}

	public static string AnalysisJson(AnalysisResult r)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("{\n");
		stringBuilder.Append("  \"tool\": \"溯净 AppTrace\",\n");
		stringBuilder.Append("  \"generatedAt\": ").Append(E(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"))).Append(",\n");
		stringBuilder.Append("  \"inputPath\": ").Append(E(r.InputPath)).Append(",\n");
		stringBuilder.Append("  \"resolvedPath\": ").Append(E(r.ResolvedPath)).Append(",\n");
		stringBuilder.Append("  \"isDir\": ").Append(r.IsDir ? "true" : "false").Append(",\n");
		stringBuilder.Append("  \"displayName\": ").Append(E(r.DisplayName)).Append(",\n");
		stringBuilder.Append("  \"category\": ").Append(E(r.Category)).Append(",\n");
		stringBuilder.Append("  \"version\": ").Append(E(r.VersionText)).Append(",\n");
		stringBuilder.Append("  \"publisher\": ").Append(E(r.Publisher)).Append(",\n");
		stringBuilder.Append("  \"totalBytes\": ").Append(N(r.TotalBytes)).Append(",\n");
		stringBuilder.Append("  \"fileSize\": ").Append(N(r.FileSize)).Append(",\n");
		stringBuilder.Append("  \"sha256\": ").Append(E(r.FileSha256)).Append(",\n");
		stringBuilder.Append("  \"elapsedSeconds\": ").Append(r.ElapsedSeconds.ToString("0.00", CultureInfo.InvariantCulture)).Append(",\n");
		stringBuilder.Append("  \"systemProtected\": ").Append(r.SystemProtected ? "true" : "false").Append(",\n");
		stringBuilder.Append("  \"signature\": {\n");
		stringBuilder.Append("    \"signed\": ").Append(r.SigSigned ? "true" : "false").Append(",\n");
		stringBuilder.Append("    \"trusted\": ").Append(r.SigTrusted ? "true" : "false").Append(",\n");
		stringBuilder.Append("    \"signer\": ").Append(E(r.SigSigner)).Append(",\n");
		stringBuilder.Append("    \"issuer\": ").Append(E(r.SigIssuer)).Append(",\n");
		stringBuilder.Append("    \"validFrom\": ").Append(E(r.SigValidFrom)).Append(",\n");
		stringBuilder.Append("    \"validTo\": ").Append(E(r.SigValidTo)).Append(",\n");
		stringBuilder.Append("    \"note\": ").Append(E(r.SigNote)).Append("\n");
		stringBuilder.Append("  },\n");
		stringBuilder.Append("  \"advice\": { \"level\": ").Append(E(r.TopAdvice.ToString())).Append(", \"label\": ").Append(E(DeletionAdvisor.Label(r.TopAdvice))).Append(", \"reason\": ").Append(E(r.TopAdviceReason)).Append(" },\n");
		stringBuilder.Append("  \"downloads\": [");
		for (int i = 0; i < r.Downloads.Count; i++)
		{
			DownloadInfo downloadInfo = r.Downloads[i];
			stringBuilder.Append((i == 0) ? "\n" : ",\n");
			stringBuilder.Append("    { \"url\": ").Append(E(downloadInfo.Url)).Append(", \"page\": ").Append(E(downloadInfo.Page)).Append(", \"referrer\": ").Append(E(downloadInfo.Referrer)).Append(", \"source\": ").Append(E(downloadInfo.Source)).Append(", \"time\": ").Append(E(downloadInfo.Time)).Append(" }");
		}
		stringBuilder.Append((r.Downloads.Count > 0) ? "\n  ],\n" : "],\n");
		stringBuilder.Append("  \"entries\": [");
		for (int j = 0; j < r.Entries.Count; j++)
		{
			PathEntry pathEntry = r.Entries[j];
			stringBuilder.Append((j == 0) ? "\n" : ",\n");
			stringBuilder.Append("    { \"kind\": ").Append(E(pathEntry.Kind)).Append(", \"path\": ").Append(E(pathEntry.Path)).Append(", \"exists\": ").Append(pathEntry.Exists ? "true" : "false").Append(", \"isDir\": ").Append(pathEntry.IsDir ? "true" : "false").Append(", \"bytes\": ").Append(N(pathEntry.Bytes)).Append(", \"deletable\": ").Append(pathEntry.Deletable ? "true" : "false").Append(", \"advice\": ").Append(E(DeletionAdvisor.Label(pathEntry.Advice))).Append(", \"adviceReason\": ").Append(E(pathEntry.AdviceReason)).Append(", \"note\": ").Append(E(pathEntry.Note)).Append(" }");
		}
		stringBuilder.Append((r.Entries.Count > 0) ? "\n  ],\n" : "],\n");
		stringBuilder.Append("  \"registryEntries\": [");
		for (int k = 0; k < r.RegEntries.Count; k++)
		{
			PathEntry pathEntry2 = r.RegEntries[k];
			stringBuilder.Append((k == 0) ? "\n" : ",\n");
			stringBuilder.Append("    { \"kind\": ").Append(E(pathEntry2.Kind)).Append(", \"path\": ").Append(E(pathEntry2.Path)).Append(", \"valueName\": ").Append(E(pathEntry2.RegValueName)).Append(", \"isService\": ").Append(pathEntry2.IsService ? "true" : "false").Append(", \"isTask\": ").Append(pathEntry2.IsTask ? "true" : "false").Append(", \"note\": ").Append(E(pathEntry2.Note)).Append(" }");
		}
		stringBuilder.Append((r.RegEntries.Count > 0) ? "\n  ],\n" : "],\n");
		stringBuilder.Append("  \"footprint\": [");
		for (int l = 0; l < r.Footprint.Count; l++)
		{
			FootprintItem footprintItem = r.Footprint[l];
			stringBuilder.Append((l == 0) ? "\n" : ",\n");
			stringBuilder.Append("    { \"kind\": ").Append(E(footprintItem.Kind)).Append(", \"name\": ").Append(E(footprintItem.Name)).Append(", \"detail\": ").Append(E(footprintItem.Detail)).Append(", \"target\": ").Append(E(footprintItem.Target)).Append(" }");
		}
		stringBuilder.Append((r.Footprint.Count > 0) ? "\n  ],\n" : "],\n");
		stringBuilder.Append("  \"timeline\": [");
		for (int m = 0; m < r.Timeline.Count; m++)
		{
			TimelineEvent timelineEvent = r.Timeline[m];
			stringBuilder.Append((m == 0) ? "\n" : ",\n");
			stringBuilder.Append("    { \"time\": ").Append(E(timelineEvent.TimeText)).Append(", \"label\": ").Append(E(timelineEvent.Label)).Append(" }");
		}
		stringBuilder.Append((r.Timeline.Count > 0) ? "\n  ],\n" : "],\n");
		stringBuilder.Append("  \"lockers\": [");
		for (int n = 0; n < r.Lockers.Count; n++)
		{
			stringBuilder.Append((n == 0) ? "" : ", ").Append(E(r.Lockers[n]));
		}
		stringBuilder.Append("],\n  \"duplicates\": [");
		for (int num = 0; num < r.Duplicates.Count; num++)
		{
			stringBuilder.Append((num == 0) ? "" : ", ").Append(E(r.Duplicates[num]));
		}
		stringBuilder.Append("]\n}\n");
		return stringBuilder.ToString();
	}

	public static int WriteAnalysis(string target, string outFile)
	{
		try
		{
			AnalysisResult r = Analyzer.Analyze(target, null);
			File.WriteAllText(outFile, AnalysisJson(r), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			return 0;
		}
		catch (Exception ex)
		{
			try
			{
				File.WriteAllText(outFile, "{\n  \"error\": " + E(ex.Message) + "\n}\n", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			}
			catch
			{
			}
			return 1;
		}
	}

	public static int WriteApps(string outFile)
	{
		try
		{
			List<InstalledApp> list = InstalledApps.Scan();
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.Append("{\n  \"tool\": \"溯净 AppTrace\",\n  \"generatedAt\": ").Append(E(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"))).Append(",\n  \"count\": ").Append(list.Count).Append(",\n  \"apps\": [");
			for (int i = 0; i < list.Count; i++)
			{
				InstalledApp installedApp = list[i];
				stringBuilder.Append((i == 0) ? "\n" : ",\n");
				stringBuilder.Append("    { \"name\": ").Append(E(installedApp.Name)).Append(", \"version\": ").Append(E(installedApp.Version)).Append(", \"publisher\": ").Append(E(installedApp.Publisher)).Append(", \"installDate\": ").Append(E(installedApp.InstallDate)).Append(", \"estimatedBytes\": ").Append(N(installedApp.EstimatedBytes)).Append(", \"installLocation\": ").Append(E(installedApp.InstallLocation)).Append(", \"keyPath\": ").Append(E(installedApp.KeyPath)).Append(", \"residual\": ").Append(installedApp.Residual ? "true" : "false").Append(", \"residualReason\": ").Append(E(installedApp.ResidualReason)).Append(" }");
			}
			stringBuilder.Append((list.Count > 0) ? "\n  ]\n}\n" : "]\n}\n");
			File.WriteAllText(outFile, stringBuilder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			return 0;
		}
		catch (Exception ex)
		{
			try
			{
				File.WriteAllText(outFile, "{\n  \"error\": " + E(ex.Message) + "\n}\n", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			}
			catch
			{
			}
			return 1;
		}
	}
}