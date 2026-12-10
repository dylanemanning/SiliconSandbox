// TickSpeedControl.cs — the pause menu's tick speed row.
//
// [ - ]  Tick speed: 20/s  [ + ]  — steps the simulation speed through
// TickSpeedSettings.Presets (Simulation/TickSpeedSettings.cs).
//
// The row adds itself to the pause menu, right below Resume, whenever a scene
// with a PauseManager loads, so the scene file doesn't need editing.

using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The pause menu row: [ Slower ]  Tick speed: 20/s  [ Faster ]
public class TickSpeedControl : MonoBehaviour
{
    public const string RowName = "TickSpeedRow";

    public TMP_Text Label { get; private set; }
    public Button SlowerButton { get; private set; }
    public Button FasterButton { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InstallOnSceneLoads()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TickSpeedSettings.ApplySaved();
        PauseManager pauseManager = FindPauseManager();
        if (pauseManager == null) return;
        Button resume = pauseManager.ResumeButton;
        AddTo(pauseManager.ButtonContainer, resume != null ? resume.transform : null);
    }

    private static PauseManager FindPauseManager() =>
        UnityEngine.Object.FindFirstObjectByType<PauseManager>(FindObjectsInactive.Include);

    // The pause menu's button column (PauseManager.ButtonContainer), even while
    // the panel is hidden. Null when the scene has no pause menu.
    public static Transform FindPauseButtonContainer()
    {
        PauseManager pauseManager = FindPauseManager();
        return pauseManager != null ? pauseManager.ButtonContainer : null;
    }

    // Adds the row right below `after` (the Resume button), or below the first
    // button when `after` isn't in the container, and returns it. Does nothing
    // if the container already has one.
    public static TickSpeedControl AddTo(Transform container, Transform after = null)
    {
        if (container == null) return null;
        Transform existing = container.Find(RowName);
        if (existing != null) return existing.GetComponent<TickSpeedControl>();

        Button template = container.GetComponentInChildren<Button>(true);
        if (template == null) return null;
        if (after == null || after.parent != container) after = template.transform;

        GameObject row = new GameObject(RowName, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        row.transform.SetParent(container, false);
        row.transform.SetSiblingIndex(after.GetSiblingIndex() + 1);

        RectTransform templateRect = template.GetComponent<RectTransform>();
        float height = templateRect != null && templateRect.rect.height > 1f ? templateRect.rect.height : 75f;
        // The menu styler turns off childControlHeight on the button column, so
        // the row's own height is what the column uses.
        ((RectTransform)row.transform).sizeDelta = new Vector2(0f, height);
        LayoutElement rowLayout = row.GetComponent<LayoutElement>();
        rowLayout.minHeight = height;
        rowLayout.preferredHeight = height;
        rowLayout.flexibleHeight = 0f;

        HorizontalLayoutGroup layout = row.GetComponent<HorizontalLayoutGroup>();
        layout.spacing = 10f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = true;

        TickSpeedControl control = row.AddComponent<TickSpeedControl>();
        control.SlowerButton = CreateButton(template, row.transform, "TickSlowerButton", "-", control.Slower);

        GameObject labelObject = new GameObject("TickSpeedText", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
        labelObject.transform.SetParent(row.transform, false);
        TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
        TMP_Text templateText = template.GetComponentInChildren<TMP_Text>(true);
        if (templateText != null) label.font = templateText.font;
        label.fontSize = 30f;
        label.enableAutoSizing = true;
        label.fontSizeMin = 14f;
        label.fontSizeMax = 30f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.raycastTarget = false;
        LayoutElement labelLayout = labelObject.GetComponent<LayoutElement>();
        labelLayout.flexibleWidth = 1f;
        labelLayout.minWidth = 160f;
        control.Label = label;

        control.FasterButton = CreateButton(template, row.transform, "TickFasterButton", "+", control.Faster);
        control.Refresh(TickSpeedSettings.Current);
        return control;
    }

    public void Slower() => TickSpeedSettings.Set(TickSpeedSettings.Slower(TickSpeedSettings.Current));

    public void Faster() => TickSpeedSettings.Set(TickSpeedSettings.Faster(TickSpeedSettings.Current));

    private void OnEnable()
    {
        TickSpeedSettings.Changed += Refresh;
        Refresh(TickSpeedSettings.Current);
    }

    private void OnDisable() => TickSpeedSettings.Changed -= Refresh;

    private void Refresh(float ticksPerSecond)
    {
        if (Label != null) Label.text = TickSpeedSettings.Describe(ticksPerSecond);
        if (SlowerButton != null) SlowerButton.interactable = ticksPerSecond > TickSpeedSettings.Min + 0.001f;
        if (FasterButton != null) FasterButton.interactable = ticksPerSecond < TickSpeedSettings.Max - 0.001f;
    }

    private static Button CreateButton(Button template, Transform parent, string name, string caption, Action onClick)
    {
        Button button = Instantiate(template, parent);
        button.name = name;
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(() => onClick());
        TMP_Text text = button.GetComponentInChildren<TMP_Text>(true);
        if (text != null) text.text = caption;

        LayoutElement layout = button.GetComponent<LayoutElement>();
        if (layout == null) layout = button.gameObject.AddComponent<LayoutElement>();
        layout.minWidth = 80f;
        layout.preferredWidth = 80f;
        layout.flexibleWidth = 0f;
        return button;
    }
}
