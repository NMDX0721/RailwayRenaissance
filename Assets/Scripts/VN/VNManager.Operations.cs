using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

public partial class VNManager
{
    private OperationsStory.Episode operationsEpisode;
    private BookmarkManager.Bookmark worldBookmark;
    private Action operationsReturn;
    private float operationsPanelSort;
    private bool returningFromOperations;

    public static bool OperationsEpisodeActive => Instance != null && Instance.operationsEpisode != null;
    public static bool WorldReadingActive => Instance != null && Instance.ReadingInWorld;
    private bool ReadingInWorld => operationsEpisode != null || worldBookmark != null;

    public static bool TryReplayWorldBookmark(BookmarkManager.Bookmark bookmark, Action onReturn)
    {
        if (!BookmarkManager.IsPlayable(bookmark) || WorldReadingActive || (Instance != null && Instance.isScriptRunning))
            return false;
        var manager = Instance;
        if (manager == null)
            manager = new GameObject("WorldBookmarkVNManager").AddComponent<VNManager>();
        manager.worldBookmark = bookmark;
        manager.OpenWorldReader(onReturn);
        return true;
    }

    public static bool TryStartOperationsEpisode(OperationsStory.Episode episode, Action onReturn)
    {
        if (episode == null || OperationsStory.Pending(GameData.GetDay()) != episode ||
            WorldReadingActive || (Instance != null && Instance.isScriptRunning))
            return false;
        if (Resources.Load<TextAsset>("Scripts/" + episode.Script) == null) return false;

        var manager = Instance;
        if (manager == null)
            manager = new GameObject("OperationsVNManager").AddComponent<VNManager>();
        manager.operationsEpisode = episode;
        manager.OpenWorldReader(onReturn);
        return true;
    }

    private void OpenWorldReader(Action onReturn)
    {
        operationsReturn = onReturn;
        if (GameMainUI.OverlayActive) GameMainUI.HideOverlayImmediate();
        else GameMainUI.Instance?.Hide();
        if (uiDoc != null) StartCoroutine(ShowWorldReaderNextFrame());
    }

    private IEnumerator ShowWorldReaderNextFrame()
    {
        yield return null;
        RestoreVNUI();
        uiDoc.rootVisualElement.style.display = DisplayStyle.Flex;
        if (uiDoc.panelSettings != null)
        {
            operationsPanelSort = uiDoc.panelSettings.sortingOrder;
            uiDoc.panelSettings.sortingOrder = Mathf.Max(120, operationsPanelSort);
        }
        SetupGameCursor();
        SetOperationsMenu(true);
        VN_ReplayInjected = worldBookmark != null;
        if (worldBookmark != null)
            StartScriptAt(worldBookmark.scriptName, worldBookmark.sceneIndex, worldBookmark.dialogueIndex, worldBookmark.variables);
        else
        {
            RestoreVariableState(OperationsStory.CaptureChoices());
            StartScriptInternal(operationsEpisode.Script, true);
        }
        if (!isScriptRunning)
            FinishOperationsEpisode(false);
    }

    private void SetOperationsMenu(bool reading)
    {
        var skip = menuExpandedContainer?.Q<VisualElement>("vn-skip-btn");
        if (skip != null) skip.style.display = reading ? DisplayStyle.None : DisplayStyle.Flex;
        var bookmark = uiDoc?.rootVisualElement.Q<VisualElement>("vn-bookmark-btn");
        if (bookmark != null) bookmark.style.display = reading ? DisplayStyle.None : DisplayStyle.Flex;
    }

    private void FinishOperationsEpisode(bool completed)
    {
        if (returningFromOperations) return;
        returningFromOperations = true;
        if (completed && operationsEpisode != null)
        {
            OperationsStory.Complete(operationsEpisode, CaptureVariableState());
            StoryArchiveProgress.CompleteEpisode(operationsEpisode.Script);
            DayLoopController.SaveOperations();
        }
        ResetLineVoice();
        fullScreenNews?.Dismiss();
        RestoreVNUI();
        CleanupForTablet();
        SetOperationsMenu(false);
        if (uiDoc.panelSettings != null) uiDoc.panelSettings.sortingOrder = operationsPanelSort;
        StartCoroutine(ReturnFromOperationsEpisode());
    }

    private IEnumerator ReturnFromOperationsEpisode()
    {
        yield return null;
        var onReturn = operationsReturn;
        operationsReturn = null;
        operationsEpisode = null;
        worldBookmark = null;
        VN_ReplayInjected = false;
        returningFromOperations = false;
        onReturn?.Invoke();
    }
}
