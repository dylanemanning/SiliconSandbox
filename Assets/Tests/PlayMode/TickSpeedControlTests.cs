// TickSpeedControlTests.cs — PlayMode tests for the pause menu's tick speed row.

using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class TickSpeedControlTests
{
    private bool hadSavedSpeed;
    private float savedSpeed;

    [SetUp]
    public void RememberSavedSpeed()
    {
        hadSavedSpeed = PlayerPrefs.HasKey(TickSpeedSettings.PrefsKey);
        savedSpeed = PlayerPrefs.GetFloat(TickSpeedSettings.PrefsKey, TickSpeedSettings.Default);
        PlayerPrefs.DeleteKey(TickSpeedSettings.PrefsKey);
        WorldSaveSystem.PendingWorldName = "TC_TickSpeed_" + System.Guid.NewGuid().ToString("N");
    }

    [UnityTearDown]
    public IEnumerator RestoreSavedSpeed()
    {
        if (hadSavedSpeed) PlayerPrefs.SetFloat(TickSpeedSettings.PrefsKey, savedSpeed);
        else PlayerPrefs.DeleteKey(TickSpeedSettings.PrefsKey);
        PlayerPrefs.Save();
        if (SimulationDriver.Instance != null) SimulationDriver.Instance.TicksPerSecond = TickSpeedSettings.Saved;
        WorldSaveSystem.PendingWorldName = null;
        Time.timeScale = 1f;
        yield return SceneManager.LoadSceneAsync("EmptyScene");
        yield return null;
    }

    private static IEnumerator LoadGameplay()
    {
        yield return SceneManager.LoadSceneAsync("SampleScene");
        yield return null;
        yield return null;
    }

    private static TickSpeedControl FindRow()
    {
        Transform container = TickSpeedControl.FindPauseButtonContainer();
        Assert.IsNotNull(container, "The pause menu's button container was not found.");
        Transform row = container.Find(TickSpeedControl.RowName);
        Assert.IsNotNull(row, "The pause menu should have a tick speed row.");
        return row.GetComponent<TickSpeedControl>();
    }

    [UnityTest]
    public IEnumerator PauseMenuTickSpeed_ChangesTheSimulationRate_AndRemembersIt()
    {
        yield return LoadGameplay();
        Object.FindFirstObjectByType<PauseManager>().PauseGame();
        yield return null;

        TickSpeedControl row = FindRow();
        Assert.AreEqual(TickSpeedSettings.Default, SimulationDriver.Instance.TicksPerSecond);
        StringAssert.Contains("20/s", row.Label.text);

        row.FasterButton.onClick.Invoke();
        Assert.AreEqual(50f, SimulationDriver.Instance.TicksPerSecond);
        StringAssert.Contains("50/s", row.Label.text);

        row.SlowerButton.onClick.Invoke();
        row.SlowerButton.onClick.Invoke();
        Assert.AreEqual(10f, SimulationDriver.Instance.TicksPerSecond);
        StringAssert.Contains("10/s", row.Label.text);

        // A new world (scene load) keeps the chosen speed.
        Object.FindFirstObjectByType<PauseManager>().ResumeGame();
        WorldSaveSystem.PendingWorldName = "TC_TickSpeed_" + System.Guid.NewGuid().ToString("N");
        yield return LoadGameplay();
        Assert.AreEqual(10f, SimulationDriver.Instance.TicksPerSecond);
        StringAssert.Contains("10/s", FindRow().Label.text);
        LogAssert.NoUnexpectedReceived();
    }

    [UnityTest]
    public IEnumerator SlowerAndFasterButtons_DisableAtTheEndsOfTheRange()
    {
        yield return LoadGameplay();
        Object.FindFirstObjectByType<PauseManager>().PauseGame();
        yield return null;
        TickSpeedControl row = FindRow();

        TickSpeedSettings.Set(TickSpeedSettings.Min);
        Assert.IsFalse(row.SlowerButton.interactable);
        Assert.IsTrue(row.FasterButton.interactable);

        TickSpeedSettings.Set(TickSpeedSettings.Max);
        Assert.IsTrue(row.SlowerButton.interactable);
        Assert.IsFalse(row.FasterButton.interactable);
    }

    [UnityTest]
    public IEnumerator TickSpeedRow_SitsRightBelowResume()
    {
        yield return LoadGameplay();
        PauseManager pauseManager = Object.FindFirstObjectByType<PauseManager>();
        Assert.IsNotNull(pauseManager.ResumeButton, "The pause menu should have a Resume button.");

        Transform row = pauseManager.ButtonContainer.Find(TickSpeedControl.RowName);
        Assert.IsNotNull(row);
        Assert.AreEqual(pauseManager.ResumeButton.transform.GetSiblingIndex() + 1, row.GetSiblingIndex());
    }

    [UnityTest]
    public IEnumerator OnlyOneRowIsAdded_HoweverOftenTheSceneLoads()
    {
        yield return LoadGameplay();
        yield return LoadGameplay();
        Transform container = TickSpeedControl.FindPauseButtonContainer();
        int rows = 0;
        foreach (Transform child in container)
        {
            if (child.name == TickSpeedControl.RowName) rows++;
        }
        Assert.AreEqual(1, rows);
    }
}
