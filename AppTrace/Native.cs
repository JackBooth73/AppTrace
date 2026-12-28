using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace AppTrace;

public static class Native
{
	[DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
	private static extern int sqlite3_open_v2(byte[] filename, out IntPtr db, int flags, IntPtr vfs);

	[DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
	private static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int nByte, out IntPtr stmt, out IntPtr tail);

	[DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
	private static extern int sqlite3_step(IntPtr stmt);

	[DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
	private static extern IntPtr sqlite3_column_text(IntPtr stmt, int col);

	[DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
	private static extern int sqlite3_column_count(IntPtr stmt);

	[DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
	private static extern int sqlite3_finalize(IntPtr stmt);

	[DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
	private static extern int sqlite3_close(IntPtr db);

	private static string Utf8Z(IntPtr p)
	{
		if (p == IntPtr.Zero)
		{
			return "";
		}
		int i;
		for (i = 0; Marshal.ReadByte(p, i) != 0; i++)
		{
		}
		if (i == 0)
		{
			return "";
		}
		byte[] array = new byte[i];
		Marshal.Copy(p, array, 0, i);
		return Encoding.UTF8.GetString(array);
	}

	public static List<string[]> Query(string dbPath, string sql)
	{
		if (sqlite3_open_v2(Encoding.UTF8.GetBytes(dbPath + "\0"), out var db, 1, IntPtr.Zero) != 0)
		{
			if (db != IntPtr.Zero)
			{
				sqlite3_close(db);
			}
			return null;
		}
		try
		{
			byte[] bytes = Encoding.UTF8.GetBytes(sql + "\0");
			if (sqlite3_prepare_v2(db, bytes, -1, out var stmt, out var _) != 0)
			{
				return null;
			}
			try
			{
				int num = sqlite3_column_count(stmt);
				List<string[]> list = new List<string[]>();
				while (sqlite3_step(stmt) == 100)
				{
					string[] array = new string[num];
					for (int i = 0; i < num; i++)
					{
						array[i] = Utf8Z(sqlite3_column_text(stmt, i));
					}
					list.Add(array);
					if (list.Count > 20000)
					{
						break;
					}
				}
				return list;
			}
			finally
			{
				sqlite3_finalize(stmt);
			}
		}
		finally
		{
			sqlite3_close(db);
		}
	}
}
