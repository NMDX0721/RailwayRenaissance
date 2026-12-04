using System;
using System.Runtime.InteropServices;
using System.Text;

namespace RailwayRenaissance.UI.Tablet.Apps
{
    /// <summary>Windows "save as" window (comdlg32) for choosing where an exported video goes. Null on cancel or on other platforms.</summary>
    public static class MusicVideoSaveDialog
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        class SaveFileName
        {
            public int structSize = Marshal.SizeOf(typeof(SaveFileName));
            public IntPtr owner, instance;
            public string filter, customFilter;
            public int maxCustomFilter, filterIndex;
            public StringBuilder file;
            public int maxFile;
            public StringBuilder fileTitle;
            public int maxFileTitle;
            public string initialDir, title;
            public int flags;
            public short fileOffset, fileExtension;
            public string defExt;
            public IntPtr custData, hook;
            public string templateName;
            public IntPtr reserved;
            public int reserved2, flagsEx;
        }

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool GetSaveFileName([In, Out] SaveFileName ofn);
        [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
#endif

        public static string Pick(string suggestedPath)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try
            {
                var file = new StringBuilder(System.IO.Path.GetFileName(suggestedPath ?? ""), 1024);
                var dialog = new SaveFileName
                {
                    owner = GetActiveWindow(), filter = "MP4 视频 (*.mp4)\0*.mp4\0\0", filterIndex = 1, file = file, maxFile = 1024,
                    fileTitle = new StringBuilder(260), maxFileTitle = 260,
                    initialDir = System.IO.Path.GetDirectoryName(suggestedPath ?? "") ?? Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
                    title = "选择视频保存位置", defExt = "mp4",
                    flags = 0x00080000 | 0x00000002 | 0x00000800 | 0x00000008,   // EXPLORER | OVERWRITEPROMPT | PATHMUSTEXIST | NOCHANGEDIR
                };
                return GetSaveFileName(dialog) ? dialog.file.ToString() : null;
            }
            catch (Exception) { return null; }
#else
            return null;
#endif
        }
    }
}
