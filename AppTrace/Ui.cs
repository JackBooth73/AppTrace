using System.Drawing;
using System.Windows.Forms;

namespace AppTrace;

public static class Ui
{
	public static Color KindColor(string kind)
	{
		switch (kind)
		{
		case "程序本体":
		case "文件":
		case "所选文件夹":
			return Theme.BlueChip;
		case "安装目录":
			return Color.FromArgb(40, 92, 200);
		case "用户数据":
			return Theme.Purple;
		case "缓存":
			return Theme.Orange;
		case "快捷方式":
		case "开始菜单":
		case "开始菜单文件夹":
			return Theme.Teal;
		case "开机启动项":
		case "开机自启":
			return Color.FromArgb(196, 122, 34);
		case "右键菜单":
			return Color.FromArgb(188, 92, 132);
		case "卸载信息":
		case "注册表配置":
		case "App Paths":
			return Theme.Pink;
		case "系统服务":
			return Color.FromArgb(150, 96, 210);
		case "计划任务":
			return Color.FromArgb(40, 132, 176);
		default:
			return Theme.ChipGray;
		}
	}

	public static void Info(IWin32Window owner, string title, string summary, string details)
	{
		using InfoDialog infoDialog = new InfoDialog(title, summary, details);
		infoDialog.ShowDialog(owner);
	}
}
