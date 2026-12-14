using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace NvpwrControlBlackwell;

internal static class DriverResolver
{
	private sealed class Section
	{
		public string Name = "";

		public int VirtualAddress;

		public int VirtualSize;

		public int RawPointer;

		public int RawSize;

		public uint Characteristics;
	}

	private const long Known61714TransportRva = 3737488L;

	private const string Known61714ImplSha = "ff1527cea533c75f89033f7c0d9cdbaa6ec84bcac26c1db082227d68efd6a16e";

	private const string Known61714KmdSha = "101ae659a3cbaec04a749559cf227c87e9b5d310d5c8308c0dc1cf3fb9b037f6";

	private static readonly string TransportPattern = "40 53 55 56 57 41 ?? 41 56 41 57 48 81 EC ?? 00 00 00 48 8B 05 ?? ?? ?? ?? 48 33 C4 48 89 84 24 ?? 00 00 00 4D 8B F1 41 8B E8 48 8B F2 8B F9 8B 05 ?? ?? ?? ?? C1 E8 0D";

	private static string CachePath => ResolverStateStore.CacheFile("driver-resolver-cache.txt");

	public static DriverResolution Resolve(string implPath, string implSha, string kmdSha, string deviceKey)
	{
		DriverResolution driverResolution = new DriverResolution();
		driverResolution.ImplSha256 = implSha ?? "";
		driverResolution.KmdSha256 = kmdSha ?? "";
		driverResolution.DeviceKey = deviceKey ?? "";
		try
		{
			if (string.Equals(implSha, "ff1527cea533c75f89033f7c0d9cdbaa6ec84bcac26c1db082227d68efd6a16e", StringComparison.OrdinalIgnoreCase) && string.Equals(kmdSha, "101ae659a3cbaec04a749559cf227c87e9b5d310d5c8308c0dc1cf3fb9b037f6", StringComparison.OrdinalIgnoreCase))
			{
				driverResolution.CandidateFound = true;
				driverResolution.Trusted = true;
				driverResolution.KnownExact = true;
				driverResolution.TransportRva = 3737488L;
				driverResolution.Source = "built-in exact 617.14 driver profile";
				driverResolution.Reason = "Exact reviewed 617.14 driver profile for Ada and Blackwell.";
				return driverResolution;
			}
			if (TryLoadCache(implSha, kmdSha, deviceKey, out DriverResolution r))
			{
				return r;
			}
			if (string.IsNullOrEmpty(implPath) || !File.Exists(implPath))
			{
				driverResolution.Reason = "The loaded NVIDIA implementation file is unavailable.";
				return driverResolution;
			}
			byte[] array = File.ReadAllBytes(implPath);
			if (!ReadSections(array, out List<Section> sections, out string error))
			{
				driverResolution.Reason = "PE parse failed: " + error;
				return driverResolution;
			}
			byte?[] pattern = ParsePattern(TransportPattern);
			List<int> list = new List<int>();
			foreach (Section item in sections)
			{
				if ((item.Characteristics & 0x20000000) != 0)
				{
					int start = Math.Max(0, item.RawPointer);
					int end = Math.Min(array.Length, item.RawPointer + item.RawSize);
					FindPattern(array, start, end, pattern, list);
				}
			}
			if (list.Count != 1)
			{
				driverResolution.Reason = "Driver transport signature was not unique (matches=" + list.Count + "). Writes remain locked.";
				return driverResolution;
			}
			if (!RawToRva(list[0], sections, out var rva))
			{
				driverResolution.Reason = "Transport signature matched but RVA conversion failed.";
				return driverResolution;
			}
			driverResolution.CandidateFound = true;
			driverResolution.Trusted = false;
			driverResolution.KnownExact = false;
			driverResolution.TransportRva = rva;
			driverResolution.Source = "pattern resolver";
			driverResolution.Reason = "Unique transport candidate found at RVA 0x" + rva.ToString("X") + ". Run read-only Board Power validation before writes.";
			return driverResolution;
		}
		catch (Exception error2)
		{
			driverResolution.Reason = "Driver resolver error: " + SafeError.Describe(error2);
			return driverResolution;
		}
	}

	public static void MarkTrusted(DriverResolution r, string method = "E633-no-op")
	{
		if (r == null || !r.CandidateFound || r.TransportRva <= 0)
		{
			return;
		}
		Directory.CreateDirectory(Path.GetDirectoryName(CachePath));
		string item = r.ImplSha256 + "|" + r.KmdSha256 + "|" + r.DeviceKey + "|" + r.TransportRva.ToString("X", CultureInfo.InvariantCulture) + "|" + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) + "|" + method;
		List<string> list = new List<string>();
		if (File.Exists(CachePath))
		{
			string[] array = File.ReadAllLines(CachePath);
			foreach (string text in array)
			{
				string[] array2 = text.Split('|');
				if ((array2.Length < 3 || !array2[0].Equals(r.ImplSha256, StringComparison.OrdinalIgnoreCase) || !array2[1].Equals(r.KmdSha256, StringComparison.OrdinalIgnoreCase) || !array2[2].Equals(r.DeviceKey ?? "", StringComparison.OrdinalIgnoreCase)) && !string.IsNullOrWhiteSpace(text))
				{
					list.Add(text);
				}
			}
		}
		list.Add(item);
		File.WriteAllLines(CachePath, list.ToArray());
	}

	private static bool TryLoadCache(string implSha, string kmdSha, string deviceKey, out DriverResolution r)
	{
		r = null;
		try
		{
			if (!File.Exists(CachePath))
			{
				return false;
			}
			string[] array = File.ReadAllLines(CachePath);
			for (int i = 0; i < array.Length; i++)
			{
				string[] array2 = array[i].Split('|');
				if (array2.Length >= 4 && array2[0].Equals(implSha ?? "", StringComparison.OrdinalIgnoreCase) && array2[1].Equals(kmdSha ?? "", StringComparison.OrdinalIgnoreCase) && array2[2].Equals(deviceKey ?? "", StringComparison.OrdinalIgnoreCase) && long.TryParse(array2[3], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var result))
				{
					r = new DriverResolution();
					r.CandidateFound = true;
					r.Trusted = true;
					r.KnownExact = false;
					r.TransportRva = result;
					r.ImplSha256 = implSha ?? "";
					r.KmdSha256 = kmdSha ?? "";
					r.DeviceKey = deviceKey ?? "";
					r.Source = "validated local cache";
					r.Reason = ((array2.Length >= 6 && array2[5] == "A630-read-only-v1") ? "This exact UMD/KMD/GPU identity passed repeated read-only A630/NVAPI Board Power validation; SET support is checked per operation." : "This exact UMD/KMD hash pair previously passed E633 no-op validation.");
					return true;
				}
			}
		}
		catch
		{
		}
		return false;
	}

	private static byte?[] ParsePattern(string text)
	{
		string[] array = text.Split(new char[1] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
		byte?[] array2 = new byte?[array.Length];
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i] == "??" || array[i] == "?")
			{
				array2[i] = null;
			}
			else
			{
				array2[i] = byte.Parse(array[i], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
			}
		}
		return array2;
	}

	private static void FindPattern(byte[] data, int start, int end, byte?[] pattern, List<int> hits)
	{
		int num = end - pattern.Length;
		for (int i = start; i <= num; i++)
		{
			bool flag = true;
			for (int j = 0; j < pattern.Length; j++)
			{
				if (pattern[j].HasValue && data[i + j] != pattern[j].Value)
				{
					flag = false;
					break;
				}
			}
			if (flag)
			{
				hits.Add(i);
			}
		}
	}

	private static bool ReadSections(byte[] b, out List<Section> sections, out string error)
	{
		sections = new List<Section>();
		error = "";
		try
		{
			if (b.Length < 256 || b[0] != 77 || b[1] != 90)
			{
				error = "MZ header missing";
				return false;
			}
			int num = BitConverter.ToInt32(b, 60);
			if (num < 0 || num + 264 > b.Length)
			{
				error = "invalid e_lfanew";
				return false;
			}
			if (BitConverter.ToUInt32(b, num) != 17744)
			{
				error = "PE signature missing";
				return false;
			}
			ushort num2 = BitConverter.ToUInt16(b, num + 6);
			ushort num3 = BitConverter.ToUInt16(b, num + 20);
			int num4 = num + 24 + num3;
			if (num4 + num2 * 40 > b.Length)
			{
				error = "section table outside file";
				return false;
			}
			for (int i = 0; i < num2; i++)
			{
				int num5 = num4 + i * 40;
				int j;
				for (j = 0; j < 8 && b[num5 + j] != 0; j++)
				{
				}
				Section section = new Section();
				section.Name = Encoding.ASCII.GetString(b, num5, j);
				section.VirtualSize = BitConverter.ToInt32(b, num5 + 8);
				section.VirtualAddress = BitConverter.ToInt32(b, num5 + 12);
				section.RawSize = BitConverter.ToInt32(b, num5 + 16);
				section.RawPointer = BitConverter.ToInt32(b, num5 + 20);
				section.Characteristics = BitConverter.ToUInt32(b, num5 + 36);
				sections.Add(section);
			}
			return true;
		}
		catch (Exception error2)
		{
			error = SafeError.Describe(error2);
			return false;
		}
	}

	private static bool RawToRva(int raw, List<Section> sections, out int rva)
	{
		rva = 0;
		foreach (Section section in sections)
		{
			if (raw >= section.RawPointer && raw < section.RawPointer + section.RawSize)
			{
				rva = section.VirtualAddress + (raw - section.RawPointer);
				return true;
			}
		}
		return false;
	}
}
