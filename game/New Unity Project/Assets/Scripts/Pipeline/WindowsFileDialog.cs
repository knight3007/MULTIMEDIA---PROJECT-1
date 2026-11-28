using System;
using System.Runtime.InteropServices;

namespace MP1.Pipeline
{
    public static class WindowsFileDialog
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct OpenFileName
        {
            public int size; public IntPtr owner, instance;
            [MarshalAs(UnmanagedType.LPWStr)] public string filter, customFilter;
            public int maxCustomFilter, filterIndex;
            public IntPtr file; public int maxFile;
            public IntPtr fileTitle; public int maxFileTitle;
            [MarshalAs(UnmanagedType.LPWStr)] public string initialDir, title;
            public int flags; public short fileOffset, fileExtension;
            [MarshalAs(UnmanagedType.LPWStr)] public string defExt;
            public IntPtr custData, hook; public string templateName;
            public IntPtr reserved; public int reservedInt, flagsEx;
        }
        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetOpenFileNameW")]
        static extern bool GetOpenFileName(ref OpenFileName file);
#endif
        public static string ChooseXlsx()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            IntPtr buffer = Marshal.AllocHGlobal(32768 * 2);
            try
            {
                for (int i = 0; i < 32768; i++) Marshal.WriteInt16(buffer, i * 2, 0);
                var file = new OpenFileName { size = Marshal.SizeOf<OpenFileName>(), file = buffer, maxFile = 32768,
                    filter = "Excel (*.xlsx)\0*.xlsx\0\0", title = "Chọn tệp Excel", flags = 0x80000 | 0x1000 | 0x800, defExt = "xlsx" };
                return GetOpenFileName(ref file) ? Marshal.PtrToStringUni(buffer) : null;
            }
            finally { Marshal.FreeHGlobal(buffer); }
#else
            return null;
#endif
        }
    }
}
