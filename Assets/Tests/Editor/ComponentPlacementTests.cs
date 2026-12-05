// ComponentPlacementTests.cs — automated checks for SR-7.1 (components snap
// into the world grid; a taken cell can't be placed over). The manual report
// doc/TestDocs/TC-7.1_ComponentPlacement.md covers the same behaviour in play.
//
// They call the code Player.TryPlaceBlock uses: BlockPlacement.TryGetAnchor turns
// the face the player is looking at into an anchor cell (and rejects it when a
// collider is in the way), and Block.CanPlaceAt checks the occupied-cell registry.
// Coordinates are far from anything else in the test scene.

using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class ComponentPlacementTests
{
    private static Block LoadPrefab(string name) =>
        AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/" + name + ".prefab").GetComponent<Block>();

    // Anywhere on a face of the block at (200, 50, 200), the new component lands
    // in the whole cell next to that face.
    [TestCase(199.62f, 50.5f, 200.41f, 0f, 1f, 0f, 200, 51, 200, TestName = "TC_7_1_1_SnapsToGrid_TopFaceOffCentre")]
    [TestCase(200.49f, 50.5f, 199.51f, 0f, 1f, 0f, 200, 51, 200, TestName = "TC_7_1_1_SnapsToGrid_TopFaceNearCorner")]
    [TestCase(200.5f, 50.23f, 199.7f, 1f, 0f, 0f, 201, 50, 200, TestName = "TC_7_1_1_SnapsToGrid_EastFace")]
    [TestCase(199.5f, 49.8f, 200.33f, -1f, 0f, 0f, 199, 50, 200, TestName = "TC_7_1_1_SnapsToGrid_WestFace")]
    [TestCase(200.1f, 50.4f, 200.5f, 0f, 0f, 1f, 200, 50, 201, TestName = "TC_7_1_1_SnapsToGrid_NorthFace")]
    [TestCase(200.2f, 49.5f, 199.9f, 0f, -1f, 0f, 200, 49, 200, TestName = "TC_7_1_1_SnapsToGrid_BottomFace")]
    public void TC_7_1_1_ComponentSnapsToTheCellNextToTheFaceHit(
        float hitX, float hitY, float hitZ, float nx, float ny, float nz, int cellX, int cellY, int cellZ)
    {
        Block led = LoadPrefab("Viewer Block");

        bool placeable = BlockPlacement.TryGetAnchor(
            led, new Vector3(hitX, hitY, hitZ), new Vector3(nx, ny, nz), Quaternion.identity, out Vector3Int anchor);

        Assert.IsTrue(placeable, "nothing is in the way out here");
        Assert.AreEqual(new Vector3Int(cellX, cellY, cellZ), anchor);
    }

    // A 2x1x2 gate placed on a top face at any of the four yaws: every cell it
    // takes is a whole grid cell, all of them sit on the layer above the face,
    // and the one under the crosshair is one of them.
    [TestCase(0f)] [TestCase(90f)] [TestCase(180f)] [TestCase(270f)]
    public void TC_7_1_1_MultiCellGateSnapsOntoTheGridAtEveryYaw(float yaw)
    {
        Block gate = LoadPrefab("AND Gate");
        Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);

        Assert.IsTrue(BlockPlacement.TryGetAnchor(
            gate, new Vector3(250.3f, 50.5f, 249.8f), Vector3.up, rotation, out Vector3Int anchor));

        Vector3Int[] cells = gate.OccupiedCells(anchor, rotation).ToArray();
        Assert.AreEqual(4, cells.Distinct().Count());
        Assert.IsTrue(cells.All(c => c.y == 51), "every cell is on the layer above the face");
        CollectionAssert.Contains(cells, new Vector3Int(250, 51, 250), "the aimed-at cell is covered");
    }

    [Test]
    public void TC_7_1_1_AnyWorldPositionResolvesToAWholeCell()
    {
        Block led = LoadPrefab("Viewer Block");

        Assert.AreEqual(new Vector3Int(3, 2, -2), led.GetCellOriginAt(new Vector3(3.4f, 1.6f, -2.2f)));
        Assert.AreEqual(new Vector3Int(-1, 0, 7), led.GetCellOriginAt(new Vector3(-0.51f, 0.49f, 6.5001f)));
        CollectionAssert.AreEqual(
            new[] { new Vector3Int(10, 4, 10) },
            led.GetOccupiedCellsAt(new Vector3(10.3f, 3.7f, 9.8f)).ToArray());
    }

    // A component already in a cell: the registry refuses another one there, the
    // physics check refuses to place into it, and both allow the cell next door.
    // Once it is removed the cell is free again.
    [Test]
    public void TC_7_1_2_ACellThatIsTakenCannotBePlacedOver()
    {
        Block led = LoadPrefab("Viewer Block");
        Block wire = LoadPrefab("Wires");
        var taken = new Vector3Int(300, 50, 300);
        Block existing = Object.Instantiate(led.gameObject, taken, Quaternion.identity).GetComponent<Block>();
        try
        {
            // Edit mode doesn't run OnEnable, so register the cell the way play mode does.
            existing.RegisterCells();
            Physics.SyncTransforms();

            Assert.IsFalse(Block.CanPlaceAt(taken, wire), "the registry refuses a second component in the cell");
            Assert.IsFalse(Block.CanPlaceAt(taken, led), "whatever the component is");
            Assert.IsTrue(Block.CanPlaceAt(taken + Vector3Int.right, wire), "the cell next door is free");

            // Aiming at the top of the block below the taken cell.
            Assert.IsFalse(BlockPlacement.TryGetAnchor(
                wire, new Vector3(300.1f, 49.5f, 299.9f), Vector3.up, Quaternion.identity, out _),
                "placement into the taken cell is refused");
            // Aiming at the taken block's own east face places beside it instead.
            Assert.IsTrue(BlockPlacement.TryGetAnchor(
                wire, new Vector3(300.5f, 50.1f, 300.2f), Vector3.right, Quaternion.identity, out Vector3Int beside));
            Assert.AreEqual(taken + Vector3Int.right, beside);

            existing.UnregisterCells();
            Assert.IsTrue(Block.CanPlaceAt(taken, wire), "removing the component frees its cell");
        }
        finally
        {
            existing.UnregisterCells();
            Object.DestroyImmediate(existing.gameObject);
        }
    }

    [Test]
    public void TC_7_1_2_AMultiCellGateCannotOverlapAComponentInAnyOfItsCells()
    {
        Block led = LoadPrefab("Viewer Block");
        Block gate = LoadPrefab("AND Gate");
        // The gate anchored at (350, 50, 350) with no rotation covers x 350-351, z 350-351.
        Block existing = Object.Instantiate(led.gameObject, new Vector3(351, 50, 351), Quaternion.identity)
            .GetComponent<Block>();
        try
        {
            existing.RegisterCells();
            Physics.SyncTransforms();

            Assert.IsFalse(BlockPlacement.TryGetAnchor(
                gate, new Vector3(350.2f, 49.5f, 350.2f), Vector3.up, Quaternion.identity, out _),
                "the gate's far cell is taken");
            Assert.IsTrue(BlockPlacement.TryGetAnchor(
                gate, new Vector3(354.2f, 49.5f, 350.2f), Vector3.up, Quaternion.identity, out _),
                "two cells over, it fits");
        }
        finally
        {
            existing.UnregisterCells();
            Object.DestroyImmediate(existing.gameObject);
        }
    }
}
