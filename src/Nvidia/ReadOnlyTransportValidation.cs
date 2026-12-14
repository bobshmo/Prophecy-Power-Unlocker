using System;
using System.Linq;

namespace NvpwrControlBlackwell;

internal static class ReadOnlyTransportValidation
{
	internal readonly record struct Board(uint Min, uint Default, uint Max);

	internal const uint Command = 545302064u;

	internal const uint PublicVersion = 67368u;

	internal const int PublicSize = 1832;

	internal static byte[] Packet(nint gpu)
	{
		byte[] array = new byte[1191280];
		BitConverter.GetBytes((uint)((IntPtr)gpu).ToInt64()).CopyTo(array, 48);
		BitConverter.GetBytes(545302064u).CopyTo(array, 52);
		return array;
	}

	private static Board Plausible(uint min, uint def, uint max)
	{
		if (min < 1000 || min > 100000 || def < min || max < def || max > 1000000)
		{
			throw new InvalidOperationException($"Read-only Board Power record is implausible (min/default/max={min}/{def}/{max} mW).");
		}
		return new Board(min, def, max);
	}

	internal static Board Public(byte[] bytes)
	{
		if (bytes.Length != 1832 || BitConverter.ToUInt32(bytes, 0) != 67368 || (BitConverter.ToUInt32(bytes, 4) & 1) == 0)
		{
			throw new InvalidOperationException("Versioned NVAPI Board Power GET is unavailable or unsupported.");
		}
		return Plausible(BitConverter.ToUInt32(bytes, 48), BitConverter.ToUInt32(bytes, 52), BitConverter.ToUInt32(bytes, 56));
	}

	internal static Board Transport(byte[] bytes, nint gpu, int status)
	{
		if (status != 0 || bytes.Length != 1191280 || BitConverter.ToUInt32(bytes, 44) != 1 || BitConverter.ToUInt32(bytes, 48) != (uint)((IntPtr)gpu).ToInt64() || BitConverter.ToUInt32(bytes, 52) != 545302064 || (BitConverter.ToUInt32(bytes, 60) & 1) == 0)
		{
			throw new InvalidOperationException("Read-only RM A630 GET failed status/header/completion checks. Transport=" + status + ((bytes.Length >= 64) ? ("; completion=0x" + BitConverter.ToUInt32(bytes, 44).ToString("X8") + "; mask=0x" + BitConverter.ToUInt32(bytes, 60).ToString("X8")) : "; truncated packet"));
		}
		return Plausible(BitConverter.ToUInt32(bytes, 96), BitConverter.ToUInt32(bytes, 100), BitConverter.ToUInt32(bytes, 104));
	}

	internal static void Match(Board expected, Board actual, PowerState limits)
	{
		if (expected != actual)
		{
			throw new InvalidOperationException("RM A630 GET disagrees with the independent versioned NVAPI Board Power GET.");
		}
		if (!TelemetryValidation.InRange(limits.MaxW, 0.001, 1000.0) || Math.Abs((double)actual.Max / 1000.0 - limits.MaxW.Value) > 1.0)
		{
			throw new InvalidOperationException("A630 Board Power MAX disagrees with live NVIDIA MAX.");
		}
	}

	internal static void Stable(PowerState before, PowerState after)
	{
		if (!TelemetryValidation.InRange(before.CurrentW, 0.001, 1000.0) || !TelemetryValidation.InRange(after.CurrentW, 0.001, 1000.0) || !TelemetryValidation.InRange(before.MaxW, 0.001, 1000.0) || !TelemetryValidation.InRange(after.MaxW, 0.001, 1000.0) || Math.Abs(before.CurrentW.Value - after.CurrentW.Value) > 0.01 || Math.Abs(before.MaxW.Value - after.MaxW.Value) > 0.01)
		{
			throw new InvalidOperationException("NVIDIA CURRENT/MAX changed or became unavailable during read-only validation; trust was not saved.");
		}
	}

	internal static void Test()
	{
		nint gpu = new IntPtr(1234);
		byte[] packet = Packet(gpu);
		if (BitConverter.ToUInt32(packet, 52) != 545302064 || packet.Skip(56).Any((byte b) => b != 0))
		{
			throw new Exception("Validation constructed a setter or nonzero input payload.");
		}
		byte[] pub = new byte[1832];
		BitConverter.GetBytes(67368u).CopyTo(pub, 0);
		BitConverter.GetBytes(1u).CopyTo(pub, 4);
		(int, uint)[] array = new(int, uint)[3]
		{
			(48, 5000u),
			(52, 80000u),
			(56, 120000u)
		};
		for (int num = 0; num < array.Length; num++)
		{
			(int, uint) tuple = array[num];
			BitConverter.GetBytes(tuple.Item2).CopyTo(pub, tuple.Item1);
		}
		array = new(int, uint)[5]
		{
			(44, 1u),
			(60, 1u),
			(96, 5000u),
			(100, 80000u),
			(104, 120000u)
		};
		for (int num = 0; num < array.Length; num++)
		{
			(int, uint) tuple2 = array[num];
			BitConverter.GetBytes(tuple2.Item2).CopyTo(packet, tuple2.Item1);
		}
		PowerState limits = new PowerState
		{
			CurrentW = 110.0,
			MaxW = 120.0
		};
		Match(Public(pub), Transport(packet, gpu, 0), limits);
		Stable(limits, limits);
		Reject(delegate
		{
			Transport(packet, gpu, -1);
		});
		Reject(delegate
		{
			Transport(packet, new IntPtr(4321), 0);
		});
		Reject(delegate
		{
			Match(Public(pub), new Board(5000u, 75000u, 120000u), limits);
		});
		Reject(delegate
		{
			Match(Public(pub), Public(pub), new PowerState
			{
				MaxW = 115.0
			});
		});
		Reject(delegate
		{
			Stable(limits, new PowerState
			{
				CurrentW = 90.0,
				MaxW = 120.0
			});
		});
		Reject(delegate
		{
			Stable(limits, new PowerState
			{
				CurrentW = 110.0
			});
		});
		BitConverter.GetBytes(545318451u).CopyTo(packet, 52);
		Reject(delegate
		{
			Transport(packet, gpu, 0);
		});
		BitConverter.GetBytes(545302064u).CopyTo(packet, 52);
		BitConverter.GetBytes(0u).CopyTo(packet, 44);
		Reject(delegate
		{
			Transport(packet, gpu, 0);
		});
		pub[0] = 0;
		Reject(delegate
		{
			Public(pub);
		});
		static void Reject(Action action)
		{
			try
			{
				action();
			}
			catch (InvalidOperationException)
			{
				return;
			}
			throw new Exception("Invalid read-only transport evidence accepted.");
		}
	}
}
