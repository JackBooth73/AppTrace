using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace AppTrace;

public static class ContextMenuIntegration
{
	private const string KeyFile = "Software\\Classes\\*\\shell\\AppTrace";

	private const string KeyDir = "Software\\Classes\\Directory\\shell\\AppTrace";

	public static void Apply(bool enable, string exePath)
	{
		try
		{
			if (enable)
			{
				using (RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\Classes\\*\\shell\\AppTrace"))
				{
					registryKey.SetValue("", "用溯净分析 / 卸载");
					registryKey.SetValue("Icon", exePath + ",0");
					using RegistryKey registryKey2 = registryKey.CreateSubKey("command");
					registryKey2.SetValue("", "\"" + exePath + "\" --analyze \"%1\"");
				}
				using RegistryKey registryKey3 = Registry.CurrentUser.CreateSubKey("Software\\Classes\\Directory\\shell\\AppTrace");
				registryKey3.SetValue("", "用溯净分析 / 卸载");
				registryKey3.SetValue("Icon", exePath + ",0");
				using RegistryKey registryKey4 = registryKey3.CreateSubKey("command");
				registryKey4.SetValue("", "\"" + exePath + "\" --analyze \"%1\"");
				return;
			}
			try
			{
				Registry.CurrentUser.DeleteSubKeyTree("Software\\Classes\\*\\shell\\AppTrace", throwOnMissingSubKey: false);
			}
			catch
			{
			}
			try
			{
				Registry.CurrentUser.DeleteSubKeyTree("Software\\Classes\\Directory\\shell\\AppTrace", throwOnMissingSubKey: false);
			}
			catch
			{
			}
		}
		catch
		{
		}
	}

	/// <summary>在「发送到」菜单中加入 / 移除「用溯净分析」快捷方式（只动当前用户的 SendTo 文件夹）。</summary>
	public static void ApplySendTo(bool enable, string exePath)
	{
		try
		{
			string text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft\\Windows\\SendTo");
			string text2 = Path.Combine(text, "用溯净分析.lnk");
			if (!enable)
			{
				if (File.Exists(text2))
				{
					File.Delete(text2);
				}
				return;
			}
			Directory.CreateDirectory(text);
			Type typeFromProgID = Type.GetTypeFromProgID("WScript.Shell");
			if (typeFromProgID == null)
			{
				return;
			}
			object obj = Activator.CreateInstance(typeFromProgID);
			try
			{
				object obj2 = typeFromProgID.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, obj, new object[1] { text2 });
				Type type = obj2.GetType();
				type.InvokeMember("TargetPath", BindingFlags.SetProperty, null, obj2, new object[1] { exePath });
				type.InvokeMember("Arguments", BindingFlags.SetProperty, null, obj2, new object[1] { "--analyze" });
				type.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, obj2, new object[1] { Path.GetDirectoryName(exePath) ?? "" });
				type.InvokeMember("IconLocation", BindingFlags.SetProperty, null, obj2, new object[1] { exePath + ",0" });
				type.InvokeMember("Description", BindingFlags.SetProperty, null, obj2, new object[1] { "用溯净 AppTrace 分析 / 卸载" });
				type.InvokeMember("Save", BindingFlags.InvokeMethod, null, obj2, null);
				Marshal.ReleaseComObject(obj2);
			}
			finally
			{
				Marshal.ReleaseComObject(obj);
			}
		}
		catch
		{
		}
	}
}