using System.IO.Compression;

namespace Quorum.DemoSeed;

/// <summary>Small PNG images for the demo data (no files in the repository): a horizontal gradient banner with soft circles.</summary>
public static class DemoImage
{
	private static readonly uint[] CrcTable = BuildCrcTable();

	/// <summary>Banner of 720x260 going from the first color to the second.</summary>
	public static byte[] Banner((int R, int G, int B)[] colors, int width = 720, int height = 260)
	{
		var (from, to) = (colors[0], colors[^1]);
		var raw = new byte[height * (width * 3 + 1)];
		var offset = 0;
		for (var y = 0; y < height; y++)
		{
			raw[offset++] = 0; // filter: none
			for (var x = 0; x < width; x++)
			{
				var t = (double)x / (width - 1);
				var light = Bubble(x, y, width * 0.78, height * 0.35, 70) + Bubble(x, y, width * 0.15, height * 0.85, 90) + Bubble(x, y, width * 0.55, height * 0.95, 50);
				raw[offset++] = Mix(from.R, to.R, t, light);
				raw[offset++] = Mix(from.G, to.G, t, light);
				raw[offset++] = Mix(from.B, to.B, t, light);
			}
		}

		using var png = new MemoryStream();
		png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
		var header = new byte[13];
		WriteInt(header, 0, width);
		WriteInt(header, 4, height);
		header[8] = 8; // bit depth
		header[9] = 2; // truecolor
		Chunk(png, "IHDR", header);
		using (var compressed = new MemoryStream())
		{
			using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
				zlib.Write(raw);
			Chunk(png, "IDAT", compressed.ToArray());
		}
		Chunk(png, "IEND", []);
		return png.ToArray();
	}

	private static double Bubble(int x, int y, double cx, double cy, double r)
	{
		var d = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
		return d < r ? 0.18 * (1 - d / r) : 0;
	}

	private static byte Mix(int a, int b, double t, double light)
	{
		var v = a + (b - a) * t;
		v += (255 - v) * light;
		return (byte)Math.Clamp((int)Math.Round(v), 0, 255);
	}

	private static void Chunk(Stream png, string type, byte[] data)
	{
		var length = new byte[4];
		WriteInt(length, 0, data.Length);
		png.Write(length);
		var typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
		png.Write(typeBytes);
		png.Write(data);
		var crc = Crc(typeBytes, data);
		var crcBytes = new byte[4];
		WriteInt(crcBytes, 0, unchecked((int)crc));
		png.Write(crcBytes);
	}

	private static void WriteInt(byte[] buffer, int at, int value)
	{
		buffer[at] = (byte)(value >> 24);
		buffer[at + 1] = (byte)(value >> 16);
		buffer[at + 2] = (byte)(value >> 8);
		buffer[at + 3] = (byte)value;
	}

	private static uint Crc(byte[] type, byte[] data)
	{
		var c = 0xFFFFFFFFu;
		foreach (var b in type.Concat(data))
			c = CrcTable[(c ^ b) & 0xFF] ^ (c >> 8);
		return c ^ 0xFFFFFFFFu;
	}

	private static uint[] BuildCrcTable()
	{
		var table = new uint[256];
		for (uint n = 0; n < 256; n++)
		{
			var c = n;
			for (var k = 0; k < 8; k++)
				c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
			table[n] = c;
		}
		return table;
	}
}
