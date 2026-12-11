// TutorialManager.cs — runs the tutorial in the world the main menu's Tutorial button opens.
//
// When the gameplay scene loads the reserved "tutorial" world, this adds itself,
// builds the gate row (TutorialGateRow), and shows a panel in the top-left corner
// with the current step (TutorialSteps). Each frame it records what the player
// did in a TutorialTracker, and the step moves on once its goal is met.
//
// Enter continues past an info step or skips an action step; Backspace goes back
// one step. The panel hides while the pause menu or the packaging window is open.
// It is built in code with the menu's colours and font, like the packaging window.

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class TutorialManager : MonoBehaviour
{
    private const float ScanInterval = .1f;
    private const float CompletedMessageSeconds = 2f;
    /// <summary>How long a finished step stays on screen, marked done, before the next one replaces it.</summary>
    public const float AdvanceDelaySeconds = .5f;

    private static readonly Color Accent = new Color(.96f, .75f, .34f, 1f);
    private static readonly Color Muted = new Color(.72f, .8f, .82f, 1f);
    private static readonly Color Success = new Color(.4f, .82f, .5f, 1f);

    public static TutorialManager Instance { get; private set; }

    public TutorialRun Run { get; private set; }
    public TutorialTracker Tracker { get; } = new TutorialTracker();
    public TutorialGateRow GateRow { get; private set; }
    public GameObject Panel { get; private set; }
    public TMP_Text ProgressText { get; private set; }
    public TMP_Text TitleText { get; private set; }
    public TMP_Text BodyText { get; private set; }
    public TMP_Text FooterText { get; private set; }
    /// <summary>The line shown above the inventory while it is open.</summary>
    public GameObject Banner { get; private set; }
    public TMP_Text BannerText { get; private set; }

    private Player player;
    private TMP_FontAsset font;
    private Vector3 lastLook, lastPosition;
    private bool wasFlying, wasPaused, wasInventoryOpen;
    private int lastSlot = -1;
    private PackageDefinition lastPackage;
    private float nextScanAt, completedUntil;
    private string completedTitle;
    private float advanceAt = -1f;

    /// <summary>The current step is done and the next one appears shortly.</summary>
    public bool IsAdvancing => advanceAt >= 0f;
    private bool firstScan = true;
    private readonly HashSet<int> rowBlockIds = new HashSet<int>();
    private readonly HashSet<int> knownBlocks = new HashSet<int>();
    private readonly Dictionary<LogicSignalSource, int> switchStates = new Dictionary<LogicSignalSource, int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InstallOnSceneLoads()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    // Scene objects have run Awake by now, so the save system knows which world is open.
    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        WorldSaveSystem saveSystem = WorldSaveSystem.Instance;
        if (Instance != null || saveSystem == null || !saveSystem.IsTutorialWorld) return;
        if (FindFirstObjectByType<Player>() == null) return;
        new GameObject("Tutorial").AddComponent<TutorialManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void OnDestroy()
    {
        Player.WireActionCompleted -= OnWireAction;
        if (Instance == this) Instance = null;
        if (Panel != null) Destroy(Panel);
        if (Banner != null) Destroy(Banner);
        if (GateRow?.Signs != null) Destroy(GateRow.Signs);
        if (GateRow?.SignMaterial != null) Destroy(GateRow.SignMaterial);
    }

    private void Start()
    {
        player = FindFirstObjectByType<Player>();
        var styler = FindFirstObjectByType<MainMenuStyler>(FindObjectsInactive.Include);
        font = styler != null && styler.fontAsset != null ? styler.fontAsset : TMP_Settings.defaultFontAsset;

        InventoryCatalog catalog = player != null && player.hotbar != null ? player.hotbar.Catalog : null;
        if (catalog == null) catalog = FindFirstObjectByType<InventoryGrid>(FindObjectsInactive.Include)?.Catalog;
        GateRow = TutorialGateRow.Build(catalog, TutorialGateRow.DefaultOrigin, font);
        if (GateRow != null)
        {
            foreach (Block block in GateRow.Blocks) rowBlockIds.Add(block.GetInstanceID());
            foreach (LogicSignalSource source in GateRow.Switches) switchStates[source] = source.SignalState;
        }

        Player.WireActionCompleted += OnWireAction;
        BuildPanel();
        Run = new TutorialRun(TutorialSteps.Create(), Tracker);
        Run.StepChanged += Render;
        if (player != null)
        {
            lastPosition = player.transform.position;
            lastLook = LookDirection();
            wasFlying = player.IsFlying;
        }
        Render();
    }

    private void Update()
    {
        if (Run == null) return;
        Observe();

        bool blocked = PauseManager.IsPaused || PackagingWandController.IsConfirmationOpen;
        bool showing = !Run.Finished && !blocked;
        if (Panel != null) Panel.SetActive(showing && !InventoryGrid.IsOpen);
        if (Banner != null) Banner.SetActive(showing && InventoryGrid.IsOpen);
        if (Run.Finished || blocked) return;

        if (KeybindSettings.WasPressedThisFrame(Key.Enter) || KeybindSettings.WasPressedThisFrame(Key.NumpadEnter))
        {
            completedTitle = null; // A skipped step was not done.
            advanceAt = -1f;
            Run.Next();
        }
        else if (KeybindSettings.WasPressedThisFrame(Key.Backspace))
        {
            completedTitle = null;
            advanceAt = -1f;
            Run.Back();
        }
        else if (!IsAdvancing)
        {
            // Leave the finished step up, marked done, so the player sees what they achieved.
            if (Run.CurrentStepDone)
            {
                advanceAt = Time.unscaledTime + AdvanceDelaySeconds;
                Render();
            }
        }
        else if (Time.unscaledTime >= advanceAt)
        {
            string title = Run.Current.Title;
            advanceAt = -1f;
            Run.Next();
            completedTitle = title;
            completedUntil = Time.unscaledTime + CompletedMessageSeconds;
            Render();
        }

        if (completedTitle != null && Time.unscaledTime >= completedUntil)
        {
            completedTitle = null;
            Render();
        }
    }

    // ---- Watching the player ---------------------------------------------------------

    private Vector3 LookDirection()
    {
        Camera view = player != null ? player.cameraSettings.camera : null;
        return view != null ? view.transform.forward : player != null ? player.transform.forward : Vector3.forward;
    }

    private void Observe()
    {
        if (player == null) return;
        bool paused = PauseManager.IsPaused;
        bool inventoryOpen = InventoryGrid.IsOpen;
        bool playing = !paused && !inventoryOpen && !PackagingWandController.IsConfirmationOpen;

        Vector3 look = LookDirection();
        if (playing) Tracker.LookDegrees += Vector3.Angle(lastLook, look);
        lastLook = look;

        Vector3 position = player.transform.position;
        Vector3 moved = position - lastPosition;
        lastPosition = position;
        if (playing)
        {
            // A respawn teleports the player: count ordinary steps only.
            float horizontal = new Vector2(moved.x, moved.z).magnitude;
            if (!player.IsFlying && horizontal < 1f) Tracker.WalkDistance += horizontal;
            if (player.IsFlying && moved.y > 0f && moved.y < 1f) Tracker.FlightClimb += moved.y;
            if (!player.IsFlying && KeybindSettings.WasPressedThisFrame(KeybindSettings.Jump)) Tracker.Jumps++;
            if (!player.IsFlying && KeybindSettings.IsPressed(KeybindSettings.Sprint) &&
                KeybindSettings.IsPressed(KeybindSettings.MoveForward)) Tracker.SprintSeconds += Time.deltaTime;
            if (player.IsCrouching) Tracker.CrouchSeconds += Time.deltaTime;
        }

        if (player.IsFlying && !wasFlying) Tracker.FlightStarts++;
        if (!player.IsFlying && wasFlying) Tracker.Landings++;
        wasFlying = player.IsFlying;

        if (paused && !wasPaused) Tracker.Pauses++;
        if (!paused && wasPaused)
        {
            Tracker.Resumes++;
            Render(); // Controls may have been rebound in Settings.
        }
        wasPaused = paused;

        if (inventoryOpen && !wasInventoryOpen) Tracker.InventoryOpens++;
        wasInventoryOpen = inventoryOpen;
        Tracker.InventoryOpen = inventoryOpen;

        HotbarManager hotbar = player.hotbar;
        if (hotbar != null)
        {
            if (lastSlot >= 0 && hotbar.SelectedSlotIndex != lastSlot) Tracker.HotbarChanges++;
            lastSlot = hotbar.SelectedSlotIndex;
            Tracker.WandSelected = hotbar.IsPackagingWandSelected;
            Tracker.NandInHotbar = false;
            for (int i = 0; i < hotbar.SlotCount; i++)
            {
                Block prefab = hotbar.GetSlot(i)?.BlockPrefab;
                if (prefab != null && prefab.TryGetComponent<GateBlock>(out var gate) && gate.GateType == GateType.Nand)
                    Tracker.NandInHotbar = true;
            }
        }

        var wand = player.GetComponent<PackagingWandController>();
        if (wand != null && wand.LastCreated != null && wand.LastCreated != lastPackage)
        {
            lastPackage = wand.LastCreated;
            Tracker.PackagesCreated++;
        }

        if (GateRow != null)
        {
            Bounds near = GateRow.Area;
            near.Expand(new Vector3(8f, 20f, 8f));
            Tracker.NearGateRow = near.Contains(position);
        }

        if (Time.unscaledTime >= nextScanAt)
        {
            nextScanAt = Time.unscaledTime + ScanInterval;
            ScanBlocks();
        }
    }

    private void OnWireAction(Player.WireAction action)
    {
        switch (action)
        {
            case Player.WireAction.Connected: Tracker.WiresConnected++; break;
            case Player.WireAction.RowPlaced: Tracker.WireRowsPlaced++; break;
            case Player.WireAction.RunDeleted: Tracker.WireRunsDeleted++; break;
        }
    }

    // Counts the blocks the player placed and broke, and the switches they flipped.
    private void ScanBlocks()
    {
        var present = new HashSet<int>();
        bool ledLit = false;
        foreach (Block block in FindObjectsByType<Block>(FindObjectsSortMode.None))
        {
            if (block.isGround) continue;
            int id = block.GetInstanceID();
            bool inRow = rowBlockIds.Contains(id);
            if (!inRow) present.Add(id);
            if (!inRow && !firstScan && knownBlocks.Add(id))
            {
                if (block.GetComponent<LogicSignalBlock>() == null && block.GetComponent<PackageBlock>() == null)
                    Tracker.PlainBlocksPlaced++;
                else if (block.TryGetComponent<LogicSignalSource>(out var placed) && !(placed is LogicClockSource))
                    Tracker.SourcesPlaced++;
                else if (block.GetComponent<StateViewerBlock>() != null)
                    Tracker.LedsPlaced++;
            }

            if (!inRow && block.TryGetComponent<StateViewerBlock>(out var led) && led.CurrentState == 1) ledLit = true;
            if (block.TryGetComponent<LogicSignalSource>(out var source) && !(source is LogicClockSource))
            {
                int state = source.SignalState;
                if (switchStates.TryGetValue(source, out int previous) && previous != state)
                {
                    if (inRow) Tracker.GateRowToggles++;
                    else Tracker.SourceToggles++;
                }
                switchStates[source] = state;
            }
        }

        if (firstScan)
        {
            knownBlocks.UnionWith(present);
            firstScan = false;
        }
        else
        {
            knownBlocks.RemoveWhere(id =>
            {
                if (present.Contains(id)) return false;
                Tracker.BlocksBroken++;
                return true;
            });
        }
        Tracker.PlayerLedLit = ledLit;
    }

    // ---- Panel -----------------------------------------------------------------------

    private void BuildPanel()
    {
        Panel = new GameObject("TutorialPanel", typeof(Canvas), typeof(CanvasScaler));
        var canvas = Panel.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        var scaler = Panel.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;

        var styler = FindFirstObjectByType<MainMenuStyler>(FindObjectsInactive.Include);
        Color background = styler != null ? styler.pauseBackground : new Color(.035f, .07f, .09f, 1f);
        background.a = .88f;

        var box = new GameObject("Box", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        box.transform.SetParent(Panel.transform, false);
        var rect = (RectTransform)box.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(32, -32);
        rect.sizeDelta = new Vector2(620, 0);
        var image = box.GetComponent<Image>();
        image.color = background;
        image.raycastTarget = false;
        var layout = box.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(28, 28, 22, 22);
        layout.spacing = 10;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        box.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var stripe = new GameObject("Accent", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        stripe.transform.SetParent(box.transform, false);
        stripe.GetComponent<LayoutElement>().ignoreLayout = true;
        var stripeRect = (RectTransform)stripe.transform;
        stripeRect.anchorMin = Vector2.zero;
        stripeRect.anchorMax = new Vector2(0, 1);
        stripeRect.pivot = new Vector2(0, .5f);
        stripeRect.sizeDelta = new Vector2(6, 0);
        stripe.GetComponent<Image>().color = Accent;

        ProgressText = Text(box.transform, "Progress", 20, Accent);
        TitleText = Text(box.transform, "Title", 36, Color.white);
        TitleText.fontStyle = FontStyles.Bold;
        BodyText = Text(box.transform, "Body", 25, new Color(.92f, .95f, .95f));
        BodyText.lineSpacing = 8;
        FooterText = Text(box.transform, "Footer", 19, Muted);
        BuildBanner(background);
    }

    // The inventory covers the panel, so while it is open a line above it says what to do.
    // Its canvas sorts above the inventory's (50) and the raised hotbar's (51).
    private void BuildBanner(Color background)
    {
        Banner = new GameObject("TutorialInventoryBanner", typeof(Canvas), typeof(CanvasScaler));
        var canvas = Banner.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;
        var scaler = Banner.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;

        var box = new GameObject("Box", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        box.transform.SetParent(Banner.transform, false);
        var rect = (RectTransform)box.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1);
        rect.anchoredPosition = new Vector2(0, -6);
        rect.sizeDelta = new Vector2(1500, 0);
        var image = box.GetComponent<Image>();
        image.color = background;
        image.raycastTarget = false;
        var layout = box.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(20, 20, 8, 8);
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        box.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        BannerText = Text(box.transform, "Hint", 21, new Color(.92f, .95f, .95f));
        BannerText.alignment = TextAlignmentOptions.Center;
        Banner.SetActive(false);
    }

    private TMP_Text Text(Transform parent, string name, float size, Color color)
    {
        var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        label.transform.SetParent(parent, false);
        var text = label.GetComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.fontSize = size;
        text.color = color;
        text.raycastTarget = false;
        text.richText = true;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.alignment = TextAlignmentOptions.TopLeft;
        return text;
    }

    /// <summary>Redraws the panel, reading the key bindings again in case they changed in Settings.</summary>
    public void Render()
    {
        if (Run == null || TitleText == null) return;
        if (Run.Finished)
        {
            Panel.SetActive(false);
            Banner.SetActive(false);
            return;
        }

        TutorialStep step = Run.Current;
        TutorialKeys keys = TutorialKeys.Current();
        ProgressText.text = $"TUTORIAL   STEP {Run.Index + 1} OF {Run.Count}";
        TitleText.text = step.Title;
        TitleText.color = IsAdvancing ? Success : Color.white;
        BodyText.text = step.Body(keys);
        string hint = step.InventoryHint != null
            ? step.InventoryHint(keys)
            : $"Close the inventory with {TutorialSteps.K("E")} to carry on.";
        BannerText.text = IsAdvancing
            ? $"<color=#{ColorUtility.ToHtmlStringRGB(Success)}>STEP {Run.Index + 1}: {step.Title}   Done!</color>"
            : $"<color=#{ColorUtility.ToHtmlStringRGB(Accent)}>STEP {Run.Index + 1}: {step.Title}</color>   {hint}";
        string controls = step.IsInfo ? "Enter: continue" : "Enter: skip this step";
        if (Run.Index > 0) controls += "     Backspace: back";
        string success = ColorUtility.ToHtmlStringRGB(Success);
        FooterText.text = IsAdvancing ? $"<color=#{success}>Done!</color>\n{controls}"
            : completedTitle != null ? $"<color=#{success}>Done: {completedTitle}</color>\n{controls}"
            : controls;
    }
}
