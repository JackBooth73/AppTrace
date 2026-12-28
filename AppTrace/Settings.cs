using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace AppTrace;

public static class Settings
{
	private const string KeyPath = "Software\\AppTrace";

	public static bool Light;

	public static string ThemeMode = "system";

	public static bool ContextMenu;

	public static bool MonitorDownloads = true;

	public static bool MinimizeToTray;

	public static bool SendTo;

	public static int UiScale = 100;

	public static List<string> ProtectPaths = new List<string>();

	public static List<string> ProtectProcesses = new List<string>();

	public static bool Portable;

	public static string PortableFile => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "溯净设置.ini");

	public static string DataDir
	{
		get
		{
			string root = (Portable ? AppDomain.CurrentDomain.BaseDirectory : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AppTrace"));
			string dir = Portable ? Path.Combine(root, "溯净数据") : root;
			try
			{
				Directory.CreateDirectory(dir);
			}
			catch
			{
			}
			return dir;
		}
	}

	private static void ResetDefaults()
	{
		ThemeMode = "system";
		ContextMenu = false;
		MonitorDownloads = true;
		MinimizeToTray = false;
		SendTo = false;
		UiScale = 100;
		ProtectPaths = new List<string>();
		ProtectProcesses = new List<string>();
	}

	public static bool ResolveLight()
	{
		if (ThemeMode == "light")
		{
			return true;
		}
		if (ThemeMode == "dark")
		{
			return false;
		}
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize");
			object value = ((registryKey != null) ? registryKey.GetValue("AppsUseLightTheme") : null);
			if (value is int)
			{
				return (int)value != 0;
			}
		}
		catch
		{
		}
		return false;
	}

	public static void Load()
	{
		ResetDefaults();
		Portable = false;
		try
		{
			if (File.Exists(PortableFile))
			{
				Portable = true;
				LoadFromFile(PortableFile);
			}
			else
			{
				LoadFromRegistry();
			}
		}
		catch
		{
		}
		if (ThemeMode != "light" && ThemeMode != "dark")
		{
			ThemeMode = "system";
		}
		if (UiScale < 90 || UiScale > 160)
		{
			UiScale = 100;
		}
		Light = ResolveLight();
	}

	private static void LoadFromRegistry()
	{
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\AppTrace");
			if (registryKey == null)
			{
				return;
			}
			string text = registryKey.GetValue("ThemeMode") as string;
			if (string.IsNullOrEmpty(text))
			{
				text = ((registryKey.GetValue("Theme") as string == "light") ? "light" : "dark");
			}
			ThemeMode = text;
			ContextMenu = registryKey.GetValue("ContextMenu") as string == "1";
			MonitorDownloads = registryKey.GetValue("MonitorDownloads") as string != "0";
			MinimizeToTray = registryKey.GetValue("MinimizeToTray") as string == "1";
			SendTo = registryKey.GetValue("SendTo") as string == "1";
			if (int.TryParse(registryKey.GetValue("UiScale") as string, out var result) && result >= 90 && result <= 160)
			{
				UiScale = result;
			}
			if (registryKey.GetValue("ProtectPaths") is string[] array)
			{
				foreach (string text2 in array)
				{
					if (!string.IsNullOrWhiteSpace(text2))
					{
						ProtectPaths.Add(text2.Trim());
					}
				}
			}
			if (registryKey.GetValue("ProtectProcesses") is string[] array2)
			{
				foreach (string text3 in array2)
				{
					if (!string.IsNullOrWhiteSpace(text3))
					{
						ProtectProcesses.Add(text3.Trim());
					}
				}
			}
		}
		catch
		{
		}
	}

	private static void LoadFromFile(string file)
	{
		foreach (string text in File.ReadAllLines(file, Encoding.UTF8))
		{
			string line = text.Trim();
			if (line.Length == 0 || line.StartsWith("#"))
			{
				continue;
			}
			int num = line.IndexOf('=');
			if (num <= 0)
			{
				continue;
			}
			string key = line.Substring(0, num).Trim();
			string val = line.Substring(num + 1).Trim();
			switch (key.ToLowerInvariant())
			{
			case "thememode":
			case "theme":
				ThemeMode = val.ToLowerInvariant();
				break;
			case "contextmenu":
				ContextMenu = ToBool(val);
				break;
			case "monitordownloads":
				MonitorDownloads = ToBool(val);
				break;
			case "minimizetotray":
				MinimizeToTray = ToBool(val);
				break;
			case "sendto":
				SendTo = ToBool(val);
				break;
			case "uiscale":
				int.TryParse(val, out UiScale);
				break;
			case "protectpath":
				if (val.Length > 0)
				{
					ProtectPaths.Add(val);
				}
				break;
			case "protectprocess":
				if (val.Length > 0)
				{
					ProtectProcesses.Add(val);
				}
				break;
			}
		}
	}

	private static bool ToBool(string v)
	{
		return v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase) || v.Equals("yes", StringComparison.OrdinalIgnoreCase);
	}

	private static string Serialize()
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("# 溯净 AppTrace 设置文件（可用记事本编辑）");
		stringBuilder.AppendLine("ThemeMode=" + ThemeMode);
		stringBuilder.AppendLine("ContextMenu=" + (ContextMenu ? "1" : "0"));
		stringBuilder.AppendLine("MonitorDownloads=" + (MonitorDownloads ? "1" : "0"));
		stringBuilder.AppendLine("MinimizeToTray=" + (MinimizeToTray ? "1" : "0"));
		stringBuilder.AppendLine("SendTo=" + (SendTo ? "1" : "0"));
		stringBuilder.AppendLine("UiScale=" + UiScale);
		foreach (string protectPath in ProtectPaths)
		{
			stringBuilder.AppendLine("ProtectPath=" + protectPath.Replace("\r", "").Replace("\n", ""));
		}
		foreach (string protectProcess in ProtectProcesses)
		{
			stringBuilder.AppendLine("ProtectProcess=" + protectProcess.Replace("\r", "").Replace("\n", ""));
		}
		return stringBuilder.ToString();
	}

	public static void Save()
	{
		try
		{
			if (Portable)
			{
				File.WriteAllText(PortableFile, Serialize(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
				return;
			}
			using RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\AppTrace");
			registryKey.SetValue("Theme", Light ? "light" : "dark");
			registryKey.SetValue("ThemeMode", ThemeMode);
			registryKey.SetValue("ContextMenu", ContextMenu ? "1" : "0");
			registryKey.SetValue("MonitorDownloads", MonitorDownloads ? "1" : "0");
			registryKey.SetValue("MinimizeToTray", MinimizeToTray ? "1" : "0");
			registryKey.SetValue("SendTo", SendTo ? "1" : "0");
			registryKey.SetValue("UiScale", UiScale.ToString());
			registryKey.SetValue("ProtectPaths", ProtectPaths.ToArray());
			registryKey.SetValue("ProtectProcesses", ProtectProcesses.ToArray());
		}
		catch
		{
		}
	}

	public static bool ExportTo(string file)
	{
		try
		{
			File.WriteAllText(file, Serialize(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			return true;
		}
		catch
		{
			return false;
		}
	}

	public static bool ImportFrom(string file)
	{
		try
		{
			ResetDefaults();
			LoadFromFile(file);
			if (ThemeMode != "light" && ThemeMode != "dark")
			{
				ThemeMode = "system";
			}
			if (UiScale < 90 || UiScale > 160)
			{
				UiScale = 100;
			}
			Light = ResolveLight();
			Save();
			return true;
		}
		catch
		{
			return false;
		}
	}

	public static void SetPortable(bool on)
	{
		try
		{
			if (on)
			{
				Portable = true;
				Save();
			}
			else
			{
				Portable = false;
				try
				{
					if (File.Exists(PortableFile))
					{
						File.Delete(PortableFile);
					}
				}
				catch
				{
				}
				Save();
			}
		}
		catch
		{
		}
	}
}