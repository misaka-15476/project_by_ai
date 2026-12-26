using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class MapInterfaceBidirectionalTests
    {
        private static TileType TileAt(LevelData level, int tx, int ty)
        {
            if (tx < 0 || ty < 0 || tx >= level.Width || ty >= level.Height) return TileType.Solid;
            return (TileType)level.Grid[ty * level.Width + tx];
        }

        private static bool IsFloor(TileType t) => t == TileType.Solid || t == TileType.OneWay;
        private static bool IsPassable(TileType t) => t == TileType.Empty || t == TileType.Goal || t == TileType.OneWay;

        [Test]
        public void AuditAllMainlineRoadInterfacesBidirectional()
        {
            var issues = new List<string>();
            var atlas = new RingAtlas();
            // Unlock all 5 upper shortcuts for full bidirectional inspection
            atlas.Unlocked = (1 << RingAtlas.West.Length) - 1;

            for (int i = 0; i < RingAtlas.Order.Length; i++)
            {
                string id = RingAtlas.Order[i];
                LevelData raw = MapLibrary.Build(id);
                LevelData level = ChapterPath.Connect(raw);
                atlas.AddLedges(level);
                var world = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);

                // 1. West exit check (for every room after stage-1)
                if (i > 0)
                {
                    string westDest = atlas.Destination(id, left: true, upper: false);
                    if (westDest != RingAtlas.Order[i - 1])
                        issues.Add($"[{id}] West destination expected {RingAtlas.Order[i - 1]}, got {westDest ?? "null"}");

                    int sy = level.Spawn.Ty;
                    for (int tx = 0; tx <= Math.Min(2, level.Width - 1); tx++)
                    {
                        if (!IsPassable(TileAt(level, tx, sy)))
                            issues.Add($"[{id}] West exit blocked at ({tx},{sy})={TileAt(level, tx, sy)}");
                        if (!IsPassable(TileAt(level, tx, sy - 1)))
                            issues.Add($"[{id}] West exit headroom blocked at ({tx},{sy - 1})={TileAt(level, tx, sy - 1)}");
                        if (!IsFloor(TileAt(level, tx, sy + 1)))
                            issues.Add($"[{id}] West exit missing floor at ({tx},{sy + 1})={TileAt(level, tx, sy + 1)}");
                    }
                }

                // 2. East exit & east-return landing check (for every room before stage-4)
                if (i < RingAtlas.Order.Length - 1)
                {
                    int gy = level.Goal.Ty;
                    int landTx = level.Width - 3;

                    // Verify east return landing tile (Width - 3, Goal.Ty) used by RestoreRoom(east: true)
                    if (!IsPassable(TileAt(level, landTx, gy)))
                        issues.Add($"[{id}] East-return landing ({landTx},{gy}) blocked by {TileAt(level, landTx, gy)}");
                    if (!IsPassable(TileAt(level, landTx, gy - 1)))
                        issues.Add($"[{id}] East-return headroom ({landTx},{gy - 1}) blocked by {TileAt(level, landTx, gy - 1)}");
                    if (!IsFloor(TileAt(level, landTx, gy + 1)))
                        issues.Add($"[{id}] East-return missing floor ({landTx},{gy + 1})={TileAt(level, landTx, gy + 1)}");

                    // Verify Goal tile at east edge is reachable and open
                    if (TileAt(level, level.Width - 1, gy) != TileType.Goal)
                        issues.Add($"[{id}] East edge ({level.Width - 1},{gy}) is not Goal: {TileAt(level, level.Width - 1, gy)}");

                    // Simulate RestoreRoom(east: true, upper: false) with RoadCleared=true
                    var rec = new RoomRecord { Id = id, Cleared = true };
                    world.RestoreRoom(rec, east: true, upper: false, hp: 3, resume: false);
                    float px = world.Player.X;
                    float py = world.Player.Y;
                    if (px < 0 || px + world.Player.W > level.Width * GameConstants.TileSize)
                        issues.Add($"[{id}] East-return player X out of bounds: {px}");
                }

                // 3. Upper shortcut ledges check
                int westIdx = Array.IndexOf(RingAtlas.West, id);
                if (westIdx >= 0)
                {
                    string eastTarget = atlas.Destination(id, left: false, upper: true);
                    if (eastTarget != RingAtlas.East[westIdx])
                        issues.Add($"[{id}] Upper-east shortcut expected {RingAtlas.East[westIdx]}, got {eastTarget ?? "null"}");

                    int uy = level.Goal.Ty - 2;
                    int landTx = level.Width - 3;
                    if (!IsPassable(TileAt(level, landTx, uy)) || !IsFloor(TileAt(level, landTx, uy + 1)))
                        issues.Add($"[{id}] Upper-east landing ({landTx},{uy}) invalid: tile={TileAt(level, landTx, uy)}, floor={TileAt(level, landTx, uy + 1)}");
                }

                int eastIdx = Array.IndexOf(RingAtlas.East, id);
                if (eastIdx >= 0)
                {
                    string westTarget = atlas.Destination(id, left: true, upper: true);
                    if (westTarget != RingAtlas.West[eastIdx])
                        issues.Add($"[{id}] Upper-west shortcut expected {RingAtlas.West[eastIdx]}, got {westTarget ?? "null"}");

                    int uy = level.Spawn.Ty - 2;
                    int landTx = 2;
                    if (!IsPassable(TileAt(level, landTx, uy)) || !IsFloor(TileAt(level, landTx, uy + 1)))
                        issues.Add($"[{id}] Upper-west landing ({landTx},{uy}) invalid: tile={TileAt(level, landTx, uy)}, floor={TileAt(level, landTx, uy + 1)}");
                }
            }

            if (issues.Count > 0)
            {
                TestContext.Out.WriteLine(string.Join("\n", issues));
            }
            Assert.IsEmpty(issues, "Found mainline road interface defects:\n" + string.Join("\n", issues));
        }

        [Test]
        public void AuditAllOldCityPortalLinksBidirectional()
        {
            var issues = new List<string>();
            for (int i = 0; i < OldCity.Links.Length; i++)
            {
                var link = OldCity.Links[i];
                // Must allow A->B initially and B->A once unlocked (or immediately if Bit==0)
                if (!link.Allows(link.A.Room, 0))
                    issues.Add($"Link[{i}] {link.A.Room}->{link.B.Room} blocked initially.");
                if (!link.Allows(link.B.Room, link.Bit))
                    issues.Add($"Link[{i}] {link.B.Room}->{link.A.Room} blocked even after Bit={link.Bit} unlocked.");

                foreach (var bank in new[] { link.A, link.B })
                {
                    LevelData level = OldCity.Side(bank.Room)
                        ? MapLibrary.Build(bank.Room)
                        : ChapterPath.Connect(MapLibrary.Build(bank.Room));

                    if (bank.X <= 0 || bank.X >= level.Width - 1 || bank.Y <= 1 || bank.Y >= level.Height - 1)
                    {
                        issues.Add($"Link[{i}] {bank.Room}({bank.X},{bank.Y}) out of safe bounds ({level.Width}x{level.Height}).");
                        continue;
                    }
                    TileType body = TileAt(level, bank.X, bank.Y);
                    TileType head = TileAt(level, bank.X, bank.Y - 1);
                    TileType floor = TileAt(level, bank.X, bank.Y + 1);
                    if (!IsPassable(body))
                        issues.Add($"Link[{i}] {bank.Room}({bank.X},{bank.Y}) body tile blocked: {body}");
                    if (!IsPassable(head))
                        issues.Add($"Link[{i}] {bank.Room}({bank.X},{bank.Y - 1}) headroom blocked: {head}");
                    if (!IsFloor(floor))
                        issues.Add($"Link[{i}] {bank.Room}({bank.X},{bank.Y + 1}) missing floor: {floor}");
                }
            }

            if (issues.Count > 0)
            {
                TestContext.Out.WriteLine(string.Join("\n", issues));
            }
            Assert.IsEmpty(issues, "Found OldCity portal link defects:\n" + string.Join("\n", issues));
        }

        [Test]
        public void ChapterAdvanceMatchesRingAtlasOrderEndToEnd()
        {
            var run = MapLibrary.StartAt(RingAtlas.Order[0]);
            for (int i = 0; i < RingAtlas.Order.Length - 1; i++)
            {
                Assert.AreEqual(RingAtlas.Order[i], run.RoomId, $"Mismatch at index {i}");
                var level = MapLibrary.Build(run.RoomId);
                var dummyView = new WorldView { Cleared = true, Level = level };
                Assert.IsTrue(run.Advance(dummyView, enterTrial: false), $"Advance failed from {RingAtlas.Order[i]}");
                Assert.AreEqual(RingAtlas.Order[i + 1], run.RoomId, $"Expected {RingAtlas.Order[i + 1]} after {RingAtlas.Order[i]}");

                // Verify immediate west return matches Order[i]
                var atlas = new RingAtlas();
                Assert.AreEqual(RingAtlas.Order[i], atlas.Destination(RingAtlas.Order[i + 1], left: true, upper: false),
                    $"West return from {RingAtlas.Order[i + 1]} must go back to {RingAtlas.Order[i]}");
            }
        }

        [Test]
        public void AuditAllBellStationsHaveSafeFootingsAndUniqueBits()
        {
            Assert.AreEqual(3, OldCity.Stations.Length);
            int usedBits = 0;
            for (int i = 0; i < OldCity.Stations.Length; i++)
            {
                var st = OldCity.Stations[i];
                Assert.AreEqual(0, usedBits & st.Bit, $"Station {st.Id} reuses bit {st.Bit}");
                usedBits |= st.Bit;
                LevelData level = MapLibrary.Build(st.Room);
                Assert.IsTrue(IsPassable(TileAt(level, st.X, st.Y)), $"{st.Id} standing tile blocked.");
                Assert.IsTrue(IsPassable(TileAt(level, st.X, st.Y - 1)), $"{st.Id} headroom blocked.");
                Assert.IsTrue(IsFloor(TileAt(level, st.X, st.Y + 1)), $"{st.Id} missing floor.");
                Assert.AreSame(st, OldCity.StationIn(st.Room));
            }
        }

        [Test]
        public void ExploreSealsAndCosmeticSkinUnlocksMatchBitmasks()
        {
            Assert.AreEqual("☆☆☆ ◇◇◇", OldCity.FormatExploreSeals(0));
            Assert.IsFalse(OldCity.HasWhiteSkin(0));
            Assert.IsFalse(OldCity.HasPrismSkin(0));

            Assert.IsTrue(OldCity.HasWhiteSkin(OldCity.WhiteSpireSealBit));
            Assert.AreEqual("☆☆★ ◇◇◇", OldCity.FormatExploreSeals(OldCity.WhiteSpireSealBit));
            Assert.IsFalse(OldCity.HasPrismSkin(512 | 1024));
            Assert.IsTrue(OldCity.HasPrismSkin(512 | 1024 | 2048));
            Assert.AreEqual("★★★ ◆◆◆", OldCity.FormatExploreSeals(OldCity.AllExploreSealsMask));
            Assert.AreEqual(3, OldCity.CountParkourSeals(OldCity.AllExploreSealsMask));
            Assert.AreEqual(3, OldCity.CountPuzzleSeals(OldCity.AllExploreSealsMask));
        }
    }
}
