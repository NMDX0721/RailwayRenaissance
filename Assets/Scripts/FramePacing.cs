using UnityEngine;

// The frame rate choice as one value over the same saved keys the tablet settings use (VSync, CustomFPS, TargetFPS):
// 0 = follow the display's refresh (vertical sync), otherwise a cap in frames per second.
public static class FramePacing
{
    public static int Cap => PlayerPrefs.GetInt("CustomFPS", 1) == 1 && PlayerPrefs.GetInt("VSync", 0) == 0 ? PlayerPrefs.GetInt("TargetFPS", 60) : 0;

    public static void Set(int cap)
    {
        bool sync = cap <= 0;
        PlayerPrefs.SetInt("VSync", sync ? 1 : 0);
        PlayerPrefs.SetInt("CustomFPS", sync ? 0 : 1);
        if (!sync) PlayerPrefs.SetInt("TargetFPS", cap);
        PlayerPrefs.Save();
        QualitySettings.vSyncCount = sync ? 1 : 0;
        Application.targetFrameRate = sync ? -1 : cap;
    }
}
