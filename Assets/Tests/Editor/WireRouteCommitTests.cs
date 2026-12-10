using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public class WireRouteCommitTests
{
    private static readonly Vector3Int Origin = new Vector3Int(24000, 24000, 24000);
    private const string Prefix = "Wire commit regression ";
    private readonly List<GameObject> owned = new List<GameObject>();
    private Block prefab;

    [SetUp]
    public void SetUp()
    {
        var template = Own(new GameObject(Prefix + "prefab"));
        template.SetActive(false);
        prefab = template.AddComponent<Block>();
        template.AddComponent<LogicWireBlock>();
    }

    [TearDown]
    public void TearDown()
    {
        // Commits create independent root objects; own those by the test prefab's prefix.
        foreach (var block in Object.FindObjectsByType<Block>(FindObjectsSortMode.None))
            if (block != null && block.name.StartsWith(Prefix, StringComparison.Ordinal))
                Object.DestroyImmediate(block.gameObject);
        foreach (var value in owned) if (value != null) Object.DestroyImmediate(value);
        owned.Clear();
    }

    [Test]
    public void RouteAtTheExactStepLimitCommitsAllItsCells()
    {
        var start = new WireEndpoint(Origin);
        var end = new WireEndpoint(Origin + Vector3Int.right * 2);
        var snapshot = Capture(start, end);
        snapshot.Request.MaxPathLength = 2;
        var result = WireRouteSolver.Find(snapshot.Request);
        Assert.That(result.Status, Is.EqualTo(WireRouteStatus.Success));
        Assert.That(result.Path, Has.Count.EqualTo(3));
        Assert.That(WireRouteCommit.TryCommit(snapshot, result.Path, prefab, start, end, out var error), Is.True, error);
        Assert.That(ActiveWires(), Has.Count.EqualTo(3));
        var middle = ActiveWireAt(Origin + Vector3Int.right);
        Assert.That(middle, Is.Not.Null);
        Assert.That(middle.ConnectsTo(ActiveWireAt(start.Cell), start.Cell), Is.True);
        Assert.That(middle.ConnectsTo(ActiveWireAt(end.Cell), end.Cell), Is.True);
    }

    [TestCase("wrong-start")] [TestCase("wrong-end")] [TestCase("gap")]
    [TestCase("repeat")] [TestCase("outside")] [TestCase("too-long")]
    public void MalformedPathNeverChangesAnExistingEndpointOrPublishesAPartialWire(string defect)
    {
        var wire = Wire(Origin, Mask(Vector3Int.forward, Vector3Int.back));
        var start = new WireEndpoint(Origin, wire);
        var end = new WireEndpoint(Origin + Vector3Int.right * 2);
        var snapshot = Capture(start, end);
        var path = new List<Vector3Int> { start.Cell, start.Cell + Vector3Int.right, end.Cell };
        if (defect == "wrong-start") path[0] += Vector3Int.up;
        if (defect == "wrong-end") path[path.Count - 1] += Vector3Int.up;
        if (defect == "gap") path.RemoveAt(1);
        if (defect == "repeat") path.InsertRange(2, new[] { start.Cell, start.Cell + Vector3Int.right });
        if (defect == "outside") path[1] = snapshot.Request.Max + Vector3Int.up;
        if (defect == "too-long") snapshot.Request.MaxPathLength = 1;
        int oldMask = wire.EndpointMask;
        Assert.That(WireRouteCommit.TryCommit(snapshot, path, prefab, start, end, out _), Is.False);
        Assert.That(ActiveWires(), Has.Count.EqualTo(1));
        Assert.That(wire.EndpointMask, Is.EqualTo(oldMask));
    }

    [Test]
    public void ManualObstructionRejectsTheEntireRowAndKeepsItsStartingWire()
    {
        var wire = Wire(Origin, Mask(Vector3Int.forward, Vector3Int.back));
        Surface(Origin + Vector3Int.right * 2);
        var start = new WireEndpoint(Origin, wire);
        var end = new WireEndpoint(Origin + Vector3Int.right * 3);
        var snapshot = Capture(start, end);
        var row = Enumerable.Range(0, 4).Select(x => Origin + Vector3Int.right * x).ToList();
        Assert.That(WireRouteCommit.TryCommit(snapshot, row, prefab, start, end, out var error, Vector3Int.right), Is.False);
        Assert.That(error, Does.Contain("obstructed"));
        Assert.That(ActiveWires(), Has.Count.EqualTo(1));
        Assert.That(wire.EndpointMask, Is.EqualTo(Mask(Vector3Int.forward, Vector3Int.back)));
    }

    [Test]
    public void CellInFrontOfAnUnselectedPinIsAnOrdinaryOpenEndpoint()
    {
        // Wires may block pins the player is not using.
        Source(Origin, 90);
        var openAtPin = new WireEndpoint(Origin + Vector3Int.right);
        var other = new WireEndpoint(Origin + Vector3Int.right * 4);
        Assert.That(WireWorldSnapshot.TryCapture(openAtPin, other, out var snapshot, out var error), Is.True, error);
        Assert.That(snapshot.Request.Blocked, Has.No.Member(openAtPin.Cell));
    }

    [Test]
    public void SelectedPinApproachCreatesTheMatchingEndpointGeometry()
    {
        var source = Source(Origin, 90);
        var start = new WireEndpoint(source, Origin, Vector3Int.right, false);
        var end = new WireEndpoint(Origin + Vector3Int.right * 3);
        var snapshot = Capture(start, end);
        Assert.That(snapshot.Request.StartDirection, Is.EqualTo(Vector3Int.zero), "A wire may turn right outside a pin.");
        var result = WireRouteSolver.Find(snapshot.Request);
        Assert.That(result.Status, Is.EqualTo(WireRouteStatus.Success));
        Assert.That(WireRouteCommit.TryCommit(snapshot, result.Path, prefab, start, end, out var error), Is.True, error);
        var attached = ActiveWireAt(start.Cell);
        Assert.That(attached, Is.Not.Null);
        Assert.That(attached.ConnectsTo(source, Origin), Is.True);
        Assert.That(attached.HasEndpointTowards(Origin), Is.True);
        Assert.That(ActiveWireAt(Origin + Vector3Int.left), Is.Null);
    }

    [Test]
    public void AutomaticRouteMayPassInFrontOfAnUnselectedPinInsteadOfDetouring()
    {
        Source(Origin + Vector3Int.back, 0);
        var start = new WireEndpoint(Origin + Vector3Int.left * 2);
        var end = new WireEndpoint(Origin + Vector3Int.right * 2);
        var snapshot = Capture(start, end);
        Assert.That(snapshot.Request.Blocked, Has.No.Member(Origin));
        var result = WireRouteSolver.Find(snapshot.Request);
        Assert.That(result.Status, Is.EqualTo(WireRouteStatus.Success));
        Assert.That(result.Path, Has.Count.EqualTo(5), "The straight route is the shortest.");
        Assert.That(result.Path, Does.Contain(Origin));
        Assert.That(WireRouteCommit.TryCommit(snapshot, result.Path, prefab, start, end, out var error), Is.True, error);
        Assert.That(ActiveWireAt(Origin), Is.Not.Null);
    }

    [Test]
    public void ManualRowMayCrossInFrontOfAnUnselectedPin()
    {
        Source(Origin + Vector3Int.back, 0);
        var start = new WireEndpoint(Origin + Vector3Int.left * 2);
        var end = new WireEndpoint(Origin + Vector3Int.right * 2);
        var snapshot = Capture(start, end);
        var row = Enumerable.Range(-2, 5).Select(x => Origin + Vector3Int.right * x).ToList();
        Assert.That(WireRouteCommit.TryCommit(snapshot, row, prefab, start, end, out var error, Vector3Int.right), Is.True, error);
        Assert.That(ActiveWires(), Has.Count.EqualTo(5));
    }

    [Test]
    public void ExistingTargetWireKeepsItsPinContactWhenAnotherRowJoinsIt()
    {
        Vector3Int targetCell = Origin + Vector3Int.right * 3;
        var source = Source(targetCell + Vector3Int.right, 90);
        var existing = Wire(targetCell, Mask(Vector3Int.right));
        Assert.That(existing.ConnectsTo(source, source.GridPosition), Is.True,
            "The matching arm and pin already touch without an additional join operation.");
        var start = new WireEndpoint(Origin);
        var end = new WireEndpoint(targetCell, existing);
        var snapshot = Capture(start, end);
        var row = Enumerable.Range(0, 4).Select(x => Origin + Vector3Int.right * x).ToList();
        Assert.That(WireRouteCommit.TryCommit(snapshot, row, prefab, start, end, out var error, Vector3Int.right), Is.True, error);
        Assert.That(ActiveWireAt(targetCell), Is.SameAs(existing));
        Assert.That(existing.ConnectsTo(source, source.GridPosition), Is.True);
        Assert.That(existing.ConnectsTo(ActiveWireAt(targetCell + Vector3Int.left), targetCell + Vector3Int.left), Is.True);
        Assert.That(ActiveWires(), Has.Count.EqualTo(4));
    }

    [Test]
    public void SignalValueChangesKeepSnapshotCurrentButGeometryChangesRejectCommit()
    {
        var source = Source(Origin + Vector3Int.forward * 3, 0);
        var start = new WireEndpoint(Origin);
        var end = new WireEndpoint(Origin + Vector3Int.right * 2);
        var snapshot = Capture(start, end);
        source.SetState(1);
        Assert.That(snapshot.IsCurrent(), Is.True, "Routing depends on topology and geometry, not simulated signal values.");
        source.transform.position += Vector3.up;
        Assert.That(snapshot.IsCurrent(), Is.False);
        var row = Enumerable.Range(0, 3).Select(x => Origin + Vector3Int.right * x).ToList();
        Assert.That(WireRouteCommit.TryCommit(snapshot, row, prefab, start, end, out var error), Is.False);
        Assert.That(error, Does.Contain("World changed"));
        Assert.That(ActiveWires(), Is.Empty);
    }

    [Test]
    public void WireTurnsInTheCellDirectlyOutsideAPin()
    {
        var source = Source(Origin, 90);
        var start = new WireEndpoint(source, Origin, Vector3Int.right, false);
        var end = new WireEndpoint(Origin + Vector3Int.right + Vector3Int.up * 2);
        var snapshot = Capture(start, end);
        var path = new[] { start.Cell, start.Cell + Vector3Int.up, end.Cell };
        Assert.That(WireRouteCommit.TryCommit(snapshot, path, prefab, start, end, out var error), Is.True, error);
        var elbow = ActiveWireAt(start.Cell);
        Assert.That(elbow.EndpointMask, Is.EqualTo(Mask(Vector3Int.left, Vector3Int.up)), "Pin arm plus a 90 degree turn.");
        Assert.That(elbow.ConnectsTo(source, Origin), Is.True);
    }

    [Test]
    public void SingleSegmentOnAPinIsAWholeBlockThatReachesAFacingPin()
    {
        // Two facing pins one empty cell apart: one segment joins both.
        var first = Source(Origin, 90);
        var second = Source(Origin + Vector3Int.right * 2, 90);
        var start = new WireEndpoint(first, Origin, Vector3Int.right, false);
        var end = new WireEndpoint(start.Cell);
        var snapshot = Capture(start, end);
        Assert.That(WireRouteCommit.TryCommit(snapshot, new[] { start.Cell }, prefab, start, end, out var error), Is.True, error);
        var segment = ActiveWireAt(start.Cell);
        Assert.That(segment.EndpointMask, Is.EqualTo(Mask(Vector3Int.left, Vector3Int.right)));
        Assert.That(segment.ConnectsTo(first, Origin), Is.True);
        Assert.That(segment.ConnectsTo(second, Origin + Vector3Int.right * 2), Is.True);
    }

    [Test]
    public void EveryCellOfARouteBetweenOpenEndsIsAWholeBlock()
    {
        var start = new WireEndpoint(Origin);
        var end = new WireEndpoint(Origin + Vector3Int.right * 2 + Vector3Int.forward * 2);
        var snapshot = Capture(start, end);
        var result = WireRouteSolver.Find(snapshot.Request);
        Assert.That(WireRouteCommit.TryCommit(snapshot, result.Path, prefab, start, end, out var error), Is.True, error);
        Assert.That(ActiveWires(), Has.Count.EqualTo(5));
        foreach (var wire in ActiveWires())
            Assert.That(System.Convert.ToString(wire.EndpointMask, 2).Count(bit => bit == '1'), Is.EqualTo(2), wire.GridPosition.ToString());
        var first = ActiveWireAt(start.Cell);
        Vector3Int step = result.Path[1] - result.Path[0];
        Assert.That(first.EndpointMask, Is.EqualTo(Mask(step, -step)), "The open end points straight on.");
    }

    [Test]
    public void ComponentPlacedAtTheOpenEndOfARouteConnects()
    {
        var start = new WireEndpoint(Origin);
        var end = new WireEndpoint(Origin + Vector3Int.right * 2);
        var snapshot = Capture(start, end);
        var result = WireRouteSolver.Find(snapshot.Request);
        Assert.That(WireRouteCommit.TryCommit(snapshot, result.Path, prefab, start, end, out var error), Is.True, error);
        var source = Source(Origin + Vector3Int.right * 3, 90);
        Assert.That(ActiveWireAt(end.Cell).ConnectsTo(source, Origin + Vector3Int.right * 3), Is.True);
    }

    [Test]
    public void OneWireJoiningTwoPinsAtARightAngleIsAPlainElbow()
    {
        var first = Source(Origin + Vector3Int.left, 90);
        var second = Source(Origin + Vector3Int.forward, 0);
        var start = new WireEndpoint(first, Origin + Vector3Int.left, Vector3Int.right, false);
        var end = new WireEndpoint(second, Origin + Vector3Int.forward, Vector3Int.back, false);
        var snapshot = Capture(start, end);
        Assert.That(WireRouteCommit.TryCommit(snapshot, new[] { Origin }, prefab, start, end, out var error), Is.True, error);
        Assert.That(ActiveWireAt(Origin).EndpointMask, Is.EqualTo(Mask(Vector3Int.left, Vector3Int.forward)));
    }

    [Test]
    public void ManualRowAutomaticallyConnectsToAnUnselectedNeighborWhoseArmMeetsItsEnd()
    {
        Vector3Int neighborCell = Origin + Vector3Int.right * 3;
        var neighbor = Wire(neighborCell, Mask(Vector3Int.left));
        var sideNeighbor = Wire(Origin + Vector3Int.right * 2 + Vector3Int.forward, Mask(Vector3Int.back));
        var start = new WireEndpoint(Origin);
        var end = new WireEndpoint(Origin + Vector3Int.right * 2);
        var snapshot = Capture(start, end);
        var row = Enumerable.Range(0, 3).Select(x => Origin + Vector3Int.right * x).ToList();
        Assert.That(WireRouteCommit.TryCommit(snapshot, row, prefab, start, end, out var error, Vector3Int.right), Is.True, error);
        var last = ActiveWireAt(end.Cell);
        Assert.That(last, Is.Not.Null);
        Assert.That(last.ConnectsTo(neighbor, neighborCell), Is.True,
            "A new complete manual piece meets the existing arm even though that neighbor was not a selected endpoint.");
        Assert.That(neighbor.ConnectsTo(last, end.Cell), Is.True);
        Assert.That(neighbor.EndpointMask, Is.EqualTo(Mask(Vector3Int.left)), "Connection does not require editing the neighbor.");
        Assert.That(last.ConnectsTo(sideNeighbor, sideNeighbor.GridPosition), Is.False,
            "A side neighbor cannot connect where the new piece has no visible arm.");
        Assert.That(ActiveWires(), Has.Count.EqualTo(5));
    }

    [Test]
    public void ComponentPlacedAgainstAnOpenManualWireEndConnectsFromGeometryAlone()
    {
        var start = new WireEndpoint(Origin);
        var end = new WireEndpoint(Origin + Vector3Int.right * 2);
        var snapshot = Capture(start, end);
        var row = Enumerable.Range(0, 3).Select(x => Origin + Vector3Int.right * x).ToList();
        Assert.That(WireRouteCommit.TryCommit(snapshot, row, prefab, start, end, out var error, Vector3Int.right), Is.True, error);
        var last = ActiveWireAt(end.Cell);
        Assert.That(last, Is.Not.Null);
        int endpointsBeforePlacement = last.EndpointMask;
        var source = Source(end.Cell + Vector3Int.right, 90);
        Assert.That(last.ConnectsTo(source, source.GridPosition), Is.True,
            "The pin meets the wire's existing end; no separate join record is necessary.");
        Assert.That(last.EndpointMask, Is.EqualTo(endpointsBeforePlacement));
        source.transform.rotation = Quaternion.identity;
        Assert.That(last.ConnectsTo(source, source.GridPosition), Is.False, "Rotating the pin away removes the geometric contact.");
    }

    [Test]
    public void ChangingEndpointGeometryMakesTheSnapshotStale()
    {
        var existing = Wire(Origin, Mask(Vector3Int.forward, Vector3Int.back));
        var start = new WireEndpoint(Origin, existing);
        var end = new WireEndpoint(Origin + Vector3Int.right * 2);
        var snapshot = Capture(start, end);
        existing.AddEndpointTowards(Vector3Int.up);
        Assert.That(snapshot.IsCurrent(), Is.False);
        var row = Enumerable.Range(0, 3).Select(x => Origin + Vector3Int.right * x).ToList();
        Assert.That(WireRouteCommit.TryCommit(snapshot, row, prefab, start, end, out var error), Is.False);
        Assert.That(error, Does.Contain("World changed"));
        Assert.That(existing.EndpointMask, Is.EqualTo(Mask(Vector3Int.forward, Vector3Int.back, Vector3Int.up)));
        Assert.That(ActiveWires(), Has.Count.EqualTo(1));
    }

    private WireWorldSnapshot Capture(WireEndpoint start, WireEndpoint end)
    {
        Assert.That(WireWorldSnapshot.TryCapture(start, end, out var snapshot, out var error), Is.True, error);
        return snapshot;
    }

    private void AssertPinRouteCommits(Vector3Int origin, bool sourceFirst)
    {
        LogicSignalSource source = Source(origin, 90);
        Block viewerBlock = Surface(origin + Vector3Int.right * 4);
        StateViewerBlock viewer = viewerBlock.gameObject.AddComponent<StateViewerBlock>();
        var sourceEndpoint = new WireEndpoint(source, origin, Vector3Int.right, false);
        var viewerEndpoint = new WireEndpoint(viewer, viewer.GridPosition, Vector3Int.left, true);
        WireEndpoint start = sourceFirst ? sourceEndpoint : viewerEndpoint;
        WireEndpoint end = sourceFirst ? viewerEndpoint : sourceEndpoint;
        WireWorldSnapshot snapshot = Capture(start, end);
        WireRouteResult result = WireRouteSolver.Find(snapshot.Request);

        Assert.That(result.Status, Is.EqualTo(WireRouteStatus.Success));
        Assert.That(WireRouteCommit.TryCommit(snapshot, result.Path, prefab, start, end, out var error), Is.True, error);
    }

    private GameObject Own(GameObject value) { owned.Add(value); return value; }
    private Block Surface(Vector3Int cell)
    {
        var value = Own(new GameObject(Prefix + "surface"));
        value.transform.position = cell;
        return value.AddComponent<Block>();
    }
    private LogicSignalSource Source(Vector3Int cell, int yaw)
    {
        var block = Surface(cell);
        block.transform.rotation = Quaternion.Euler(0, yaw, 0);
        return block.gameObject.AddComponent<LogicSignalSource>();
    }
    private LogicWireBlock Wire(Vector3Int cell, int mask)
    {
        var block = Surface(cell);
        var wire = block.gameObject.AddComponent<LogicWireBlock>();
        wire.SetEndpointMask(mask);
        return wire;
    }
    private static int Mask(params Vector3Int[] faces)
    {
        int mask = 0;
        foreach (var face in faces) mask |= LogicWireBlock.GetDirectionBit(face);
        return mask;
    }
    // EditMode does not guarantee the MonoBehaviour registration lifecycle.
    // Inspect the committed active objects directly; duplicate cells still fail SingleOrDefault.
    private static LogicWireBlock ActiveWireAt(Vector3Int cell)
        => ActiveWires().SingleOrDefault(wire => wire.GridPosition == cell);

    private static List<LogicWireBlock> ActiveWires()
        => Object.FindObjectsByType<LogicWireBlock>(FindObjectsSortMode.None)
            .Where(wire => wire.name.StartsWith(Prefix, StringComparison.Ordinal)).ToList();
}
