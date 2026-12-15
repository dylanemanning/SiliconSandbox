// TutorialGateRow.cs — the ready-made row of gates in the tutorial world.
//
// Each of the eight gate types stands in a row in front of the spawn point,
// facing away from the player. Every input has a wire and a Constant Signal
// behind it, and the output has a wire and an LED in front of it, so the player
// can flip the switches and see what the gate does. A Clock driving an LED ends
// the row. A sign above each part says what it does.
//
// Plan() works out where everything goes without touching the scene, so the
// layout can be unit tested; Build() places the real prefabs.

using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

public enum TutorialPieceKind { Gate, Source, Clock, Wire, Led }

public struct TutorialPiece
{
    public TutorialPieceKind Kind;
    /// <summary>The gate this piece belongs to; for the clock's pieces, GateType.Invalid.</summary>
    public GateType Gate;
    public Vector3Int Cell;
    /// <summary>For a wire: the direction its two arms point along.</summary>
    public Vector3Int Axis;
}

public sealed class TutorialGateRow
{
    public static readonly GateType[] Gates =
    {
        GateType.Buffer, GateType.Not, GateType.And, GateType.Nand,
        GateType.Or, GateType.Nor, GateType.Xor, GateType.Xnor,
    };

    /// <summary>The first gate's anchor cell: ahead of the spawn point, one block above the ground.</summary>
    public static readonly Vector3Int DefaultOrigin = new Vector3Int(-16, 1, 10);
    public const int Spacing = 4;

    public readonly List<Block> Blocks = new List<Block>();
    public readonly List<LogicSignalSource> Switches = new List<LogicSignalSource>();
    public readonly Dictionary<GateType, StateViewerBlock> Leds = new Dictionary<GateType, StateViewerBlock>();
    public readonly Dictionary<GateType, List<LogicSignalSource>> Inputs = new Dictionary<GateType, List<LogicSignalSource>>();
    public StateViewerBlock ClockLed { get; private set; }
    public Bounds Area { get; private set; }
    public GameObject Signs { get; private set; }
    public Material SignMaterial { get; private set; }

    public static string Name(GateType gate) => gate == GateType.Invalid ? "CLOCK" : gate.ToString().ToUpperInvariant();

    public static string Describe(GateType gate)
    {
        switch (gate)
        {
            case GateType.Buffer: return "ON when its input is ON";
            case GateType.Not: return "ON when its input is OFF";
            case GateType.And: return "ON only when both inputs are ON";
            case GateType.Nand: return "OFF only when both inputs are ON";
            case GateType.Or: return "ON when either input is ON";
            case GateType.Nor: return "ON only when both inputs are OFF";
            case GateType.Xor: return "ON when exactly one input is ON";
            case GateType.Xnor: return "ON when both inputs match";
            default: return "Turns ON and OFF every second";
        }
    }

    public static List<TutorialPiece> Plan(Vector3Int origin)
    {
        var pieces = new List<TutorialPiece>();
        for (int i = 0; i < Gates.Length; i++)
        {
            GateType gate = Gates[i];
            Vector3Int anchor = origin + Vector3Int.right * Spacing * i;
            pieces.Add(new TutorialPiece { Kind = TutorialPieceKind.Gate, Gate = gate, Cell = anchor });
            foreach (GatePort port in GatePorts.For(gate))
            {
                var (cell, face) = GatePorts.ToWorld(port, anchor, Quaternion.identity);
                Vector3Int wire = cell + face;
                pieces.Add(new TutorialPiece { Kind = TutorialPieceKind.Wire, Gate = gate, Cell = wire, Axis = face });
                pieces.Add(new TutorialPiece
                {
                    Kind = port.Role == PortRole.Input ? TutorialPieceKind.Source : TutorialPieceKind.Led,
                    Gate = gate,
                    Cell = wire + face,
                });
            }
        }

        // The clock sits on the switches' line and drives an LED on the gates' line.
        Vector3Int clock = origin + Vector3Int.right * Spacing * Gates.Length + Vector3Int.back * 2;
        pieces.Add(new TutorialPiece { Kind = TutorialPieceKind.Clock, Gate = GateType.Invalid, Cell = clock });
        pieces.Add(new TutorialPiece { Kind = TutorialPieceKind.Wire, Gate = GateType.Invalid, Cell = clock + Vector3Int.forward, Axis = Vector3Int.forward });
        pieces.Add(new TutorialPiece { Kind = TutorialPieceKind.Led, Gate = GateType.Invalid, Cell = clock + Vector3Int.forward * 2 });
        return pieces;
    }

    /// <summary>Places the row with the catalog's prefabs. Returns null when a prefab is missing.</summary>
    public static TutorialGateRow Build(InventoryCatalog catalog, Vector3Int origin, TMP_FontAsset font = null)
    {
        if (catalog == null)
        {
            Debug.LogError("The tutorial's gate row needs the inventory catalog.");
            return null;
        }

        var row = new TutorialGateRow();
        var bounds = new Bounds((Vector3)origin, Vector3.zero);
        foreach (TutorialPiece piece in Plan(origin))
        {
            Block prefab = FindPrefab(catalog, piece);
            if (prefab == null)
            {
                Debug.LogError($"The tutorial's gate row has no prefab for {piece.Kind} {piece.Gate}.");
                continue;
            }

            Block block = Object.Instantiate(prefab, (Vector3)piece.Cell, Quaternion.identity);
            row.Blocks.Add(block);
            bounds.Encapsulate((Vector3)piece.Cell);
            switch (piece.Kind)
            {
                case TutorialPieceKind.Wire:
                    block.GetComponent<LogicWireBlock>().SetEndpointMask(
                        LogicWireBlock.GetDirectionBit(piece.Axis) | LogicWireBlock.GetDirectionBit(-piece.Axis));
                    break;
                case TutorialPieceKind.Source:
                    var source = block.GetComponent<LogicSignalSource>();
                    row.Switches.Add(source);
                    if (!row.Inputs.TryGetValue(piece.Gate, out var inputs)) row.Inputs[piece.Gate] = inputs = new List<LogicSignalSource>();
                    inputs.Add(source);
                    break;
                case TutorialPieceKind.Led:
                    var led = block.GetComponent<StateViewerBlock>();
                    if (piece.Gate == GateType.Invalid) row.ClockLed = led;
                    else row.Leds[piece.Gate] = led;
                    break;
            }
        }
        row.Area = bounds;
        row.Signs = BuildSigns(origin, font, out var boardMaterial);
        row.SignMaterial = boardMaterial;
        return row;
    }

    private static Block FindPrefab(InventoryCatalog catalog, TutorialPiece piece)
    {
        IEnumerable<Block> prefabs = catalog.Items.Where(item => item?.Prefab != null).Select(item => item.Prefab);
        switch (piece.Kind)
        {
            case TutorialPieceKind.Gate:
                return prefabs.FirstOrDefault(p => p.TryGetComponent<GateBlock>(out var gate) && gate.GateType == piece.Gate);
            case TutorialPieceKind.Source:
                return prefabs.FirstOrDefault(p => p.GetComponent<LogicSignalSource>() != null && p.GetComponent<LogicClockSource>() == null);
            case TutorialPieceKind.Clock:
                return prefabs.FirstOrDefault(p => p.GetComponent<LogicClockSource>() != null);
            case TutorialPieceKind.Wire:
                return prefabs.FirstOrDefault(p => p.GetComponent<LogicWireBlock>() != null);
            default:
                return prefabs.FirstOrDefault(p => p.GetComponent<StateViewerBlock>() != null);
        }
    }

    // One sign above each gate, facing the spawn point: light text on a dark board,
    // so it reads against the sand and the sky. Low enough to read while standing
    // at the switches, high enough not to hide the LEDs.
    private static GameObject BuildSigns(Vector3Int origin, TMP_FontAsset font, out Material boardMaterial)
    {
        var root = new GameObject("Tutorial gate signs");
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        boardMaterial = shader != null ? new Material(shader) { name = "Tutorial Sign Board", color = new Color(.035f, .07f, .09f, 1f) } : null;

        var parts = Gates.Concat(new[] { GateType.Invalid }).ToArray();
        for (int i = 0; i < parts.Length; i++)
        {
            GateType gate = parts[i];
            float width = gate == GateType.Not || gate == GateType.Buffer || gate == GateType.Invalid ? 1 : 2;
            var sign = new GameObject("Sign " + Name(gate));
            sign.transform.SetParent(root.transform, false);
            sign.transform.position = new Vector3(origin.x + Spacing * i + (width - 1) * .5f, 2.75f, origin.z + (width - 1) * .5f);

            var board = GameObject.CreatePrimitive(PrimitiveType.Quad);
            board.name = "Board";
            // Decoration only: it must never stop a click or a placed block.
            Object.Destroy(board.GetComponent<Collider>());
            board.transform.SetParent(sign.transform, false);
            board.transform.localPosition = new Vector3(0, 0, .02f);
            board.transform.localScale = new Vector3(3.3f, 1.15f, 1f);
            if (boardMaterial != null) board.GetComponent<MeshRenderer>().sharedMaterial = boardMaterial;

            var label = new GameObject("Text", typeof(TextMeshPro));
            label.transform.SetParent(sign.transform, false);
            var text = label.GetComponent<TextMeshPro>();
            if (font != null) text.font = font;
            text.text = $"<color=#F5BF57>{Name(gate)}</color>\n<size=50%>{Describe(gate)}</size>";
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = true;
            text.fontSizeMin = 1f;
            text.fontSizeMax = 3.2f;
            text.color = Color.white;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.rectTransform.sizeDelta = new Vector2(3.1f, 1.05f);
        }
        return root;
    }
}
