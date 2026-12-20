using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    public class CombatTests
    {
        [Test]
        public void CancelRecordingDuringHitstop()
        {
            var w = Start();
            var f = InputFrame.CreateEmpty(w.Tick);
            f.EchoPressed = true;
            w.Step(f);
            Assert.That(w.Echo.State, Is.EqualTo(EchoState.Recording));
            w.HitstopTicks = 2;
            f.CancelEcho = true;
            w.Step(f);
            Step(w);
            Step(w);
            Assert.That(w.Echo.State, Is.EqualTo(EchoState.Idle));
            Assert.That(w.Echo.ToView().RecordingPath, Is.Empty);
        }

        [Test]
        public void FreezeConsumesEnergyAndDoesNotLeakIntoPractice()
        {
            var w = new GameWorld(new ChapterRun().BuildRoom());
            var f = InputFrame.CreateEmpty(0);
            f.Freeze = true;
            w.Step(f);
            Assert.That(w.Energy, Is.Zero);
            for (int i=1;i<120;i++) Step(w);
            Assert.That(w.FreezeTicks, Is.Zero);
            Step(w);
            Assert.That(w.Energy, Is.EqualTo(1));
            w.RespawnAtCheckpoint();
            Assert.That(w.Energy, Is.EqualTo(600));
            var practice = Start();
            practice.Step(f);
            Assert.That(practice.FreezeTicks, Is.Zero);
        }

        [Test]
        public void TwoEchoesClearTogetherAndResetOnDeath()
        {
            var w = new GameWorld(new ChapterRun().BuildRoom());
            for (int n=0;n<2;n++)
            {
                var toggle = InputFrame.CreateEmpty(w.Tick);
                toggle.EchoPressed = true;
                w.Step(toggle);
                for(int i=0;i<12;i++) Step(w);
                w.Step(toggle);
                Step(w);
            }
            Assert.That(w.Echo.State, Is.EqualTo(EchoState.Active));
            Assert.That(w.Partner.State, Is.EqualTo(EchoState.Active));
            var cancel = InputFrame.CreateEmpty(w.Tick);
            cancel.CancelEcho = true;
            w.Step(cancel);
            Assert.That(w.Partner.State, Is.EqualTo(EchoState.Idle));
            Assert.That(w.Echo.State, Is.EqualTo(EchoState.Idle));
            w.RespawnAtCheckpoint();
            Assert.That(w.ToWorldView().Partner, Is.Null);
        }

        [Test]
        public void RejectInvalidChapterProgress()
        {
            Assert.That(new ChapterRun { Index=5 }.Valid, Is.False);
            Assert.That(new ChapterRun { Index=4, Annex=true }.Valid, Is.False);
            Assert.That(new ChapterRun { Index=2, Annex=true }.Valid, Is.True);
        }

        [TestCase(false, 19)]
        [TestCase(true, 24)]
        public void ChapterBranchesAndCollectibles(bool trials, int count)
        {
            var run = new ChapterRun();
            var rooms = new System.Collections.Generic.HashSet<string>();
            for (int i=0; i<count; i++)
            {
                var room = run.BuildRoom();
                Assert.That(run.Valid && rooms.Add(room.Id), Is.True, room.Id);
                var end = new WorldView { Level=room, Cleared=true, MemoryTaken=run.Extension>0 && !run.Trial };
                Assert.That(run.Advance(end,trials), Is.EqualTo(i<count-1));
            }
            Assert.That(run.Found, Is.EqualTo(10));
            Assert.That(run.Seals, Is.EqualTo(trials ? 31 : 0));
        }

        [Test]
        public void SkipOptionalTrialWithoutAwardingSeal()
        {
            var run = new ChapterRun { Index=3, Extension=2, Trial=true };
            Assert.That(run.LeaveTrial(), Is.True);
            Assert.That(run.BuildRoom().Id, Is.EqualTo("stairs"));
            Assert.That(run.Seals, Is.Zero);
            Assert.That(run.LeaveTrial(), Is.False);
        }

        [Test]
        public void ContactProgressIsOptionalAndScopedToRoom()
        {
            var run = new ChapterRun { Index=3, Extension=1 };
            Assert.That(run.Valid, Is.True);
            Assert.That(run.Speak("stairs",true), Is.False);
            Assert.That(run.Speak("shards",false), Is.True);
            Assert.That(run.Contacts, Is.EqualTo(64));
            Assert.That(run.Requests, Is.Zero);
            Assert.That(run.Speak("shards",true), Is.True);
            Assert.That(run.Resolved, Is.Zero);
            Assert.That(run.Advance(new WorldView { Level=run.BuildRoom(), Cleared=true, MemoryTaken=true }), Is.True);
            Assert.That(run.Resolved, Is.EqualTo(64));
            Assert.That(run.Speak("shards",true), Is.False);
            Assert.That(new ChapterRun { Requests=1 }.Valid, Is.False);
            Assert.That(new ChapterRun { Contacts=1024 }.Valid, Is.False);
        }

        [Test]
        public void ChapterTurretsFireProgressivelyFaster()
        {
            int previous = int.MaxValue;
            for (int tier=0; tier<5; tier++)
            {
                var level = BuiltinLevels.CreateBlankEditableLevel();
                level.Chapter = true;
                level.Id = ChapterRun.Routes[2*tier];
                level.Enemies.Add(new EnemyDef { Id="test", Kind=EnemyKind.Turret, Tx=8, Ty=11 });
                var world = new GameWorld(level);
                int ticks = 0;
                while (ticks < 180 && world.Enemies[0].State != EnemyState.Recover)
                {
                    world.Step(InputFrame.CreateEmpty(world.Tick));
                    ticks++;
                }
                Assert.That(ticks, Is.LessThan(180));
                Assert.That(ticks, Is.LessThan(previous));
                previous = ticks;
            }
        }

        [Test]
        public void SanctumHammerAlternatesSlamAndSweep()
        {
            var enemy = new EnemyEntity(new EnemyDef { Id="dojo-hammer", Kind=EnemyKind.Stalker, Tx=5, Ty=11 },4);
            var ctx = new EnemyUpdateContext {
                PlayerAlive=true, PlayerRect=new RectF(195,352,18,30),
                Events=new System.Collections.Generic.List<GameEvent>()
            };
            for (int i=0; i<245; i++) enemy.Update(ctx);
            var hits=ctx.Events.FindAll(e=>e.Type==GameEventType.HammerSlam);
            Assert.That(hits.Count, Is.EqualTo(2));
            Assert.That(hits[0].Id, Is.Not.EqualTo("sweep"));
            Assert.That(hits[1].Id, Is.EqualTo("sweep"));
        }

        [Test]
        public void ChapterRoute()
        {
            var chapter = new ChapterRun();
            float elapsed = 0;
            string[] stages =
            {
                "stage-1", "aqueduct", "canal", "roofs",
                "stage-2", "sync", "stacks", "pendulums",
                "stage-3", "forge", "casting", "knight",
                "stage-5", "rift", "shards", "mirror",
                "stairs", "vestry", "stage-4"
            };
            foreach (string stage in stages)
            {
                var room = chapter.BuildRoom();
                Assert.That(room.Id, Is.EqualTo(stage));
                var w = new GameWorld(room);
                var file = stage == "stage-1" || stage == "stage-2" ? $"route{stage[6]}.txt" : $"route_{stage}.txt";
                foreach (var row in System.IO.File.ReadLines(System.IO.Path.Combine(TestContext.CurrentContext.TestDirectory, "Routes", file)))
                {
                    var data = row.Split(',');
                    var input = InputFrame.CreateEmpty(w.Tick);
                    input.MoveX = int.Parse(data[0]);
                    input.MoveY = int.Parse(data[1]);
                    input.JumpHeld = true;
                    input.JumpPressed = data[2] == "1";
                    input.DashPressed = data[3] == "1";
                    input.SlashPressed = data[4] == "1";
                    input.EchoPressed = data[5] == "1";
                    input.Freeze = data.Length > 6 && data[6] == "1";
                    input.AttackHeld = data.Length > 7 && data[7] == "1";
                    w.Step(input);
                    if (w.Cleared) break;
                }
                Assert.That(w.Cleared, Is.True, $"stage {stage}, x={w.Player.X}, deaths={w.DeathCount}");
                Assert.That(chapter.Seconds, Is.EqualTo(elapsed));
                elapsed += w.ElapsedSec;
                Assert.That(chapter.Advance(w.ToWorldView()), Is.EqualTo(stage != "stage-4"));
                Assert.That(chapter.Advance(w.ToWorldView()), Is.False);
            }
        }

        private static GameWorld Start()
        {
            var world = new GameWorld(BuiltinLevels.BuiltinStages[0]);
            for (int i = 0; i < 4; i++) Step(world);
            return world;
        }

        private static void Step(GameWorld w, bool slash = false, float y = 0, bool dash = false, bool jump = false)
        {
            var frame = InputFrame.CreateEmpty(w.Tick);
            frame.SlashPressed = slash;
            frame.MoveY = y;
            frame.DashPressed = dash;
            frame.JumpPressed = jump;
            frame.JumpHeld = true;
            w.Step(frame);
        }

        private static void Hold(GameWorld w, int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                var f = InputFrame.CreateEmpty(w.Tick);
                f.AttackHeld = true;
                f.SlashPressed = i == 0;
                w.Step(f);
            }
        }

        [TestCase(59, false)]
        [TestCase(60, true)]
        public void ChargeThresholdAndStartup(int ticks, bool charged)
        {
            var w = Start();
            Hold(w, ticks);
            for (int i = 0; i < 8; i++) Step(w);
            Assert.That(w.Player.Strike, Is.Not.EqualTo(StrikeKind.Charged));
            Step(w);
            Assert.That(w.Player.Strike == StrikeKind.Charged, Is.EqualTo(charged));
        }

        [Test]
        public void DodgeGrantsOnlyOneCounter()
        {
            var w = Start();
            var events = new System.Collections.Generic.List<GameEvent>();
            Assert.That(w.Player.Dodge(events), Is.False);
            Step(w, dash:true);
            Assert.That(w.Player.Dodge(events), Is.True);
            Assert.That(w.Player.Dodge(events), Is.False);
            Step(w, slash:true);
            Assert.That(w.Player.Strike, Is.EqualTo(StrikeKind.Riposte));
            Assert.That(w.Player.CounterTicks, Is.Zero);
        }

        [Test]
        public void DojoHeavyBreaksThenExecutes()
        {
            var w = new GameWorld(BuiltinLevels.Training());
            var hammer = w.Enemies.Find(e => e.Hammer);
            w.Player.X = hammer.X - 40;
            for (int i=0;i<5;i++) Step(w);
            Hold(w, 65);
            for (int i=0;i<14;i++) Step(w);
            Assert.That(hammer.Stunned && hammer.Alive, Is.True);
            Hold(w, 65);
            for (int i=0;i<14;i++) Step(w);
            Assert.That(hammer.Alive, Is.False);
            Assert.That(w.Enemies.Exists(e => e.Drone && e.Alive), Is.True);
        }

        [Test]
        public void ChainFinishesThenRestarts()
        {
            var w = Start();
            foreach (var type in new[] { StrikeKind.First, StrikeKind.Second, StrikeKind.Finisher, StrikeKind.First })
            {
                Step(w, true);
                Assert.That(w.Player.Strike, Is.EqualTo(type));
                for (int i = 1; i < 24; i++) Step(w);
            }
            for (int i = 0; i < 60; i++) Step(w);
            Step(w, true);
            Assert.That(w.Player.Strike, Is.EqualTo(StrikeKind.First));
        }

        [Test]
        public void BufferedDirectionFiresOnlyOnce()
        {
            var w = Start();
            Step(w, true);
            for (int i = 1; i < 22; i++) Step(w);
            Step(w, true, -1);
            Step(w);
            Step(w);
            Assert.That(w.Player.Strike, Is.EqualTo(StrikeKind.Rising));
            Assert.That(w.Player.SlashDirY, Is.EqualTo(-1));
            for (int i = 0; i < 30; i++) Step(w);
            Assert.That(w.Player.NextSlashId, Is.EqualTo(2));
        }

        [Test]
        public void PlungeBouncesOnlyOnceOnDamage()
        {
            var w = Start();
            Step(w, jump: true);
            for (int i = 0; i < 8; i++) Step(w);
            Step(w, true, 1);
            Assert.That(w.Player.Strike, Is.EqualTo(StrikeKind.Plunge));
            w.Player.DashReady = false;
            w.Player.OnStrikeDamage();
            Assert.That(w.Player.Vy, Is.LessThan(0));
            Assert.That(w.Player.DashReady, Is.True);
            w.Player.Vy = 12;
            w.Player.OnStrikeDamage();
            Assert.That(w.Player.Vy, Is.EqualTo(12));
        }

        [Test]
        public void DashAndAirAreDistinct()
        {
            var w = Start();
            Step(w, true, dash: true);
            Assert.That(w.Player.Strike, Is.EqualTo(StrikeKind.Dash));
            w = Start();
            Step(w, jump: true);
            Step(w, true);
            Assert.That(w.Player.Strike, Is.EqualTo(StrikeKind.Air));
        }

        [Test]
        public void EchoRetainsRecordedStrike()
        {
            var w = Start();
            var echo = w.Echo;
            var events = new System.Collections.Generic.List<GameEvent>();
            echo.HandleToggle(w.Player, events);
            for (int i = 0; i < 12; i++) Step(w, i == 0, dash: i == 0);
            echo.HandleToggle(w.Player, events);
            echo.StepPlayback(events);
            Assert.That(echo.Strike, Is.EqualTo(StrikeKind.Dash));
        }

        [Test]
        public void FinisherStunsStalkerButDoesNotBypassShield()
        {
            var enemy = new EnemyEntity(new EnemyDef { Kind = EnemyKind.Stalker });
            enemy.ApplyImpact(StrikeKind.Finisher, enemy.X - 1);
            Assert.That(enemy.Stunned && enemy.Vx > 0, Is.True);
            var guard = new EnemyEntity(new EnemyDef { Kind = EnemyKind.Shield });
            guard.ApplyImpact(StrikeKind.Finisher, guard.X - 1);
            Assert.That(guard.Stunned, Is.False);
        }
    }
}
