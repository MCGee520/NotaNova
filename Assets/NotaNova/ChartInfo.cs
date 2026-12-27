using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;

namespace NotaNova
{

[DataContract]
internal sealed class ChartInfo
{
	[DataContract]
	internal sealed class Rail
	{
		[DataMember]
		public Hit[] noteList;
	}

	[DataContract]
	internal sealed class Hit
	{
		[DataMember]
		public bool fake;

		[DataMember]
		public int type;

		[DataMember]
		public double time;

		[DataMember]
		public double duration;
	}

	[DataContract]
	internal sealed class ChartMeta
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

	[DataMember]
	public ChartMeta meta;

	[DataMember]
	public double bpm;

	[DataMember]
	public Rail[] judgelineList;

	public int Count { get; private set; }

	public static ChartInfo Load(string path)
	{
		using FileStream fileStream = Library.ReadFile(path);
		if (fileStream.Length < 2 || fileStream.Length > 50331648)
		{
			throw new InvalidDataException("谱面大小无效。");
		}
		if (fileStream.ReadByte() != 239 || fileStream.ReadByte() != 187 || fileStream.ReadByte() != 191)
		{
			fileStream.Position = 0L;
		}
		ChartInfo chartInfo;
		try
		{
			XmlDictionaryReaderQuotas xmlDictionaryReaderQuotas = new XmlDictionaryReaderQuotas();
			xmlDictionaryReaderQuotas.MaxDepth = 80;
			xmlDictionaryReaderQuotas.MaxStringContentLength = 1000000;
			xmlDictionaryReaderQuotas.MaxArrayLength = 120000;
			xmlDictionaryReaderQuotas.MaxBytesPerRead = 16384;
			xmlDictionaryReaderQuotas.MaxNameTableCharCount = 16384;
			XmlDictionaryReaderQuotas quotas = xmlDictionaryReaderQuotas;
			using XmlDictionaryReader xmlDictionaryReader = JsonReaderWriterFactory.CreateJsonReader(fileStream, Encoding.UTF8, quotas, null);
			chartInfo = (ChartInfo)new DataContractJsonSerializer(typeof(ChartInfo)).ReadObject(xmlDictionaryReader);
			if (!xmlDictionaryReader.EOF && xmlDictionaryReader.Read())
			{
				throw new InvalidDataException("谱面包含多余内容。");
			}
		}
		catch (Exception innerException)
		{
			throw new InvalidDataException("谱面 JSON 无法解析，请检查格式。", innerException);
		}
		if (chartInfo == null || chartInfo.judgelineList == null || chartInfo.judgelineList.Length == 0 || !(chartInfo.bpm > 0.0) || !(chartInfo.bpm <= 100000.0))
		{
			throw new InvalidDataException("缺少有效的 BPM 或判定线，请选择织拍兼容的谱面。");
		}
		Rail[] array = chartInfo.judgelineList;
		foreach (Rail rail in array)
		{
			if (rail == null)
			{
				throw new InvalidDataException("判定线为空。");
			}
			if (rail.noteList == null)
			{
				continue;
			}
			Hit[] noteList = rail.noteList;
			foreach (Hit hit in noteList)
			{
				if (hit == null || hit.type < 0 || hit.type > 2 || !Finite(hit.time) || !Finite(hit.duration))
				{
					throw new InvalidDataException("谱面含有无效音符。");
				}
				if (!hit.fake)
				{
					chartInfo.Count++;
				}
			}
		}
		if (chartInfo.Count == 0)
		{
			throw new InvalidDataException("谱面没有可游玩的音符。");
		}
		chartInfo.meta = chartInfo.meta ?? new ChartMeta();
		chartInfo.judgelineList = null;
		return chartInfo;
	}

	private static bool Finite(double v)
	{
		if (!double.IsInfinity(v))
		{
			return !double.IsNaN(v);
		}
		return false;
	}
}
}
