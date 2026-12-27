using System;
using System.IO;
using System.Linq;
using System.Text;

namespace NotaNova
{

internal sealed class MusicInfo
{
	public static readonly string[] Extensions = new string[7] { ".wav", ".mp3", ".ogg", ".flac", ".m4a", ".aac", ".opus" };

	public double Duration;

	public string Artist;

	public string Title;

	public static bool Supported(string name)
	{
		return Extensions.Contains(Path.GetExtension(name), StringComparer.OrdinalIgnoreCase);
	}

	public static MusicInfo Load(string path)
	{
		MusicInfo musicInfo = new MusicInfo();
		using FileStream fileStream = Library.ReadFile(path);
		using BinaryReader binaryReader = new BinaryReader(fileStream);
		if (fileStream.Length < 44 || fileStream.Length > 335544320)
		{
			throw new InvalidDataException("音频大小无效，单曲最多 320 MB。");
		}
		string text = Four(binaryReader);
		string text2 = Path.GetExtension(path).ToLowerInvariant();
		fileStream.Position = 0L;
		int num = binaryReader.ReadByte();
		int num2 = binaryReader.ReadByte();
		fileStream.Position = 4L;
		switch (text2)
		{
		case ".wav":
			binaryReader.ReadUInt32();
			if (!(text != "RIFF") && !(Four(binaryReader) != "WAVE"))
			{
				musicInfo.Wave(binaryReader);
				return musicInfo;
			}
			break;
		case ".mp3":
			if (text.StartsWith("ID3") || (num == 255 && (num2 & 0xE0) == 224))
			{
				musicInfo.Mp3(binaryReader, text.StartsWith("ID3"));
				return musicInfo;
			}
			break;
		case ".aac":
			if (text.StartsWith("ID3") || (num == 255 && (num2 & 0xE0) == 224))
			{
				return musicInfo;
			}
			break;
		case ".ogg":
		case ".opus":
			if (text == "OggS")
			{
				return musicInfo;
			}
			break;
		case ".m4a":
			if (Four(binaryReader) == "ftyp")
			{
				return musicInfo;
			}
			break;
		case ".flac":
			if (text == "fLaC" || text.StartsWith("ID3"))
			{
				return musicInfo;
			}
			break;
		}
		throw new InvalidDataException("音频头与扩展名不匹配。请使用有效的音频文件。");
	}

	private static long Number(BinaryReader r, int digits, int bits)
	{
		long num = 0L;
		for (int i = 0; i < digits; i++)
		{
			num = (num << bits) | (uint)(r.ReadByte() & ((1 << bits) - 1));
		}
		return num;
	}

	private void ReadText(BinaryReader r, int version, long end)
	{
		Stream baseStream = r.BaseStream;
		int num = 0;
		while (baseStream.Position + 10 <= end && ++num <= 256)
		{
			string text = Encoding.ASCII.GetString(r.ReadBytes((version == 2) ? 3 : 4));
			if (text[0] == '\0')
			{
				break;
			}
			long num2 = Number(r, (version == 2) ? 3 : 4, (version == 4) ? 7 : 8);
			if (version != 2)
			{
				baseStream.Position += 2L;
			}
			long num3 = baseStream.Position + num2;
			if (num2 < 1 || num3 > end)
			{
				break;
			}
			switch (text)
			{
			case "TIT2":
			case "TT2":
			case "TPE1":
			case "TP1":
				if (num2 <= 8192)
				{
					int num4 = r.ReadByte();
					byte[] array = r.ReadBytes((int)num2 - 1);
					Encoding encoding = ((num4 == 0) ? Encoding.GetEncoding(28591) : ((num4 == 3) ? Encoding.UTF8 : ((num4 == 2 || (array.Length >= 2 && array[0] == 254 && array[1] == byte.MaxValue)) ? Encoding.BigEndianUnicode : Encoding.Unicode)));
					string text2 = encoding.GetString(array).Trim('\ufeff', '\0', ' ').Replace("\0", " / ");
					if (text == "TIT2" || text == "TT2")
					{
						Title = text2;
					}
					else
					{
						Artist = text2;
					}
				}
				break;
			}
			baseStream.Position = num3;
		}
	}

	private void Mp3(BinaryReader r, bool hasTags)
	{
		Stream baseStream = r.BaseStream;
		baseStream.Position = 0L;
		if (hasTags)
		{
			baseStream.Position = 3L;
			int num = r.ReadByte();
			r.ReadByte();
			int num2 = r.ReadByte();
			long num3 = 10 + Number(r, 4, 7);
			if (num3 > baseStream.Length)
			{
				throw new InvalidDataException("MP3 标签不完整。");
			}
			if (num >= 2 && num <= 4 && (num2 & 0xC0) == 0)
			{
				ReadText(r, num, num3);
			}
			baseStream.Position = num3 + ((num == 4 && (num2 & 0x10) != 0) ? 10 : 0);
		}
		long num4 = Math.Min(baseStream.Length - 64, baseStream.Position + 8192);
		while (baseStream.Position < num4)
		{
			long position = baseStream.Position;
			if (r.ReadByte() != byte.MaxValue)
			{
				continue;
			}
			int num5 = r.ReadByte();
			int num6 = r.ReadByte();
			int num7 = r.ReadByte();
			int num8 = (num5 >> 3) & 3;
			int num9 = num6 >> 4;
			int num10 = (num6 >> 2) & 3;
			if ((num5 & 0xE6) != 226 || num8 == 1 || num9 == 0 || num9 == 15 || num10 == 3)
			{
				baseStream.Position = position + 1;
				continue;
			}
			int num11 = (new int[3] { 44100, 48000, 32000 })[num10] / num8 switch
			{
				2 => 2, 
				3 => 1, 
				_ => 4, 
			};
			int num12 = ((num8 != 3) ? new int[15]
			{
				0, 8, 16, 24, 32, 40, 48, 56, 64, 80,
				96, 112, 128, 144, 160
			} : new int[15]
			{
				0, 32, 40, 48, 56, 64, 80, 96, 112, 128,
				160, 192, 224, 256, 320
			})[num9];
			bool flag = num7 >> 6 == 3;
			baseStream.Position += ((num8 != 3) ? (flag ? 9 : 17) : (flag ? 17 : 32));
			string text = Four(r);
			long num13 = 0L;
			long num14 = 0L;
			if (text == "Xing" || text == "Info")
			{
				long num15 = Number(r, 4, 8);
				if ((num15 & 1) != 0)
				{
					num13 = Number(r, 4, 8);
				}
				baseStream.Position += (((num15 & 2) != 0) ? 4 : 0) + (((num15 & 4) != 0) ? 100 : 0) + (((num15 & 8) != 0) ? 4 : 0);
				if (num13 > 8 && baseStream.Length - baseStream.Position >= 24)
				{
					switch (Four(r))
					{
					case "LAME":
					case "Lavc":
					case "Lavf":
					{
						baseStream.Position += 17L;
						long num16 = Number(r, 3, 8);
						num14 = (num16 >> 12) + (num16 & 0xFFF);
						break;
					}
					}
				}
			}
			Duration = Math.Round((num13 > 0) ? (((double)num13 * ((num8 == 3) ? 1152.0 : 576.0) - (double)num14) / (double)num11) : ((double)(baseStream.Length - position) * 0.008 / (double)num12), 3);
			break;
		}
	}

	private static string Four(BinaryReader br)
	{
		return Encoding.ASCII.GetString(br.ReadBytes(4));
	}

	private void Wave(BinaryReader r)
	{
		Stream baseStream = r.BaseStream;
		uint num = 0u;
		long num2 = 0L;
		int num3 = 0;
		while (baseStream.Position + 8 <= baseStream.Length && ++num3 < 8192)
		{
			string text = Four(r);
			long num4 = r.ReadUInt32();
			long num5 = baseStream.Position + num4;
			if (text == "data")
			{
				num2 = Math.Min(baseStream.Length - baseStream.Position, num4);
				if (num != 0)
				{
					break;
				}
			}
			if (num5 > baseStream.Length)
			{
				break;
			}
			if (text == "fmt " && num4 >= 16)
			{
				baseStream.Position += 8L;
				num = r.ReadUInt32();
			}
			if (text == "LIST" && num4 >= 4 && num4 <= 1048576 && Four(r) == "INFO")
			{
				while (baseStream.Position + 8 <= num5)
				{
					string text2 = Four(r);
					uint num6 = r.ReadUInt32();
					if (baseStream.Position + num6 > num5)
					{
						break;
					}
					if ((text2 == "INAM" || text2 == "IART") && num6 != 0 && num6 < 4096)
					{
						string text3 = Encoding.UTF8.GetString(r.ReadBytes((int)num6)).Trim('\0', ' ', '\r', '\n');
						if (text2 == "INAM")
						{
							Title = text3;
						}
						else
						{
							Artist = text3;
						}
					}
					else
					{
						baseStream.Position += num6;
					}
					baseStream.Position += num6 % 2;
				}
			}
			baseStream.Position = num5 + num4 % 2;
		}
		if (num == 0 || num2 <= 0)
		{
			throw new InvalidDataException("WAV 文件缺少声音数据。");
		}
		Duration = Math.Round((double)num2 / (double)num, 3);
	}
}
}
