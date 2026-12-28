using System.Drawing;

namespace AppTrace;

public static class Theme
{
	public static bool Light = false;

	public static float Scale = 1f;

	public static Font F(string family, float size, FontStyle style = FontStyle.Regular)
	{
		return new Font(family, size * Scale, style);
	}

	public static Color Bg = Color.FromArgb(15, 18, 24);

	public static Color Surface = Color.FromArgb(21, 26, 34);

	public static Color SurfaceHover = Color.FromArgb(39, 48, 61);

	public static Color Surface2 = Color.FromArgb(28, 35, 46);

	public static Color Border = Color.FromArgb(48, 58, 72);

	public static Color Line = Color.FromArgb(30, 255, 255, 255);

	public static Color Accent = Color.FromArgb(105, 164, 255);

	public static Color AccentDim = Color.FromArgb(170, 202, 255);

	public static Color Primary = Color.FromArgb(39, 105, 210);

	public static Color PrimaryHover = Color.FromArgb(30, 91, 190);

	public static Color Danger = Color.FromArgb(199, 48, 65);

	public static Color DangerHover = Color.FromArgb(177, 39, 55);

	public static Color Text = Color.FromArgb(240, 243, 250);

	public static Color SubText = Color.FromArgb(167, 178, 194);

	public static Color Muted = Color.FromArgb(126, 138, 154);

	public static Color Green = Color.FromArgb(64, 214, 140);

	public static Color Red = Color.FromArgb(255, 82, 92);

	public static Color RedHover = Color.FromArgb(255, 108, 116);

	public static Color Orange = Color.FromArgb(255, 172, 70);

	public static Color Purple = Color.FromArgb(170, 138, 255);

	public static Color Teal = Color.FromArgb(64, 205, 196);

	public static Color Pink = Color.FromArgb(255, 126, 180);

	public static Color BlueChip = Color.FromArgb(72, 142, 255);

	public static Color BottomBg = Color.FromArgb(17, 21, 28);

	public static Color StrongText = Color.FromArgb(226, 232, 244);

	public static Color NestedText = Color.FromArgb(182, 192, 212);

	public static Color Link = Color.FromArgb(144, 184, 255);

	public static Color DropFill = Color.FromArgb(28, 40, 64);

	public static Color DropActive = Color.FromArgb(44, 86, 150);

	public static Color DropBorder = Color.FromArgb(110, 150, 220);

	public static Color ChipGray = Color.FromArgb(98, 108, 134);

	public static Color InputBg = Color.FromArgb(23, 29, 38);

	public static Color ButtonHover = Color.FromArgb(39, 48, 61);

	public static Color ScrollTrack = Color.FromArgb(12, 255, 255, 255);

	public static Color FieldBg = Color.FromArgb(28, 35, 46);

	public static void Apply(bool light)
	{
		Light = light;
		Primary = Color.FromArgb(39, 105, 210);
		PrimaryHover = Color.FromArgb(30, 91, 190);
		Danger = Color.FromArgb(199, 48, 65);
		DangerHover = Color.FromArgb(177, 39, 55);
		if (!light)
		{
			Bg = Color.FromArgb(15, 18, 24);
			Surface = Color.FromArgb(21, 26, 34);
			SurfaceHover = Color.FromArgb(39, 48, 61);
			Surface2 = Color.FromArgb(28, 35, 46);
			Border = Color.FromArgb(48, 58, 72);
			Line = Color.FromArgb(30, 255, 255, 255);
			Accent = Color.FromArgb(105, 164, 255);
			AccentDim = Color.FromArgb(170, 202, 255);
			Text = Color.FromArgb(240, 243, 250);
			SubText = Color.FromArgb(167, 178, 194);
			Muted = Color.FromArgb(126, 138, 154);
			Green = Color.FromArgb(64, 214, 140);
			Red = Color.FromArgb(255, 82, 92);
			RedHover = Color.FromArgb(255, 108, 116);
			Orange = Color.FromArgb(255, 172, 70);
			Purple = Color.FromArgb(170, 138, 255);
			Teal = Color.FromArgb(64, 205, 196);
			Pink = Color.FromArgb(255, 126, 180);
			BlueChip = Color.FromArgb(72, 142, 255);
			BottomBg = Color.FromArgb(17, 21, 28);
			StrongText = Color.FromArgb(226, 232, 244);
			NestedText = Color.FromArgb(182, 192, 212);
			Link = Color.FromArgb(144, 184, 255);
			DropFill = Color.FromArgb(28, 40, 64);
			DropActive = Color.FromArgb(44, 86, 150);
			DropBorder = Color.FromArgb(110, 150, 220);
			ChipGray = Color.FromArgb(98, 108, 134);
			InputBg = Color.FromArgb(23, 29, 38);
			ButtonHover = Color.FromArgb(39, 48, 61);
			ScrollTrack = Color.FromArgb(12, 255, 255, 255);
			FieldBg = Color.FromArgb(28, 35, 46);
		}
		else
		{
			Bg = Color.FromArgb(244, 246, 249);
			Surface = Color.FromArgb(255, 255, 255);
			SurfaceHover = Color.FromArgb(239, 244, 250);
			Surface2 = Color.FromArgb(239, 242, 246);
			Border = Color.FromArgb(220, 226, 234);
			Line = Color.FromArgb(34, 30, 60, 110);
			Accent = Color.FromArgb(40, 120, 240);
			AccentDim = Color.FromArgb(32, 103, 216);
			Text = Color.FromArgb(29, 38, 50);
			SubText = Color.FromArgb(82, 96, 114);
			Muted = Color.FromArgb(122, 136, 152);
			Green = Color.FromArgb(24, 168, 100);
			Red = Color.FromArgb(255, 69, 58);
			RedHover = Color.FromArgb(255, 92, 82);
			Orange = Color.FromArgb(255, 149, 0);
			Purple = Color.FromArgb(140, 100, 255);
			Teal = Color.FromArgb(0, 172, 172);
			Pink = Color.FromArgb(236, 82, 140);
			BlueChip = Color.FromArgb(0, 122, 255);
			BottomBg = Color.FromArgb(247, 248, 250);
			StrongText = Color.FromArgb(48, 56, 74);
			NestedText = Color.FromArgb(105, 116, 138);
			Link = Color.FromArgb(0, 102, 224);
			DropFill = Color.FromArgb(250, 252, 255);
			DropActive = Color.FromArgb(224, 238, 255);
			DropBorder = Color.FromArgb(140, 170, 220);
			ChipGray = Color.FromArgb(128, 138, 158);
			InputBg = Color.FromArgb(247, 249, 252);
			ButtonHover = Color.FromArgb(229, 235, 243);
			ScrollTrack = Color.FromArgb(20, 30, 60, 110);
			FieldBg = Color.FromArgb(250, 251, 253);
		}
	}
}
