using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework.Graphics;

namespace ZumasRevenge
{
	internal static class DesktopDisplay
	{
		public const int GameWidth = 1066;
		public const int GameHeight = 640;

		public static readonly int[][] ResolutionPresets = new int[][]
		{
			new int[] { 0, 0 },
			new int[] { 1066, 640 },
			new int[] { 1280, 720 },
			new int[] { 1600, 900 },
			new int[] { 1920, 1080 }
		};

		public static readonly string[] ResolutionLabels = new string[]
		{
			"Auto",
			"1066 x 640",
			"1280 x 720",
			"1600 x 900",
			"1920 x 1080"
		};

		private const int GWL_STYLE = -16;
		private const int WS_VISIBLE = 0x10000000;
		private const int WS_POPUP = unchecked((int)0x80000000);
		private const int WS_OVERLAPPEDWINDOW = 0x00CF0000;
		private const uint SWP_NOZORDER = 0x0004;
		private const uint SWP_FRAMECHANGED = 0x0020;
		private const uint SWP_SHOWWINDOW = 0x0040;

		[DllImport("user32.dll", SetLastError = true)]
		private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

		[DllImport("user32.dll", SetLastError = true)]
		private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

		[DllImport("user32.dll", SetLastError = true)]
		private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

		[DllImport("user32.dll")]
		private static extern bool GetWindowRect(IntPtr hWnd, out NativeRect rect);

		[StructLayout(LayoutKind.Sequential)]
		private struct NativeRect
		{
			public int Left;
			public int Top;
			public int Right;
			public int Bottom;
		}

		public static void GetMonitorSize(out int width, out int height)
		{
			DisplayMode mode = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
			width = mode.Width;
			height = mode.Height;
		}

		public static void FitAspect(int gameW, int gameH, int maxW, int maxH, out int outW, out int outH)
		{
			float gameAspect = (float)gameW / gameH;
			float maxAspect = (float)maxW / maxH;
			if (maxAspect > gameAspect)
			{
				outH = maxH;
				outW = Math.Max(1, (int)(maxH * gameAspect));
			}
			else
			{
				outW = maxW;
				outH = Math.Max(1, (int)(maxW / gameAspect));
			}
		}

		public static void ResolvePreset(int presetIndex, bool fullscreen, out int width, out int height)
		{
			if (presetIndex < 0 || presetIndex >= ResolutionPresets.Length)
			{
				presetIndex = 0;
			}
			int[] preset = ResolutionPresets[presetIndex];
			if (preset[0] <= 0 || preset[1] <= 0)
			{
				GetMonitorSize(out width, out height);
				return;
			}
			width = preset[0];
			height = preset[1];
		}

		/// <summary>
		/// Applies the window shape for the requested mode. Exclusive fullscreen is
		/// emulated with a borderless window: switching the XNA device to fullscreen
		/// leaves the swap chain at the old size on this port, which renders the game
		/// into the top-left corner. A borderless window keeps the swap chain in sync
		/// with the window size on every driver.
		/// </summary>
		public static void ClampToMonitor(ref int width, ref int height)
		{
			int monitorW;
			int monitorH;
			GetMonitorSize(out monitorW, out monitorH);
			if (width > monitorW)
			{
				width = monitorW;
			}
			if (height > monitorH)
			{
				height = monitorH;
			}
		}

		public static void ApplyWindowMode(IntPtr hwnd, int width, int height, bool borderless)
		{
			if (hwnd == IntPtr.Zero || !OperatingSystem.IsWindows())
			{
				return;
			}
			if (borderless)
			{
				SetWindowLong(hwnd, GWL_STYLE, WS_POPUP | WS_VISIBLE);
				int screenW;
				int screenH;
				GetMonitorSize(out screenW, out screenH);
				int x = (width >= screenW) ? 0 : Math.Max(0, (screenW - width) / 2);
				int y = (height >= screenH) ? 0 : Math.Max(0, (screenH - height) / 2);
				SetWindowPos(hwnd, IntPtr.Zero, x, y, width, height, SWP_NOZORDER | SWP_FRAMECHANGED | SWP_SHOWWINDOW);
				return;
			}
			SetWindowLong(hwnd, GWL_STYLE, WS_OVERLAPPEDWINDOW | WS_VISIBLE);
			SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, SWP_NOZORDER | SWP_FRAMECHANGED | SWP_SHOWWINDOW);
			CenterWindow(hwnd, width, height);
		}

		public static void CenterWindow(IntPtr hwnd, int clientWidth, int clientHeight)
		{
			int screenW;
			int screenH;
			GetMonitorSize(out screenW, out screenH);
			GetWindowRect(hwnd, out NativeRect rect);
			int frameW = (rect.Right - rect.Left) - clientWidth;
			int frameH = (rect.Bottom - rect.Top) - clientHeight;
			if (frameW < 0)
			{
				frameW = 16;
			}
			if (frameH < 0)
			{
				frameH = 39;
			}
			int outerW = clientWidth + frameW;
			int outerH = clientHeight + frameH;
			int x = Math.Max(0, (screenW - outerW) / 2);
			int y = Math.Max(0, (screenH - outerH) / 2);
			SetWindowPos(hwnd, IntPtr.Zero, x, y, outerW, outerH, SWP_NOZORDER | SWP_SHOWWINDOW);
		}
	}
}