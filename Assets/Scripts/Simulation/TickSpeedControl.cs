// TickSpeedControl.cs — change the simulation speed in game.
//
// One tick is one gate's propagation delay (SimulationDriver, #10). The tick
// rate decides how fast signals visibly ripple through a circuit: slow it down
// to watch a ripple-carry adder or a latch settle one gate at a time, speed it
// up for big circuits.
//
// The pause menu gets a "Tick speed" row with slower / faster buttons that step
// through Presets. The choice is saved in PlayerPrefs and applied to the
// SimulationDriver whenever a scene loads, so it carries across worlds and
// sessions.
//
// The row adds itself to the pause menu when a scene with a PauseManager loads,
// so neither the scene nor PauseManager needs editing.

using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class TickSpeedSettings
{
    // Ticks per second the buttons step through. The driver default (20) is one.
    public static readonly float[] Presets = { 1f, 2f, 5f, 10f, 20f, 50f, 100f };
    public const float Default = 20f;
    public const string PrefsKey = "Simulation.TicksPerSecond";

    public static float Min => Presets[0];
    public static float Max => Presets[Presets.Length - 1];

    // Raised after the speed changes, with the new ticks per second.
    public static event Action<float> Changed;

    // The next preset above `current` (the top preset stays where it is).
    public static float Faster(float current)
    {
        foreach (float preset in Presets)
        {
            if (preset > current + 0.001f) return preset;
        }
        return Max;
    }

    // The next preset below `current` (the bottom preset stays where it is).
    public static float Slower(float current)
    {
        for (int index = Presets.Length - 1; index >= 0; index--)
        {
            if (Presets[index] < current - 0.001f) return Presets[index];
        }
        return Min;
    }

    // Any stored or typed value made safe: NaN/infinity give the default, the
    // rest is clamped to [Min, Max].
    public static float Sanitize(float value)
    {
        if (float.IsNaN(value) || float.IsInfinity(value)) return Default;
        return Mathf.Clamp(value, Min, Max);
    }

    public static float Saved => Sanitize(PlayerPrefs.GetFloat(PrefsKey, Default));

    // The speed in use: the running driver's, or the saved one before it exists.
    public static float Current
    {
        get
        {
            SimulationDriver driver = SimulationDriver.Instance;
            return driver != null ? driver.TicksPerSecond : Saved;
        }
    }

    // Sets the speed on the driver and saves it.
    public static void Set(float ticksPerSecond)
    {
        float value = Sanitize(ticksPerSecond);
        SimulationDriver driver = SimulationDriver.Instance;
        if (driver != null) driver.TicksPerSecond = value;
        PlayerPrefs.SetFloat(PrefsKey, value);
        PlayerPrefs.Save();
        Changed?.Invoke(value);
    }

    // Puts the saved speed on the driver (scene load).
    public static void ApplySaved()
    {
        SimulationDriver driver = SimulationDriver.Instance;
        if (driver != null) driver.TicksPerSecond = Saved;
    }

    public static string Describe(float ticksPerSecond) => $"Tick speed: {ticksPerSecond:0.##}/s";
}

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
        if (UnityEngine.Object.FindFirstObjectByType<PauseManager>(FindObjectsInactive.Include) == null) return;
        Transform container = FindPauseButtonContainer();
        if (container != null) AddTo(container);
    }

    // The pause panel's "Button Container", even while the panel is hidden.
    public static Transform FindPauseButtonContainer()
    {
        foreach (RectTransform rect in UnityEngine.Object.FindObjectsByType<RectTransform>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (rect.name == "Button Container" && rect.parent != null && rect.parent.name == "PausePanel") return rect;
        }
        return null;
    }

    // Adds the row under the first button (Resume) and returns it. Does nothing
    // if the container already has one.
    public static TickSpeedControl AddTo(Transform container)
    {
        if (container == null) return null;
        Transform existing = container.Find(RowName);
        if (existing != null) return existing.GetComponent<TickSpeedControl>();

        Button template = container.GetComponentInChildren<Button>(true);
        if (template == null) return null;

        GameObject row = new GameObject(RowName, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        row.transform.SetParent(container, false);
        row.transform.SetSiblingIndex(Mathf.Min(1, container.childCount - 1));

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
