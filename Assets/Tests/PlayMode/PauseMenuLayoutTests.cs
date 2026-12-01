// PauseMenuLayoutTests.cs — the pause panel stacks title, world name and buttons
// top down, and the last button stays above the hotbar.

using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class PauseMenuLayoutTests
{
    [SetUp]
    public void UseFreshWorld() =>
        WorldSaveSystem.PendingWorldName = "TC_PauseLayout_" + System.Guid.NewGuid().ToString("N");

    [UnityTearDown]
    public IEnumerator Clean()
    {
        WorldSaveSystem.PendingWorldName = null;
        Time.timeScale = 1f;
        yield return SceneManager.LoadSceneAsync("EmptyScene");
    }

    private static Vector3[] Corners(RectTransform rect)
    {
        var corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        return corners; // overlay canvas: screen pixels, [0] bottom-left, [1] top-left
    }

    [UnityTest]
    public IEnumerator PausePanel_StacksTitleWorldNameAndButtons_AboveTheHotbar()
    {
        yield return SceneManager.LoadSceneAsync("SampleScene");
        yield return null;
        PauseManager pause = Object.FindFirstObjectByType<PauseManager>();
        pause.PauseGame();
        yield return null;

        Transform panel = TickSpeedControl.FindPauseButtonContainer().parent;
        var title = (RectTransform)panel.Find("Title");
        var worldName = (RectTransform)panel.Find("currentWorldName");
        var buttons = (RectTransform)panel.Find("Button Container");

        float titleBottom = Corners(title)[0].y;
        float nameTop = Corners(worldName)[1].y;
        float nameBottom = Corners(worldName)[0].y;
        float buttonsTop = Corners(buttons)[1].y;
        float buttonsBottom = Corners(buttons)[0].y;

        Assert.AreEqual(titleBottom, nameTop, 1f, "the world name sits right under the title");
        Assert.Greater(nameBottom, buttonsTop, "the buttons start below the world name");
        Assert.Less(nameBottom - buttonsTop, 40f, "and close to it");

        float hotbarTop = Object.FindObjectsByType<HotbarSlot>(FindObjectsSortMode.None)
            .Where(s => s.isActiveAndEnabled && s.transform is RectTransform)
            .Select(s => Corners((RectTransform)s.transform)[1].y)
            .DefaultIfEmpty(0f)
            .Max();
        bool atMinimumScale = buttons.localScale.y <= 0.4f + 0.001f;
        Assert.IsTrue(buttonsBottom >= hotbarTop || atMinimumScale,
            $"the last button (bottom {buttonsBottom}) clears the hotbar (top {hotbarTop})");

        pause.ResumeGame();
        LogAssert.NoUnexpectedReceived();
    }
}
