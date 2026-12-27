#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.Runtime.InteropServices;

namespace NotaNova
{
    // The same Windows "open file" dialog the original app shows
    static class FileDialog
    {
        [StructLayout(LayoutKind.Sequential)]
        struct OpenFileName
        {
            public int size; public IntPtr owner, instance, filter, customFilter;
            public int maxCustomFilter, filterIndex; public IntPtr file; public int maxFile;
            public IntPtr fileTitle; public int maxFileTitle; public IntPtr initialDir, title;
            public int flags; public short fileOffset, extensionOffset;
            public IntPtr defExt, custData, hook, template, reserved; public int reserved2, flagsEx;
        }

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode)]
        static extern bool GetOpenFileNameW(ref OpenFileName o);
        [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();

        public static string OpenZip()
        {
            const int max = 4096;
            var o = new OpenFileName { size = Marshal.SizeOf(typeof(OpenFileName)), owner = GetActiveWindow(), maxFile = max, flags = 0x81808 };
            o.filter = Marshal.StringToHGlobalUni("单曲谱包 (*.zip)\0*.zip\0\0");
            o.title = Marshal.StringToHGlobalUni("选择包含谱面和音乐的单曲 ZIP");
            o.file = Marshal.AllocHGlobal(max * 2);
            Marshal.WriteInt16(o.file, 0);
            try { return GetOpenFileNameW(ref o) ? Marshal.PtrToStringUni(o.file) : ""; }
            finally { Marshal.FreeHGlobal(o.filter); Marshal.FreeHGlobal(o.title); Marshal.FreeHGlobal(o.file); }
        }
    }
}
#endif
