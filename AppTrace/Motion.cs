using System.Runtime.InteropServices;

namespace AppTrace;

internal static class Motion
{
	private const uint GetClientAreaAnimation = 0x1042;

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool SystemParametersInfo(uint action, uint parameter, [MarshalAs(UnmanagedType.Bool)] out bool value, uint flags);

	public static readonly bool Enabled = ReadAnimationSetting();

	private static bool ReadAnimationSetting()
	{
		try
		{
			return !SystemParametersInfo(GetClientAreaAnimation, 0, out bool enabled, 0) || enabled;
		}
		catch
		{
			return true;
		}
	}

	public static float EaseOutCubic(float progress)
	{
		float inverse = 1f - progress;
		return 1f - inverse * inverse * inverse;
	}
}
