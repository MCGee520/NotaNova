#pragma warning disable UAL0010, UAL0013
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;

namespace NotaNova
{

internal static class Import
{
	internal sealed class Copy
	{
		public string Folder;

		public string Chart;

		public string Audio;
	}

	private class Item
	{
		public string Name;

		public long Length;

		public Func<Stream> Open;
	}

	private class Pair
	{
		public Item Chart;

		public Item Audio;

		public Item Title;

		public Item Cover;

		public Item Info;

		public string Name;

		public List<Item> Art = new List<Item>();
	}

	private const long MB = 1048576L;

	private const long MaxTotal = 536870912L;

	private static readonly StringComparer CI = Library.CI;

	private static readonly char[] Invalid = Path.GetInvalidFileNameChars();

	private static readonly HashSet<string> Devices = new HashSet<string>(new string[7] { "CON", "PRN", "AUX", "NUL", "CLOCK$", "CONIN$", "CONOUT$" }.Concat("0123456789¹²³".SelectMany((char d) => new string[2]
	{
		"COM" + d,
		"LPT" + d
	})), StringComparer.OrdinalIgnoreCase);

	public static bool SafeName(string s)
	{
		if (string.IsNullOrWhiteSpace(s) || s.Length > 180 || s.EndsWith(".") || s.EndsWith(" ") || s.IndexOfAny(Invalid) >= 0 || s.IndexOf('/') >= 0 || s.IndexOf('\\') >= 0 || s.IndexOf(':') >= 0)
		{
			return false;
		}
		return !Devices.Contains(s.Split('.')[0].TrimEnd());
	}

	public static string MatchAudio(IList<string> sounds, string name, bool allowSingle)
	{
		IOrderedEnumerable<string> source = sounds.OrderBy((string s) => Array.IndexOf(MusicInfo.Extensions, Path.GetExtension(s).ToLowerInvariant()));
		string text = source.FirstOrDefault((string s) => CI.Equals(Path.GetFileNameWithoutExtension(s), name));
		if (text == null && CI.Equals(name, "score"))
		{
			text = source.FirstOrDefault((string s) => CI.Equals(Path.GetFileNameWithoutExtension(s), "track"));
		}
		string text2 = text;
		if (text2 == null)
		{
			if (!allowSingle || sounds.Count != 1)
			{
				return null;
			}
			text2 = sounds[0];
		}
		return text2;
	}

	private static string[] ArtFolders(string chart)
	{
		if (!CI.Equals(Path.GetExtension(chart), ".pw"))
		{
			return new string[2] { "imgs", "Art" };
		}
		return new string[2] { "Art", "imgs" };
	}

	private static string Parent(string path)
	{
		int num = path.LastIndexOf('/');
		if (num >= 0)
		{
			return path.Substring(0, num);
		}
		return "";
	}

	private static Pair ReadBundle(ZipArchive zip, bool withExtras)
	{
		if (zip.Entries.Count > 5000)
		{
			throw new InvalidDataException("压缩包文件过多。");
		}
		Dictionary<string, Item> dictionary = new Dictionary<string, Item>(CI);
		long num = 0L;
		foreach (ZipArchiveEntry entry in zip.Entries)
		{
			string text = entry.FullName.Replace('\\', '/');
			bool flag = text.EndsWith("/");
			if (flag)
			{
				text = text.Substring(0, text.Length - 1);
			}
			if (text.Length > 640 || text.Split('/').Any((string p) => !SafeName(p)))
			{
				throw new InvalidDataException("谱包内含不安全或无效的路径。");
			}
			if (((entry.ExternalAttributes >> 16) & 0xF000) == 40960 || (entry.ExternalAttributes & 0x400) != 0)
			{
				throw new InvalidDataException("谱包不能包含链接。");
			}
			if (!flag && !text.StartsWith("__MACOSX/") && !Path.GetFileName(text).StartsWith("._"))
			{
				if (entry.Length < 0 || entry.Length > 536870912 - num)
				{
					throw new InvalidDataException("谱包解压后不能超过 512 MB。");
				}
				num += entry.Length;
				if (dictionary.ContainsKey(text))
				{
					throw new InvalidDataException("谱包内有重名文件。");
				}
				dictionary.Add(text, new Item
				{
					Name = Path.GetFileName(text),
					Length = entry.Length,
					Open = entry.Open
				});
			}
		}
		List<Pair> list = new List<Pair>();
		HashSet<string> hashSet = new HashSet<string>(CI);
		foreach (string item in from s in dictionary.Keys.Where(Library.IsChart)
			where !CI.Equals(Path.GetFileName(s), "recovery.pw")
			orderby (!CI.Equals(Path.GetExtension(s), ".pw")) ? 1 : 0
			select s)
		{
			string parent = Parent(item);
			string prefix = ((parent == "") ? "" : (parent + "/"));
			string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(item);
			List<string> list2 = dictionary.Keys.Where((string s) => CI.Equals(Parent(s), parent) && MusicInfo.Supported(s)).ToList();
			string text2 = MatchAudio(list2, fileNameWithoutExtension, allowSingle: false);
			if (text2 == null && CI.Equals(fileNameWithoutExtension, "score") && list2.Count == 1)
			{
				text2 = list2[0];
			}
			if (text2 == null || !hashSet.Add(text2))
			{
				continue;
			}
			Pair pair = new Pair();
			pair.Chart = dictionary[item];
			pair.Audio = dictionary[text2];
			pair.Name = fileNameWithoutExtension;
			Pair pair2 = pair;
			dictionary.TryGetValue(prefix + "title.txt", out pair2.Title);
			if (withExtras)
			{
				if (!dictionary.TryGetValue(prefix + "cover.png", out pair2.Cover))
				{
					dictionary.TryGetValue("cover.png", out pair2.Cover);
				}
				if (!dictionary.TryGetValue(prefix + "info.txt", out pair2.Info))
				{
					dictionary.TryGetValue("info.txt", out pair2.Info);
				}
			}
			if (CI.Equals(fileNameWithoutExtension, "score") && parent != "")
			{
				pair2.Name = Path.GetFileName(parent);
			}
			string[] array = ArtFolders(item);
			foreach (string sub in array)
			{
				Dictionary<string, Item>.KeyCollection keys = dictionary.Keys;
				Func<string, bool> predicate = (string s) => CI.Equals(Parent(s), prefix + sub) && CI.Equals(Path.GetExtension(s), ".png");
				foreach (string item2 in keys.Where(predicate))
				{
					pair2.Art.Add(dictionary[item2]);
				}
			}
			list.Add(pair2);
		}
		if (list.Count == 0)
		{
			throw new InvalidDataException("没有找到相互配套的谱面和同名音频。请使用织拍导出的单曲 ZIP。");
		}
		if (list.Count != 1)
		{
			throw new InvalidDataException("谱包含有多首歌曲，请分成单曲 ZIP 后导入。");
		}
		return list[0];
	}

	public static Copy Install(string path, string songs, string sharedLibrary = null, string priorScore = null, string priorAudio = null)
	{
		path = Path.GetFullPath(path);
		if (!Library.Regular(path))
		{
			throw new InvalidDataException("选定文件不可用。");
		}
		if (!CI.Equals(Path.GetExtension(path), ".zip"))
		{
			throw new InvalidDataException("请选择包含谱面和音乐的单曲 ZIP。");
		}
		if (new FileInfo(path).Length > 536870912)
		{
			throw new InvalidDataException("压缩包超过 512 MB。");
		}
		using FileStream stream = Library.ReadFile(path);
		using ZipArchive zip = new ZipArchive(stream, ZipArchiveMode.Read);
		return Commit(ReadBundle(zip, sharedLibrary != null), songs, sharedLibrary, priorScore, priorAudio);
	}

	private static void Write(Item source, string dest, long max, ref long remaining)
	{
		if (source.Length < 0 || source.Length > max || source.Length > remaining)
		{
			throw new InvalidDataException("谱包内的资源过大。");
		}
		remaining -= source.Length;
		using FileStream fileStream = new FileStream(dest, FileMode.CreateNew, FileAccess.Write, FileShare.None);
		using Stream stream = source.Open();
		byte[] array = new byte[65536];
		long num = source.Length;
		while (num > 0)
		{
			int num2 = stream.Read(array, 0, (int)Math.Min(num, array.Length));
			if (num2 == 0)
			{
				throw new InvalidDataException("资源长度不符，请检查文件。");
			}
			fileStream.Write(array, 0, num2);
			num -= num2;
		}
		if (stream.ReadByte() != -1)
		{
			throw new InvalidDataException("资源长度超过声明值。");
		}
	}

	private static void CheckImage(string file)
	{
		using FileStream fileStream = File.OpenRead(file);
		using BinaryReader binaryReader = new BinaryReader(fileStream);
		// Many chart packs ship JPEG pictures named .png; Unity decodes both
		if (fileStream.Length >= 33 && binaryReader.ReadByte() == 0xFF && binaryReader.ReadByte() == 0xD8)
		{
			CheckJpeg(binaryReader, Path.GetFileName(file));
			return;
		}
		fileStream.Position = 0;
		if (fileStream.Length < 33 || binaryReader.ReadUInt64() != 727905341920923785L || binaryReader.ReadUInt32() != 218103808 || binaryReader.ReadUInt32() != 1380206665)
		{
			throw new InvalidDataException("画面资源不是有效的 PNG/JPEG 图片：" + Path.GetFileName(file));
		}
		int num = IPAddress.NetworkToHostOrder(binaryReader.ReadInt32());
		int num2 = IPAddress.NetworkToHostOrder(binaryReader.ReadInt32());
		if (num < 1 || num2 < 1 || (long)num * (long)num2 > 64000000)
		{
			throw new InvalidDataException("图片尺寸无效。");
		}
	}

	// Walk the JPEG segments to the frame header and apply the same size limit
	private static void CheckJpeg(BinaryReader r, string name)
	{
		Stream s = r.BaseStream;
		while (s.Position + 9 < s.Length)
		{
			if (r.ReadByte() != 0xFF) break;
			int marker = r.ReadByte();
			while (marker == 0xFF && s.Position < s.Length) marker = r.ReadByte();
			int length = (r.ReadByte() << 8) | r.ReadByte();
			if (length < 2) break;
			if (marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC)
			{
				r.ReadByte();
				long height = (r.ReadByte() << 8) | r.ReadByte();
				long width = (r.ReadByte() << 8) | r.ReadByte();
				if (width < 1 || height < 1 || width * height > 64000000) break;
				return;
			}
			s.Position += length - 2;
		}
		throw new InvalidDataException("图片已损坏或尺寸过大：" + name);
	}

	private static void WriteExtras(Pair pair, string dir, ref long remaining)
	{
		if (pair.Info != null)
		{
			string text = Path.Combine(dir, "info.txt");
			Write(pair.Info, text, 16384L, ref remaining);
			try
			{
				string source = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(File.ReadAllBytes(text));
				if (source.Any((char c) => char.IsControl(c) && c != '\r' && c != '\n' && c != '\t'))
				{
					throw new InvalidDataException("info.txt 只能包含普通 UTF-8 文本。");
				}
			}
			catch (DecoderFallbackException)
			{
				throw new InvalidDataException("请将 info.txt 保存为 UTF-8 文本。");
			}
		}
		if (pair.Cover == null)
		{
			return;
		}
		string text2 = Path.Combine(dir, "cover.png");
		Write(pair.Cover, text2, 33554432L, ref remaining);
		CheckImage(text2);
	}

	private static string FindEncoder()
	{
		string[] array = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';');
		foreach (string text in array)
		{
			string text2 = text.Trim().Trim('"');
			if (text2.Length >= 3 && text2[1] == ':' && (text2[2] == '\\' || text2[2] == '/') && text2.IndexOfAny(Path.GetInvalidPathChars()) < 0)
			{
				string text3 = Path.Combine(text2, "ffmpeg.exe");
				if (File.Exists(text3))
				{
					return text3;
				}
			}
		}
		return null;
	}

	private static string SharedAudio(string source, ref long remaining)
	{
		string text = Path.GetExtension(source).ToLowerInvariant();
		if (text == ".wav")
		{
			return source;
		}
		string text2 = FindEncoder();
		if (text2 == null)
		{
			return source;
		}
		string text3 = ((text == ".m4a") ? "mov" : ((text == ".opus") ? "ogg" : text.Substring(1)));
		string text4 = Path.ChangeExtension(source, ".wav");
		long num = Math.Min(335544320L, remaining + new FileInfo(source).Length);
		string arguments = "-nostdin -v error -n -protocol_whitelist file -f " + text3 + " -i \"" + source + "\" -map 0:a:0 -vn -ac 2 -ar 44100 -c:a pcm_s16le -fs " + (num + 1) + " -f wav \"" + text4 + "\"";
		ProcessStartInfo processStartInfo = new ProcessStartInfo(text2, arguments);
		processStartInfo.UseShellExecute = false;
		processStartInfo.CreateNoWindow = true;
		processStartInfo.WorkingDirectory = Path.GetDirectoryName(text2);
		ProcessStartInfo startInfo = processStartInfo;
		using (Process process = Process.Start(startInfo))
		{
			if (process == null)
			{
				throw new InvalidDataException("无法启动 FFmpeg。");
			}
			if (!process.WaitForExit(120000))
			{
				process.Kill();
				process.WaitForExit();
				throw new InvalidDataException("伴奏转换超时，请先转换为 WAV。");
			}
			if (process.ExitCode != 0 || !Library.Regular(text4))
			{
				throw new InvalidDataException("伴奏转换失败，请检查音频文件。");
			}
		}
		long length = new FileInfo(text4).Length;
		if (length > num)
		{
			throw new InvalidDataException("转换为 WAV 后的伴奏过大。");
		}
		MusicInfo.Load(text4);
		remaining += new FileInfo(source).Length - length;
		File.Delete(source);
		return text4;
	}

	private static Copy Commit(Pair pair, string songs, string sharedLibrary, string priorScore, string priorAudio)
	{
		bool flag = sharedLibrary != null && pair.Chart != null;
		string fullPath = Path.GetFullPath(flag ? sharedLibrary : songs);
		string text = pair.Name.Trim().TrimEnd('.');
		if (text.Length > 48)
		{
			text = text.Substring(0, 48).TrimEnd(' ', '.');
		}
		if (text.Length > 0 && char.IsHighSurrogate(text[text.Length - 1]))
		{
			text = text.Substring(0, text.Length - 1);
		}
		if (!SafeName(text) || text.StartsWith("."))
		{
			text = "Song";
		}
		if (priorScore != null)
		{
			text = Path.GetFileName(Path.GetDirectoryName(priorScore));
			if (!SafeName(text) || text.StartsWith("."))
			{
				throw new InvalidDataException("本地曲目目录无效。");
			}
		}
		Directory.CreateDirectory(fullPath);
		if (!Library.Folder(fullPath))
		{
			throw new InvalidDataException("请使用本地曲库目录。");
		}
		string text2 = text;
		string text3 = Path.Combine(fullPath, text2);
		int num = 1;
		while ((flag && CI.Equals(text2, "recovery")) || Directory.Exists(text3) || File.Exists(text3))
		{
			text2 = text + " (" + ++num + ")";
			text3 = Path.Combine(fullPath, text2);
		}
		string text4 = Path.Combine(fullPath, ".incoming-" + Guid.NewGuid().ToString("N"));
		string text5 = Path.Combine(text4, "song");
		string text6 = ((priorScore != null) ? Path.GetFileNameWithoutExtension(priorScore) : (flag ? text2 : text));
		string path = text6 + Path.GetExtension(pair.Audio.Name).ToLowerInvariant();
		string text7 = ((pair.Chart == null) ? null : (text6 + Path.GetExtension(pair.Chart.Name).ToLowerInvariant()));
		long remaining = 536870912L;
		Directory.CreateDirectory(text4);
		try
		{
			Directory.CreateDirectory(text5);
			string text8 = Path.Combine(text5, path);
			Write(pair.Audio, text8, 335544320L, ref remaining);
			MusicInfo musicInfo = MusicInfo.Load(text8);
			if (text7 != null)
			{
				string text9 = Path.Combine(text5, text7);
				Write(pair.Chart, text9, 50331648L, ref remaining);
				ChartInfo.Load(text9);
			}
			WriteExtras(pair, text5, ref remaining);
			string text10 = Path.Combine(text5, "title.txt");
			if (pair.Title != null)
			{
				Write(pair.Title, text10, 16384L, ref remaining);
			}
			else if (text7 != null || string.IsNullOrWhiteSpace(musicInfo.Title))
			{
				File.WriteAllText(text10, pair.Name, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			}
			HashSet<string> hashSet = new HashSet<string>(CI);
			string text11 = Path.Combine(text5, CI.Equals(Path.GetExtension(text7), ".pw") ? "Art" : "imgs");
			if (flag)
			{
				Directory.CreateDirectory(text11);
			}
			foreach (Item item in pair.Art)
			{
				if (!SafeName(item.Name) || !CI.Equals(Path.GetExtension(item.Name), ".png"))
				{
					throw new InvalidDataException("图片名无效。");
				}
				if (hashSet.Add(item.Name))
				{
					Directory.CreateDirectory(text11);
					string text12 = Path.Combine(text11, item.Name);
					Write(item, text12, 33554432L, ref remaining);
					CheckImage(text12);
				}
			}
			if (flag && (priorAudio == null || CI.Equals(Path.GetExtension(priorAudio), ".wav")))
			{
				path = Path.GetFileName(SharedAudio(text8, ref remaining));
			}
			Directory.Move(text5, text3);
			Copy copy = new Copy();
			copy.Folder = text3;
			copy.Chart = ((text7 == null) ? null : Path.Combine(text3, text7));
			copy.Audio = Path.Combine(text3, path);
			return copy;
		}
		finally
		{
			if (Library.Folder(text4) && CI.Equals(Path.GetDirectoryName(text4).TrimEnd('\\'), fullPath.TrimEnd('\\')) && Path.GetFileName(text4).StartsWith(".incoming-", StringComparison.Ordinal))
			{
				Directory.Delete(text4, recursive: true);
			}
		}
	}
}
}
