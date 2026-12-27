#pragma warning disable UAL0010, UAL0013
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace NotaNova
{

internal sealed class Library
{
	private class Record
	{
		public string Stamp;

		public string Audio;

		public string Score;

		public string Art;

		public string Extra;

		public string Cover;

		public string Image;

		public string ImportProof;

		public string PathId;

		public string ScoreHash;

		public string OriginalHash;

		public int ImportSlot;

		public Song Song;
	}

	public const string Origin = "https://nova.local/";

	private const string Receipt = ".notanova-import";

	private const string LegacyId = "b8ca2e5e1ca994b1bc5f20cbc344";

	private const string LegacyHash = "50FAA08267E55B573081CF47045EAF57F598A382865E03F0C41F15966ACB01C5";

	public static readonly StringComparer CI = StringComparer.OrdinalIgnoreCase;

	private readonly string root;

	private readonly string songs;

	private readonly string editor;

	private readonly bool shared;

	private readonly object gate = new object();

	private volatile Dictionary<string, Record> routes = new Dictionary<string, Record>();

	private readonly Dictionary<string, Record> cache = new Dictionary<string, Record>(CI);

	private static readonly HashSet<string> Originals = new HashSet<string> { "139e877bb2aaa4b3499384ba8b4a", "5e12dd72fc7c9a8c613389453f9d", "2c411f0b4d0c7940820f0bfa8c96", "13230b58d0db3c47267c8ed5ed8e", "a5538bbc8282447c3ac054cb9456", "7f5fc0f8c95a83372ec0bd7827ce", "2f02d60dfcf2098a9b21f2f4ec2c", "6ce0ca8358729615ea327ccee2d0" };

	public Library(string app, string editorPath = null)
	{
		root = Path.GetFullPath(app);
		songs = Path.Combine(root, "Songs");
		shared = editorPath == null;
		editor = editorPath ?? Path.Combine(root, "Library");
	}

	public static FileStream ReadFile(string path)
	{
		return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 65536, FileOptions.SequentialScan);
	}

	internal static bool Regular(string path)
	{
		if (!string.IsNullOrEmpty(path) && File.Exists(path))
		{
			return (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0;
		}
		return false;
	}

	internal static bool Folder(string path)
	{
		if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
		{
			return (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0;
		}
		return false;
	}

	internal static bool IsChart(string path)
	{
		string extension = Path.GetExtension(path);
		if (!CI.Equals(extension, ".pw"))
		{
			return CI.Equals(extension, ".json");
		}
		return true;
	}

	private static string Id(string key)
	{
		using SHA256 sHA = SHA256.Create();
		byte[] array = sHA.ComputeHash(Encoding.UTF8.GetBytes(key.ToUpperInvariant()));
		return BitConverter.ToString(array, 0, 14).Replace("-", "").ToLowerInvariant();
	}

	private static string First(params string[] items)
	{
		string text = (items.FirstOrDefault((string s) => !string.IsNullOrWhiteSpace(s)) ?? "").Trim();
		if (text.Length <= 320)
		{
			return text;
		}
		return text.Substring(0, 320);
	}

	private static string Stamp(string p)
	{
		if (string.IsNullOrEmpty(p))
		{
			return "-";
		}
		FileInfo fileInfo = new FileInfo(p);
		if (!fileInfo.Exists)
		{
			if (!Folder(p))
			{
				return "-";
			}
			return Directory.GetLastWriteTimeUtc(p).Ticks.ToString();
		}
		return fileInfo.LastWriteTimeUtc.Ticks + "/" + fileInfo.Length;
	}

	private static string ReadTitle(string p)
	{
		if (!Regular(p) || new FileInfo(p).Length > 16384)
		{
			return null;
		}
		using StreamReader streamReader = new StreamReader(ReadFile(p));
		return streamReader.ReadLine();
	}

	private Record Inspect(string dir, string chart, string audio, bool local, bool installing = false, Record prior = null)
	{
		string p = Path.Combine(dir, "title.txt");
		string text = Path.Combine(dir, "Art");
		string text2 = Path.Combine(dir, "imgs");
		if (chart != null && Path.GetExtension(chart).Equals(".json", StringComparison.OrdinalIgnoreCase))
		{
			string text3 = text;
			text = text2;
			text2 = text3;
		}
		if (!Folder(text))
		{
			text = text2;
			text2 = null;
		}
		if (!Folder(text))
		{
			text = null;
		}
		if (!Folder(text2))
		{
			text2 = null;
		}
		if (chart == null)
		{
			text = null;
			text2 = null;
		}
		string text4 = chart ?? audio;
		string text5 = Stamp(chart) + ":" + audio + ":" + Stamp(audio) + ":" + Stamp(text) + ":" + Stamp(text2) + ":" + Stamp(p);
		bool flag = !CI.Equals(dir, editor) && !CI.Equals(dir, songs);
		string text6 = (flag ? Path.Combine(dir, "cover.png") : null);
		string text7 = Path.Combine(dir, ".notanova-import");
		if (flag)
		{
			string text8 = text5;
			text5 = text8 + ":" + Stamp(text6) + ":" + Stamp(Path.Combine(dir, "info.txt")) + ":" + Stamp(text7);
		}
		if (!installing && cache.TryGetValue(text4, out var value) && text5 == value.Stamp)
		{
			return value;
		}
		string text9 = ((!local) ? "editor" : ((chart == null) ? "practice" : "local"));
		string text10 = Id(text9 + "/" + text4.Substring((local ? songs : editor).TrimEnd('\\', '/').Length));
		string text11 = text10;
		int slot = 0;
		string originalHash = null;
		string scoreHash = null;
		if (chart != null && flag && !Originals.Contains(text10) && (installing || (Regular(text7) && new FileInfo(text7).Length <= 512 && ReadSlot(text7, text10, out slot, out originalHash))))
		{
			if (prior != null)
			{
				originalHash = prior.OriginalHash ?? prior.ScoreHash;
				slot = prior.ImportSlot;
			}
			string text12 = PairIdentity(chart, audio, originalHash, out scoreHash);
			text11 = text12;
			while (installing && prior == null && routes.ContainsKey(text11))
			{
				slot++;
				text11 = CopyId(text12, slot);
			}
			if (slot != 0)
			{
				text11 = CopyId(text12, slot);
			}
		}
		string text13 = "https://nova.local/data/" + text11 + "/";
		MusicInfo musicInfo = MusicInfo.Load(audio);
		ChartInfo chartInfo = ((chart == null) ? null : ChartInfo.Load(chart));
		ChartInfo.ChartMeta chartMeta = ((chartInfo == null) ? new ChartInfo.ChartMeta() : chartInfo.meta);
		string text14 = Path.GetFileNameWithoutExtension(text4);
		if (CI.Equals(text14, "score"))
		{
			text14 = new DirectoryInfo(dir).Name;
		}
		Dictionary<string, string> text15 = (flag ? SongFiles.Read(dir) : new Dictionary<string, string>());
		bool generated = SongFiles.Get(text15, "曲绘版本") != "";
		Func<string, string> func = (string k) => (!generated || chart == null) ? SongFiles.Get(text15, k) : null;
		Song song = new Song();
		song.id = text11;
		song.key = text14;
		song.title = First(chartMeta.title, func("曲名"), ReadTitle(p), musicInfo.Title, text14);
		song.artist = First(chartMeta.artist, func("曲师"), musicInfo.Artist);
		song.charter = First(chartMeta.charter, func("谱师"));
		song.illustrator = First(chartMeta.illustrator, func("画师"));
		song.difficulty = First(chartMeta.difficulty, func("难度"));
		song.level = First(chartMeta.level, func("定数"));
		song.source = text9;
		song.chart = ((chart == null) ? "" : (text13 + "score.json"));
		song.audio = text13 + "track" + Path.GetExtension(audio).ToLowerInvariant();
		song.art = ((text == null) ? "" : (text13 + "art/"));
		song.cover = "";
		song.bpm = chartInfo?.bpm ?? SongFiles.Tempo(text15);
		song.notes = chartInfo?.Count ?? 0;
		song.duration = musicInfo.Duration;
		Song song2 = song;
		Record record = new Record();
		record.Stamp = text5;
		record.Song = song2;
		record.Audio = audio;
		record.Score = chart;
		record.Art = text;
		record.Extra = text2;
		record.PathId = text10;
		record.ImportSlot = slot;
		record.ScoreHash = scoreHash;
		record.OriginalHash = originalHash;
		Record record2 = record;
		if (!string.IsNullOrWhiteSpace(chartMeta.cover))
		{
			string text16 = chartMeta.cover + ".png";
			record2.Image = ImageFile(record2, text16);
			if (record2.Image != null)
			{
				song2.cover = song2.art + Uri.EscapeDataString(text16);
			}
		}
		if (Regular(text6) && new FileInfo(text6).Length <= 33554432)
		{
			record2.Cover = text6;
			if (record2.Image == null || SongFiles.Get(text15, "曲绘来源") == "自备" || !generated || SongFiles.Get(text15, "曲绘版本") != File.GetLastWriteTimeUtc(text6).Ticks.ToString())
			{
				song2.cover = text13 + "cover.png";
			}
			song2.placeholder = record2.Image == null && generated && SongFiles.Get(text15, "曲绘来源") == "占位" && SongFiles.Get(text15, "曲绘版本") == File.GetLastWriteTimeUtc(text6).Ticks.ToString();
		}
		cache[text4] = record2;
		return record2;
	}

	private static string ImageFile(Record r, string leaf)
	{
		if (!Import.SafeName(leaf) || !CI.Equals(Path.GetExtension(leaf), ".png"))
		{
			return null;
		}
		string[] array = new string[2] { r.Art, r.Extra };
		foreach (string text in array)
		{
			if (text != null && Folder(text))
			{
				string text2 = Path.Combine(text, leaf);
				if (Regular(text2))
				{
					return text2;
				}
			}
		}
		return null;
	}

	public string Resolve(string[] parts)
	{
		if (parts.Length < 3 || parts[0] != "data")
		{
			return null;
		}
		if (!routes.TryGetValue(parts[1], out var value))
		{
			return null;
		}
		if (parts.Length == 4 && parts[2] == "art")
		{
			return ImageFile(value, parts[3]);
		}
		if (parts.Length != 3)
		{
			return null;
		}
		if (parts[2] == "cover.png" && Regular(value.Cover))
		{
			return value.Cover;
		}
		if (parts[2] == "score.json" && Regular(value.Score))
		{
			return value.Score;
		}
		if (parts[2] == Path.GetFileName(value.Song.audio) && Regular(value.Audio))
		{
			return value.Audio;
		}
		return null;
	}

	private IEnumerable<Record> Scan(string root, bool local)
	{
		if (!Folder(root))
		{
			yield break;
		}
		foreach (string dir in Enumerable.Concat(second: (from d in Directory.GetDirectories(root)
			where !Path.GetFileName(d).StartsWith(".")
			select d).OrderBy((string d) => d, CI), first: new string[1] { root }))
		{
			string[] files;
			try
			{
				if (!Folder(dir))
				{
					continue;
				}
				files = Directory.GetFiles(dir).Where(Regular).ToArray();
				goto IL_0120;
			}
			catch (IOException)
			{
			}
			catch (UnauthorizedAccessException)
			{
			}
			continue;
			IL_0120:
			List<string> sounds = files.Where(MusicInfo.Supported).ToList();
			if (sounds.Count == 0)
			{
				continue;
			}
			string[] scores = (from g in (from s in files.Where(IsChart)
					where !CI.Equals(Path.GetFileName(s), "recovery.pw")
					orderby (!CI.Equals(Path.GetExtension(s), ".pw")) ? 1 : 0
					select s).GroupBy((string s) => Path.GetFileNameWithoutExtension(s), CI)
				select g.First()).ToArray();
			HashSet<string> paired = new HashSet<string>(CI);
			try
			{
				string[] array = scores;
				foreach (string score in array)
				{
					string name = Path.GetFileNameWithoutExtension(score);
					string sound = Import.MatchAudio(sounds, name, dir != root && scores.Length == 1);
					if (sound != null && !paired.Contains(sound))
					{
						paired.Add(sound);
						Record item = QuietInspect(dir, score, sound, local);
						if (item != null)
						{
							yield return item;
						}
					}
				}
			}
			finally
			{
			}
			if (!local || scores.Length != 0)
			{
				continue;
			}
			foreach (string sound2 in sounds)
			{
				Record item2 = QuietInspect(dir, null, sound2, local: true);
				if (item2 != null)
				{
					yield return item2;
				}
			}
		}
	}

	private Record QuietInspect(string dir, string chart, string audio, bool local)
	{
		try
		{
			return Inspect(dir, chart, audio, local);
		}
		catch (Exception)
		{
			return null;
		}
	}

	public Song[] List()
	{
		lock (gate)
		{
			List<Record> list = new List<Record>();
			bool[] array = new bool[2] { true, false };
			foreach (bool flag in array)
			{
				try
				{
					list.AddRange(Scan(flag ? songs : editor, flag));
				}
				catch (IOException)
				{
				}
				catch (UnauthorizedAccessException)
				{
				}
			}
			Dictionary<string, Record> dictionary = new Dictionary<string, Record>();
			foreach (Record item in list)
			{
				IdentifyImport(item, create: false);
				dictionary[item.Song.id] = item;
			}
			routes = dictionary;
			return list.Select((Record r) => r.Song).ToArray();
		}
	}

	private static string PairIdentity(string chart, string audio, string originalHash, out string scoreHash)
	{
		string text;
		using (SHA256CryptoServiceProvider sHA256CryptoServiceProvider = new SHA256CryptoServiceProvider())
		{
			using (FileStream inputStream = ReadFile(chart))
			{
				scoreHash = Hash(sHA256CryptoServiceProvider.ComputeHash(inputStream));
			}
			using FileStream inputStream2 = ReadFile(audio);
			text = Hash(sHA256CryptoServiceProvider.ComputeHash(inputStream2));
		}
		string text2 = originalHash ?? scoreHash;
		if (text2 == "E24AA81735F20E1BDD383B8D2D75C8BC6E556319C15AF97043BD64C7BF876515" && text == "81483024A40F78A3E1C76DCA0662A92DCD24852E2043FADB47F9BE4505DF9095")
		{
			return "b8ca2e5e1ca994b1bc5f20cbc344";
		}
		return Id("zip/" + text2 + "/" + text);
	}

	private static string CopyId(string identity, int slot)
	{
		return Id("copy/" + identity + "/" + slot.ToString(CultureInfo.InvariantCulture));
	}

	private static bool ReadSlot(string path, string pathId, out int slot, out string originalHash)
	{
		slot = 0;
		originalHash = null;
		using StreamReader streamReader = new StreamReader(ReadFile(path));
		string text = streamReader.ReadLine();
		if ((text != "NotaNova ZIP 2" && text != "NotaNova ZIP 3") || streamReader.ReadLine() != pathId || !int.TryParse(streamReader.ReadLine(), NumberStyles.None, CultureInfo.InvariantCulture, out slot))
		{
			return false;
		}
		if (text == "NotaNova ZIP 2")
		{
			return true;
		}
		originalHash = streamReader.ReadLine();
		return originalHash != null && Regex.IsMatch(originalHash, "^[A-F0-9]{64}\\z");
	}

	private static bool PlainPath(string directory)
	{
		for (DirectoryInfo directoryInfo = new DirectoryInfo(directory); directoryInfo != null; directoryInfo = directoryInfo.Parent)
		{
			if (!Folder(directoryInfo.FullName))
			{
				return false;
			}
		}
		return true;
	}

	private static string Hash(byte[] bytes)
	{
		return BitConverter.ToString(bytes).Replace("-", "");
	}

	private static string Manifest(string dir, List<string> files, bool content)
	{
		StringBuilder stringBuilder = new StringBuilder();
		using SHA256CryptoServiceProvider sHA256CryptoServiceProvider = new SHA256CryptoServiceProvider();
		foreach (string item in files.OrderBy((string x) => x, StringComparer.Ordinal))
		{
			stringBuilder.Append(item.Substring(dir.Length + 1).Replace('\\', '/')).Append('\t');
			if (content)
			{
				using FileStream inputStream = new FileStream(item, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.SequentialScan);
				stringBuilder.Append(Hash(sHA256CryptoServiceProvider.ComputeHash(inputStream)));
			}
			else
			{
				FileInfo fileInfo = new FileInfo(item);
				stringBuilder.AppendFormat(CultureInfo.InvariantCulture, "{0}\t{1}", fileInfo.Length, fileInfo.LastWriteTimeUtc.Ticks);
			}
			stringBuilder.Append('\n');
		}
		return Hash(sHA256CryptoServiceProvider.ComputeHash(Encoding.UTF8.GetBytes(stringBuilder.ToString())));
	}

	private string CheckImport(Record r, bool create, bool verify)
	{
		if (r.Score == null || Originals.Contains(r.Song.id))
		{
			return null;
		}
		string directoryName = Path.GetDirectoryName(r.Score);
		string directoryName2 = Path.GetDirectoryName(directoryName);
		bool flag = shared && CI.Equals(directoryName2, editor);
		if ((!flag && !CI.Equals(directoryName2, songs)) || !CI.Equals(directoryName, Path.GetDirectoryName(r.Audio)))
		{
			return null;
		}
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(r.Score);
		if (!Import.SafeName(Path.GetFileName(directoryName)) || !CI.Equals(fileNameWithoutExtension, Path.GetFileNameWithoutExtension(r.Audio)) || (flag && !CI.Equals(fileNameWithoutExtension, Path.GetFileName(directoryName))) || !PlainPath(directoryName))
		{
			return null;
		}
		string text = Path.Combine(directoryName, ".notanova-import");
		bool flag2 = !create && r.PathId == "b8ca2e5e1ca994b1bc5f20cbc344" && r.Song.id == "b8ca2e5e1ca994b1bc5f20cbc344" && !File.Exists(text);
		if (!create && !flag2 && (!Regular(text) || new FileInfo(text).Length > 512))
		{
			return null;
		}
		HashSet<string> hashSet = new HashSet<string>(CI);
		hashSet.Add(Path.GetFileName(r.Score));
		hashSet.Add(Path.GetFileName(r.Audio));
		hashSet.Add("title.txt");
		HashSet<string> hashSet2 = hashSet;
		if (flag)
		{
			hashSet2.Add("cover.png");
			hashSet2.Add("info.txt");
		}
		string y = (CI.Equals(Path.GetExtension(r.Score), ".pw") ? "Art" : "imgs");
		List<string> list = new List<string>();
		bool flag3 = false;
		string[] fileSystemEntries = Directory.GetFileSystemEntries(directoryName);
		foreach (string text2 in fileSystemEntries)
		{
			if (Folder(text2))
			{
				if (flag3 || !CI.Equals(Path.GetFileName(text2), y))
				{
					return null;
				}
				flag3 = true;
				string[] fileSystemEntries2 = Directory.GetFileSystemEntries(text2);
				foreach (string text3 in fileSystemEntries2)
				{
					if (!Regular(text3) || !CI.Equals(Path.GetExtension(text3), ".png") || !Import.SafeName(Path.GetFileName(text3)) || list.Count >= 5010)
					{
						return null;
					}
					list.Add(text3);
				}
				continue;
			}
			if (!Regular(text2))
			{
				return null;
			}
			if (!(text2 == text) || create || flag2)
			{
				if (!hashSet2.Remove(Path.GetFileName(text2)))
				{
					return null;
				}
				list.Add(text2);
			}
		}
		if (hashSet2.Count != 0 || (flag && !flag3))
		{
			return null;
		}
		string text4 = ((r.OriginalHash == null) ? "NotaNova ZIP 2\n" : "NotaNova ZIP 3\n") + r.PathId + "\n" + r.ImportSlot.ToString(CultureInfo.InvariantCulture) + "\n" + ((r.OriginalHash == null) ? "" : (r.OriginalHash + "\n")) + r.Song.id + "\n" + Manifest(directoryName, list, content: false) + "\n";
		if (create)
		{
			string text5 = text4 + Manifest(directoryName, list, content: true);
			using FileStream stream = new FileStream(text, FileMode.CreateNew, FileAccess.Write, FileShare.None);
			using StreamWriter streamWriter = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			streamWriter.Write(text5);
			return text5;
		}
		string text6 = (flag2 ? (text4 + "50FAA08267E55B573081CF47045EAF57F598A382865E03F0C41F15966ACB01C5") : File.ReadAllText(text, Encoding.UTF8));
		if (text6.Length != text4.Length + 64 || !text6.StartsWith(text4, StringComparison.Ordinal))
		{
			return null;
		}
		if ((verify || (flag2 && text6 != r.ImportProof)) && text6 != text4 + Manifest(directoryName, list, content: true))
		{
			return null;
		}
		return text6;
	}

	private void IdentifyImport(Record r, bool create)
	{
		string text = null;
		try
		{
			text = CheckImport(r, create, verify: false);
		}
		catch (IOException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
		r.ImportProof = text;
		r.Song.imported = text != null;
		r.Song.chartSha256 = ((text != null && r.ScoreHash != null) ? r.ScoreHash.ToLowerInvariant() : null);
	}

	public bool Remove(string id)
	{
		lock (gate)
		{
			if (string.IsNullOrEmpty(id) || !routes.TryGetValue(id, out var value) || id != value.Song.id || !value.Song.imported || value.ImportProof == null || Originals.Contains(id))
			{
				return false;
			}
			try
			{
				if (CheckImport(value, create: false, verify: true) != value.ImportProof)
				{
					return false;
				}
				string directoryName = Path.GetDirectoryName(value.Score);
				string text = root;
				string text2 = DateTime.Now.ToString("yyyyMMdd-HHmmss-fffffff", CultureInfo.InvariantCulture);
				string[] array = new string[3]
				{
					"Backups",
					"已删除谱面",
					text2 + "-" + Guid.NewGuid().ToString("N").Substring(0, 8)
				};
				foreach (string path in array)
				{
					text = Path.Combine(text, path);
					Directory.CreateDirectory(text);
					if (!Folder(text))
					{
						return false;
					}
				}
				if (!PlainPath(text) || CheckImport(value, create: false, verify: false) != value.ImportProof)
				{
					return false;
				}
				Dictionary<string, Record> dictionary = new Dictionary<string, Record>(routes);
				dictionary.Remove(id);
				Directory.Move(directoryName, Path.Combine(text, Path.GetFileName(directoryName)));
				cache.Remove(value.Score);
				routes = dictionary;
				return true;
			}
			catch (IOException)
			{
			}
			catch (UnauthorizedAccessException)
			{
			}
			throw new InvalidOperationException("无法移到备份目录，请关闭占用这张谱面的程序后重试。");
		}
	}

	private static void Sync(Record r)
	{
		Song song = r.Song;
		SongFiles.Sync(Path.GetDirectoryName(r.Audio), r.Score, r.Audio, song.title, song.artist, song.charter, song.illustrator, song.difficulty, song.level, song.bpm, song.notes, r.Image, (r.Score == null) ? "音频估算" : "谱面");
	}

	public bool RememberTempo(string id, double bpm)
	{
		lock (gate)
		{
			if (!(bpm >= 40.0) || !(bpm <= 300.0) || !routes.TryGetValue(id, out var value) || value.Score != null || !CI.Equals(Path.GetDirectoryName(Path.GetDirectoryName(value.Audio)), songs))
			{
				return false;
			}
			value.Song.bpm = bpm;
			Sync(value);
			return true;
		}
	}

	private Record InstallCopy(string path, Record prior = null)
	{
		Import.Copy copy = Import.Install(path, songs, shared ? editor : null, prior?.Score, prior?.Audio);
		Record record = Inspect(copy.Folder, copy.Chart, copy.Audio, !shared || copy.Chart == null, installing: true, prior);
		if (shared)
		{
			Sync(record);
		}
		IdentifyImport(record, create: true);
		return record;
	}

	private Record Update(string path, string id)
	{
		if (!routes.TryGetValue(id, out var value) || id != value.Song.id || Originals.Contains(id) || !value.Song.imported || value.ImportProof == null || value.ScoreHash == null || CheckImport(value, create: false, verify: true) != value.ImportProof)
		{
			throw new InvalidDataException("原谱已改动或不是下载副本，已保留本地文件。");
		}
		string directoryName = Path.GetDirectoryName(value.Score);
		string directoryName2 = Path.GetDirectoryName(directoryName);
		bool flag = CI.Equals(directoryName2, songs);
		string text = Path.Combine(directoryName2, ".update-" + Guid.NewGuid().ToString("N"));
		string text2 = Path.Combine(text, "previous");
		Directory.CreateDirectory(text);
		bool flag2 = false;
		try
		{
			Library library = new Library(text, flag ? Path.Combine(text, "unused") : null);
			Record record = library.InstallCopy(path, value);
			Song song = value.Song;
			Song song2 = record.Song;
			if (!song2.imported || song2.id != id || song.title != song2.title || song.artist != song2.artist || song.charter != song2.charter || !CI.Equals(Path.GetExtension(value.Audio), Path.GetExtension(record.Audio)))
			{
				throw new InvalidDataException("新版与本地谱面不匹配，已保留原谱。");
			}
			string directoryName3 = Path.GetDirectoryName(record.Score);
			string text3 = Path.Combine(directoryName, Path.GetFileName(record.Score));
			string audio = Path.Combine(directoryName, Path.GetFileName(record.Audio));
			if (!PlainPath(text) || CheckImport(value, create: false, verify: true) != value.ImportProof)
			{
				throw new InvalidDataException("本地谱面已改动，请刷新曲库。");
			}
			Directory.Move(directoryName, text2);
			flag2 = true;
			bool flag3 = false;
			try
			{
				Directory.Move(directoryName3, directoryName);
				flag3 = true;
				cache.Remove(value.Score);
				cache.Remove(text3);
				Record record2 = Inspect(directoryName, text3, audio, flag);
				IdentifyImport(record2, create: false);
				if (record2.Song.id != id || record2.ImportProof != record.ImportProof || record2.ScoreHash != record.ScoreHash)
				{
					throw new InvalidDataException("新版校验失败，已恢复原谱。");
				}
				flag2 = false;
				return record2;
			}
			catch
			{
				cache.Remove(text3);
				if (flag3)
				{
					Directory.Move(directoryName, directoryName3);
				}
				Directory.Move(text2, directoryName);
				flag2 = false;
				throw;
			}
		}
		finally
		{
			try
			{
				if (!flag2 && PlainPath(text) && CI.Equals(Path.GetDirectoryName(text), directoryName2) && Path.GetFileName(text).StartsWith(".update-", StringComparison.Ordinal))
				{
					Directory.Delete(text, recursive: true);
				}
			}
			catch (IOException)
			{
			}
			catch (UnauthorizedAccessException)
			{
			}
		}
	}

	public string CoverFile(string id)
		{
			return routes.TryGetValue(id, out var r) ? (Regular(r.Cover) ? r.Cover : r.Image) : null;
		}

		public Song Install(string path, string existingLocalId = null)
	{
		lock (gate)
		{
			if (routes.Count == 0)
			{
				List();
			}
			Record record = ((existingLocalId == null) ? InstallCopy(path) : Update(path, existingLocalId));
			Dictionary<string, Record> dictionary = new Dictionary<string, Record>(routes);
			dictionary[record.Song.id] = record;
			routes = dictionary;
			return record.Song;
		}
	}
}
}
