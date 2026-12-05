namespace RailwayRenaissance.UI.Tablet.Apps
{
    /// <summary>
    /// What the music app can do on this build. Importing files (the Win32 file dialog), the online sources (local Node services next to the game)
    /// and the stage video export (Media Foundation or ffmpeg.exe) are Windows only; on other platforms their entries are hidden or say so,
    /// instead of buttons that do nothing or fail after a wait.
    /// </summary>
    public static class MusicPlatform
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        public static readonly bool Desktop = true;
#else
        public static readonly bool Desktop = false;
#endif
        public const string DesktopOnlyNote = "这项功能需要电脑上的本地组件，目前只在 Windows 版可用。";
    }
}
