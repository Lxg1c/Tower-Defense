#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace TowerDefense.Tests
{
    public sealed partial class LevelTempoTests
    {
        [UnityTest, Explicit("Inspect the side pad, conduits and route through automatic gates")]
        public IEnumerator CitySupportSide() => CheckSupport(false);

        [UnityTest, Explicit("Inspect the proposed front pad without editing the saved scene")]
        public IEnumerator CitySupportFront() => CheckSupport(true);

        private IEnumerator CheckSupport(bool forward)
        {
            BeginReport();
            var entrance = GameObject.Find("Entrance threshold").transform.position;
            foreach (var zone in zones.Where(z => z.BuildingType == BuildSlotType.Defense && z.IsAvailable)
                         .OrderByDescending(z => z.BuildingPosition.z).Take(2).ToArray())
                yield return Buy(zone, "Cannon Turret");
            yield return Buy(Slot(BuildSlotType.Wall));
            var pad = zones.Single(z => z.BuildingType == BuildSlotType.Defense &&
                z.IsAvailable && !z.IsBuilt && z.BuildingPosition.x < 0);
            var placement = pad.GetComponent<LevelGridPlacedZone>();
            var grid = placement.SourceGrid;
            var cells = zones.Select(z => z.GetComponent<LevelGridPlacedZone>())
                .Where(c => c != null && c.SourceGrid == grid).ToArray();
            if (forward)
            {
                // Both anchors and routing reservations must refer to the same trial cells.
                MoveSupport(pad);
                Assert.That(grid.TryGetPlacement(pad.BuildingPosition, BuildSlotType.Defense, out var building), Is.True);
                Assert.That(grid.TryGetPlacement(pad.transform.position, Vector2Int.one, out var interaction), Is.True);
                Assert.That(cells.Any(c => c != placement &&
                    (c.ContainsCell(building) || c.ContainsCell(interaction))), Is.False);
                placement.Configure(grid, building, interaction, placement.PreviewPrefab);
            }

            var middle = entrance + Vector3.back * 10f;
            StandAt(middle);
            yield return null;
            timeline = new PreparationLog();
            try
            {
                timeline.Start(output, entrance);
                yield return Buy(pad, "Pulse");
                Assert.That(pad.BuiltObject.GetComponent<PulseTower>(), Is.Not.Null);
                Assert.That(PlayerWallet.Instance.Coins, Is.EqualTo(4));
                yield return DriveLeg(middle, "center");
                yield return new WaitForSeconds(2);
                var routes = new YardPowerRoutes(grid, Base.Instance.transform.position,
                    cells.Single(c => c.GetComponent<TowerPlacementZone>().BuildingType == BuildSlotType.TownHall).BuildingCells,
                    cells.Select(c => c.BuildingCells).ToList(), 0f);
                var path = new List<Vector3>();
                Assert.That(routes.TryConnect(pad.BuildingPosition, placement.BuildingCells, path, out _), Is.True);
                Assert.That(Vector3.ProjectOnPlane(path[^1] - pad.BuildingPosition, Vector3.up).magnitude, Is.LessThan(.1f));
                var network = Object.FindFirstObjectByType<YardPowerNetwork>();
                Assert.That(network.GetComponent<MeshRenderer>().enabled, Is.True);
                File.AppendAllText(Path.Combine(output, "device.txt"),
                    $"\nPad {pad.transform.position}, tower {pad.BuildingPosition}, cells {placement.BuildingCells} / {placement.ZoneCell}, path {string.Join(" -> ", path)}");
                yield return new WaitForEndOfFrame();
                var frame = ScreenCapture.CaptureScreenshotAsTexture();
                try { File.WriteAllBytes(Path.Combine(output, "support.png"), frame.EncodeToPNG()); }
                finally { Object.Destroy(frame); }

                var gate = Object.FindFirstObjectByType<WallGate>();
                Assert.That(gate.Mode, Is.EqualTo(WallGate.GateMode.Automatic));
                yield return DriveLeg(entrance + Vector3.back * 4f, "gate");
                yield return new WaitForSeconds(.65f);
                Assert.That(TowerSelectionModal.Instance.IsGateControls, Is.True);
                yield return DriveLeg(entrance + Vector3.forward * 5f, "street");
                yield return DriveLeg(middle, "return");
                Assert.That(TowerSelectionModal.Instance.IsOpen, Is.False);
            }
            finally
            {
                hero.GetComponent<PlayerMovement>().ClearToolkitMoveInput();
                timeline = null;
            }
        }
    }
}
#endif
