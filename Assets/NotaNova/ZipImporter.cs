// Song ZIP import: Native File Picker chooses the file (Android / iOS),
// SharpZipLib reads and checks it, then Library.Install adds the song.
using System;
using System.IO;
using ICSharpCode.SharpZipLib.Zip;

namespace NotaNova
{
    static class ZipImporter
    {
        const int MaxFiles = 5000;
        const long MaxFileSize = 256L << 20, MaxTotalSize = 1024L << 20, MaxZipSize = 512L << 20;

#if UNITY_ANDROID || UNITY_IOS
        // Calls picked with a local copy of the chosen file
        public static void Pick(Action<string> picked, Action<string> status)
        {
            if (NativeFilePicker.IsFilePickerBusy()) return;
            NativeFilePicker.PickFile(path =>
            {
                if (string.IsNullOrEmpty(path)) status("已取消选择");
                else if (!path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) status("请选择 ZIP 文件");
                else picked(path);
            }, NativeFilePicker.ConvertExtensionToFileType("zip"));
        }
#endif

        // Rewrites the archive as a clean UTF-8 ZIP in the cache folder. The caller deletes its folder.
        public static string Clean(string source, string cacheFolder)
        {
            var info = new FileInfo(source);
            if (!info.Exists) throw new FileNotFoundException("找不到 ZIP 文件");
            if (info.Length == 0) throw new InvalidDataException("ZIP 文件为空");
            if (info.Length > MaxZipSize) throw new InvalidDataException("ZIP 文件超过大小限制");

            var folder = Path.Combine(cacheFolder, "import_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var target = Path.Combine(folder, Path.GetFileName(source));
            try
            {
                // Chinese ZIP tools often store GBK names without saying so
                using (var input = Open(source))
                    Copy(input, target);
                return target;
            }
            catch
            {
                Directory.Delete(folder, true);
                throw;
            }
        }

        static ZipFile Open(string path)
        {
            var zip = new ZipFile(File.OpenRead(path), false, StringCodec.FromCodePage(65001));
            bool garbled = false;
            foreach (ZipEntry entry in zip) garbled |= entry.Name.IndexOf('\uFFFD') >= 0;
            if (!garbled) return zip;
            try
            {
                var gbk = StringCodec.FromCodePage(936);
                zip.Close();
                return new ZipFile(File.OpenRead(path), false, gbk);
            }
            catch (Exception e) when (e is NotSupportedException || e is ArgumentException)
            {
                return new ZipFile(File.OpenRead(path), false, StringCodec.FromCodePage(65001));
            }
        }

        static void Copy(ZipFile zip, string target)
        {
            if (zip.Count > MaxFiles) throw new InvalidDataException("ZIP 内文件数量超过限制");
            long total = 0;
            var buffer = new byte[81920];
            using (var output = new ZipOutputStream(File.Create(target)))
            {
                output.UseZip64 = UseZip64.Off;
                output.SetLevel(1);
                foreach (ZipEntry entry in zip)
                {
                    if (!entry.IsFile) continue;
                    var name = entry.Name.Replace('\\', '/');
                    if (name.Length == 0 || name.StartsWith("/") || name.Contains(":") || Array.IndexOf(name.Split('/'), "..") >= 0)
                        throw new InvalidDataException("ZIP 包含不安全路径：" + entry.Name);
                    if (entry.IsCrypted) throw new InvalidDataException("不支持加密的 ZIP");

                    output.PutNextEntry(new ZipEntry(name) { IsUnicodeText = true });
                    using (var stream = zip.GetInputStream(entry))
                    {
                        long written = 0;
                        int read;
                        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            // count the real bytes: the sizes in the header can lie
                            written += read; total += read;
                            if (written > MaxFileSize || total > MaxTotalSize)
                                throw new InvalidDataException("解压大小超过限制");
                            output.Write(buffer, 0, read);
                        }
                    }
                    output.CloseEntry();
                }
            }
        }
    }
}
