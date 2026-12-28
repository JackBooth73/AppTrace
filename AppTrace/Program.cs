using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace AppTrace;

internal static class Program
{
	internal static string PreviewPath = "";

	internal static string PreviewDiskPath = "";

	internal static List<string> PreviewBatch = null;

	internal static bool AutoUninstall = false;

	internal static bool OpenApps = false;

	internal static bool RestartRequested = false;

	private static Action<string> _externalHandler;

	private static string _pendingExternal;

	private static Mutex _mutex;

	internal static void SetExternalHandler(Action<string> h)
	{
		_externalHandler = h;
		string pendingExternal = _pendingExternal;
		_pendingExternal = null;
		if (pendingExternal != null && h != null)
		{
			try
			{
				h(pendingExternal);
			}
			catch
			{
			}
		}
	}

	private static void DispatchExternal(string msg)
	{
		Action<string> externalHandler = _externalHandler;
		if (externalHandler != null)
		{
			try
			{
				externalHandler(msg);
				return;
			}
			catch
			{
				return;
			}
		}
		_pendingExternal = msg;
	}

	private static bool SendToExisting(string msg)
	{
		try
		{
			using NamedPipeClientStream namedPipeClientStream = new NamedPipeClientStream(".", "AppTracePipe_v1", PipeDirection.Out);
			namedPipeClientStream.Connect(800);
			using (StreamWriter streamWriter = new StreamWriter(namedPipeClientStream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
			{
				streamWriter.WriteLine(msg);
				streamWriter.Flush();
			}
			return true;
		}
		catch
		{
			return false;
		}
	}

	private static void StartPipeServer()
	{
		Thread thread = new Thread(() =>
		{
			while (true)
			{
				try
				{
					while (true)
					{
						using NamedPipeServerStream namedPipeServerStream = new NamedPipeServerStream("AppTracePipe_v1", PipeDirection.In, 1);
						namedPipeServerStream.WaitForConnection();
						using StreamReader streamReader = new StreamReader(namedPipeServerStream, Encoding.UTF8);
						string text = streamReader.ReadLine();
						if (!string.IsNullOrEmpty(text))
						{
							DispatchExternal(text);
						}
					}
				}
				catch
				{
					Thread.Sleep(400);
				}
			}
		});
		thread.IsBackground = true;
		thread.Start();
	}

	[STAThread]
	private static void Main(string[] args)
	{
		string text = "";
		for (int i = 0; i < args.Length; i++)
		{
			if (args[i] == "--preview" && i + 1 < args.Length)
			{
				text = args[i + 1].Trim().Trim('"');
			}
			else if (args[i] == "--analyze" && i + 1 < args.Length)
			{
				text = args[i + 1].Trim().Trim('"');
			}
			else if (args[i] == "--disk" && i + 1 < args.Length)
			{
				PreviewDiskPath = args[i + 1].Trim().Trim('"');
			}
			else if (args[i] == "--auto-uninstall")
			{
				AutoUninstall = true;
			}
			else if (args[i] == "--apps")
			{
				OpenApps = true;
			}
			else if (args[i] == "--preview-batch")
			{
				PreviewBatch = new List<string>();
				int j;
				for (j = i + 1; j < args.Length && !args[j].StartsWith("--"); j++)
				{
					PreviewBatch.Add(args[j].Trim().Trim('"'));
				}
				i = j - 1;
			}
		}
		if (args.Length >= 3 && args[0] == "--apply-plan")
		{
			Settings.Load();
			int exitCode = Cleaner.ApplyPlan(args[1], args[2], external: true);
			Environment.Exit(exitCode);
			return;
		}
		if (args.Length >= 3 && args[0] == "--json")
		{
			Environment.Exit(CliJson.WriteAnalysis(args[1], args[2]));
			return;
		}
		if (args.Length >= 2 && args[0] == "--json-apps")
		{
			Environment.Exit(CliJson.WriteApps(args[1]));
			return;
		}
		if (args.Length >= 3 && args[0] == "--dump")
		{
			try
			{
				AnalysisResult r = Analyzer.Analyze(args[1], null);
				StringBuilder stringBuilder = new StringBuilder(Formatter.Report(r));
				stringBuilder.AppendLine();
				stringBuilder.AppendLine("【删除计划（调试）】");
				foreach (PathEntry item in Cleaner.BuildDeletePlan(r))
				{
					if (item.IsService)
					{
						stringBuilder.AppendLine("S\t" + item.ObjectName + "\t" + item.Path);
					}
					else if (item.IsTask)
					{
						stringBuilder.AppendLine("T\t" + item.ObjectName + "\t" + item.Path);
					}
					else if (item.IsRegistry)
					{
						stringBuilder.AppendLine((item.IsRegValue ? "V\t" : "R\t") + item.Path + (item.IsRegValue ? ("\t" + item.RegValueName) : ""));
					}
					else
					{
						stringBuilder.AppendLine("F\t" + item.Path);
					}
				}
				stringBuilder.AppendLine();
				stringBuilder.AppendLine("【清单项（调试）】");
				foreach (PathEntry item2 in Cleaner.BuildDialogItems(r))
				{
					stringBuilder.AppendLine((item2.Nested ? "NESTED" : "TOP") + "\t" + item2.Kind + "\t" + item2.Path);
				}
				File.WriteAllText(args[2], stringBuilder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
				Environment.Exit(0);
				return;
			}
			catch (Exception ex)
			{
				try
				{
					File.WriteAllText(args[2], "ERROR: " + ex.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
				}
				catch
				{
				}
				Environment.Exit(1);
				return;
			}
		}
		if (args.Length >= 2 && args[0] == "--dump-apps")
		{
			try
			{
				StringBuilder stringBuilder2 = new StringBuilder();
				foreach (InstalledApp item3 in InstalledApps.Scan())
				{
					stringBuilder2.AppendLine((item3.Residual ? "RESIDUAL" : "OK") + "\t" + item3.EstimatedBytes + "\t" + item3.Name + "\t" + item3.Version + "\t" + item3.InstallLocation + "\t" + item3.ResidualReason + "\t" + item3.KeyPath + "\t" + item3.TargetPath);
				}
				File.WriteAllText(args[1], stringBuilder2.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
				Environment.Exit(0);
				return;
			}
			catch (Exception ex2)
			{
				try
				{
					File.WriteAllText(args[1], "ERROR: " + ex2.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
				}
				catch
				{
				}
				Environment.Exit(1);
				return;
			}
		}
		_mutex = new Mutex(initiallyOwned: true, "AppTrace_SingleInstance_v1", out var createdNew);
		if (!createdNew)
		{
			string msg;
			if (text != "")
			{
				msg = "ANALYZE\t" + text;
			}
			else
			{
				msg = (OpenApps ? "APPS" : "SHOW");
			}
			if (SendToExisting(msg))
			{
				return;
			}
		}
		PreviewPath = text;
		Settings.Load();
		Theme.Scale = Settings.UiScale / 100f;
		Theme.Apply(Settings.Light);
		Application.EnableVisualStyles();
		Application.SetCompatibleTextRenderingDefault(defaultValue: false);
		if (createdNew)
		{
			StartPipeServer();
		}
		do
		{
			RestartRequested = false;
			Theme.Scale = Settings.UiScale / 100f;
			Theme.Apply(Settings.Light);
			Application.Run(new MainForm());
		}
		while (RestartRequested);
	}
}
