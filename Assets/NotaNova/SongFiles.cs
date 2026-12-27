#pragma warning disable UAL0010, UAL0013
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

internal static class SongFiles
{
	[DataContract]
	private class HeaderData
	{
		[DataMember]
		public double bpm;

		[DataMember]
		public int noteNum;

		[DataMember]
		public Meta meta;
	}

	[DataContract]
	private class Meta
	{
		[DataMember]
		public string title;

		[DataMember]
		public string artist;

		[DataMember]
		public string charter;

		[DataMember]
		public string illustrator;

		[DataMember]
		public string difficulty;

		[DataMember]
		public string level;

		[DataMember]
		public string cover;
	}

	private const string Header = "# NotaNova / Pulseweave 1";

	private static readonly Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

	private static readonly CultureInfo En = CultureInfo.InvariantCulture;

	private static bool Plain(string path)
	{
		if (File.Exists(path))
		{
			return (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0;
		}
		return false;
	}

	public static Dictionary<string, string> Read(string dir)
	{
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		string text = Path.Combine(dir, "info.txt");
		try
		{
			if (Plain(text) && new FileInfo(text).Length <= 16384)
			{
				string[] array = File.ReadAllLines(text, Encoding.UTF8);
				foreach (string text2 in array)
				{
					int num = text2.IndexOf('=');
					if (num > 0)
					{
						dictionary[text2.Substring(0, num).Trim()] = text2.Substring(num + 1).Trim();
					}
				}
			}
		}
		catch (IOException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
		return dictionary;
	}

	public static string Get(Dictionary<string, string> data, string key)
	{
		if (!data.TryGetValue(key, out var value))
		{
			return "";
		}
		return value;
	}

	public static double Tempo(Dictionary<string, string> data)
	{
		if (!double.TryParse(Get(data, "BPM"), NumberStyles.Float, En, out var result) || !(result > 0.0) || !(result < 10000.0))
		{
			return 0.0;
		}
		return result;
	}

	private static string Safe(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return "";
		}
		return new string((from c in s.Take(320)
			select (!char.IsControl(c)) ? c : ' ').ToArray()).Trim();
	}

	private static void Write(string target, Action<string> write)
	{
		if (File.Exists(target) && !Plain(target))
		{
			return;
		}
		string text = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
		try
		{
			write(text);
			if (File.Exists(target))
			{
				File.Replace(text, target, null);
			}
			else
			{
				File.Move(text, target);
			}
		}
		finally
		{
			if (Plain(text))
			{
				File.Delete(text);
			}
		}
	}

	// System.Drawing is unavailable in Unity: write a 1x1 placeholder cover
	private static void Placeholder(string path, string key, string title)
	{
		File.WriteAllBytes(path, Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg=="));
	}

	public static void Sync(string dir, string chart, string audio, string title, string artist, string charter, string illustrator, string difficulty, string level, double bpm, int notes, string image, string kind = "谱面")
	{
		if (!Directory.Exists(dir) || (File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0)
		{
			return;
		}
		string text = Path.Combine(dir, "info.txt");
		string text2 = Path.Combine(dir, "cover.png");
		bool flag = !File.Exists(text) || (Plain(text) && new FileInfo(text).Length <= 16384 && File.ReadLines(text, Encoding.UTF8).FirstOrDefault() == "# NotaNova / Pulseweave 1");
		Dictionary<string, string> data = Read(dir);
		string text3 = Get(data, "曲绘来源");
		string text4 = (Plain(text2) ? File.GetLastWriteTimeUtc(text2).Ticks.ToString(En) : "");
		bool flag2 = flag && (text3 == "占位" || text3 == "素材") && text4 != "" && text4 == Get(data, "曲绘版本");
		if (!flag2)
		{
			text3 = "";
		}
		string stem = Path.GetFileNameWithoutExtension(chart ?? audio);
		if (!string.IsNullOrEmpty(image) && Plain(image) && new FileInfo(image).Length <= 33554432 && (!File.Exists(text2) || flag2))
		{
			if (!flag2 || text3 != "素材" || new FileInfo(image).Length != new FileInfo(text2).Length || File.GetLastWriteTimeUtc(image) != File.GetLastWriteTimeUtc(text2) || Get(data, "曲绘素材") != Path.GetFileName(image))
			{
				Write(text2, delegate(string p)
				{
					File.Copy(image, p);
				});
			}
			text3 = "素材";
		}
		else if (!File.Exists(text2) || (flag2 && (text3 == "素材" || (text3 == "占位" && Get(data, "曲名") != title))))
		{
			Write(text2, delegate(string p)
			{
				Placeholder(p, stem, title ?? stem);
			});
			text3 = "占位";
		}
		if (!flag)
		{
			return;
		}
		string[] value = new string[16]
		{
			"# NotaNova / Pulseweave 1",
			"曲名=" + Safe(title),
			"曲师=" + Safe(artist),
			"谱师=" + Safe(charter),
			"画师=" + Safe(illustrator),
			"难度=" + Safe(difficulty),
			"定数=" + Safe(level),
			"BPM=" + ((bpm > 0.0) ? bpm.ToString("0.####", En) : ""),
			"BPM来源=" + ((bpm > 0.0) ? kind : "待识别"),
			"音符数=" + ((chart != null) ? notes.ToString(En) : ""),
			"谱面=" + Path.GetFileName(chart),
			"音乐=" + Path.GetFileName(audio),
			"曲绘=cover.png",
			"曲绘来源=" + ((text3 == "") ? "自备" : text3),
			"曲绘素材=" + ((text3 == "素材") ? Path.GetFileName(image) : ""),
			"曲绘版本=" + (Plain(text2) ? File.GetLastWriteTimeUtc(text2).Ticks.ToString(En) : "")
		};
		string body = string.Join("\r\n", value) + "\r\n";
		if (!Plain(text) || File.ReadAllText(text, Encoding.UTF8) != body)
		{
			Write(text, delegate(string p)
			{
				File.WriteAllText(p, body, Utf8);
			});
		}
	}

	public static void FromEditor(string dir, string score, string audio, string art, string title, string json)
	{
		try
		{
			HeaderData headerData;
			using (MemoryStream stream = new MemoryStream(Utf8.GetBytes(json)))
			{
				headerData = (HeaderData)new DataContractJsonSerializer(typeof(HeaderData)).ReadObject(stream);
			}
			Meta meta = headerData.meta ?? new Meta();
			string image = null;
			if (!string.IsNullOrWhiteSpace(meta.cover) && meta.cover.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && Directory.Exists(art) && (File.GetAttributes(art) & FileAttributes.ReparsePoint) == 0)
			{
				image = Path.Combine(art, meta.cover + ".png");
			}
			Sync(dir, score, audio, string.IsNullOrWhiteSpace(meta.title) ? title : meta.title, meta.artist, meta.charter, meta.illustrator, meta.difficulty, meta.level, headerData.bpm, headerData.noteNum, image);
		}
		catch (Exception)
		{
		}
	}
}
