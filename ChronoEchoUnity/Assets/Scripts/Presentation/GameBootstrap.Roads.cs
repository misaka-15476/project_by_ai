using System;
using ChronoEcho.Core;
using UnityEngine;

namespace ChronoEcho.Presentation
{
    public sealed partial class GameBootstrap
    {
        private static readonly string[] RoadPairs = { "墨境初醒 ↔ 雨幕屋脊","双重因果 ↔ 双摆天井",
            "破盾连斩 ↔ 摆锤骑士","时序回廊 ↔ 镜背密道","镜背密道 ↔ 钟鸣前厅" };
        private static readonly string[] RoadClues = { "屋脊西侧有风穿过格栅","双摆天井西墙传来翻页声",
            "骑士厅入口上方有煤灰","镜背西墙有两层轨道","前厅西侧高处听得见回音" };
        private bool _checkingRoads,_roadJump,_roadDrop;
        private int _roadDirection;

        // Standalone traversal acceptance. Seed each far-side checkpoint in isolated
        // storage, then use normal gameplay input and the production crossing code.
        private System.Collections.IEnumerator CheckRoads()
        {
            Application.runInBackground=true;
            _checkingRoads=true;
            _store=new CampaignStore(new TestSlot(),s=>JsonUtility.ToJson(s),s=>JsonUtility.FromJson<CampaignSave>(s));
            for (int i=0;i<5;i++)
            {
                string far=RingAtlas.East[i], near=RingAtlas.West[i];
                var file=new CampaignSave();
                file.Current.Run=MapLibrary.StartAt(far);
                file.Current.Roads.Get(near).Cleared=true;
                file.Current.Story.Set("scene.prologue_done",1);
                _store.Save(_slot,file,true);
                LoadCampaign(file);
                if (_scene.Playing) _scene.Advance(0,true);
                yield return new WaitForSecondsRealtime(.3f);
                for (int leg=0;leg<3;leg++)
                {
                    string to=leg==0 ? near : leg==1 ? far : Roads.Destination(far,true,false);
                    string start=Room;
                    _roadDirection=leg==1 ? 1 : -1;
                    _roadJump=leg==0;
                    _roadDrop=leg==2;
                    float until=Time.realtimeSinceStartup+6;
                    while (Room==start && Time.realtimeSinceStartup<until) yield return null;
                    _roadDirection=0;
                    Debug.Log($"Road {i} leg={leg} {start}->{Room} expected={to} unlocked={Roads.Unlocked} pos={_currentView.Player.X},{_currentView.Player.Y}");
                    if (Room!=to || !Roads.Open(i)) { Application.Quit(3); yield break; }
                    yield return new WaitForSecondsRealtime(.17f);
                    ScreenCapture.CaptureScreenshot($"loop-{i}-{leg}.png");
                    while (_crossing && Time.realtimeSinceStartup<until) yield return null;
                    if (leg==0)
                    {
                        if (_store.Load(_slot,out var saved)!=SlotStatus.Ready || !saved.Current.Roads.Open(i))
                        { Application.Quit(4); yield break; }
                        LoadCampaign(saved);
                    }
                    yield return new WaitForSecondsRealtime(.16f);
                }
            }
            Debug.Log("All five road loops passed");
            Application.Quit(0);
        }

        private bool _resumeRoad;
        private RingAtlas Roads => _save.Current.Roads ??= new RingAtlas();
        private bool OnRoad => !_module && Campaign && (OldCity.Side(Room) || Array.IndexOf(RingAtlas.Order,Room)>=0);

        private void RecordRoad()
        {
            var world=_engine.GetWorld();
            if (world.Level.Id==Room) world.RecordRoom(Roads.Get(Room));
        }

        private void RestoreRoad(bool resume)
        {
            var w=_engine.GetWorld();
            if (_module || !Campaign || (!OldCity.Side(w.Level.Id) && Array.IndexOf(RingAtlas.Order,w.Level.Id)<0)) return;
            var record=Roads.Get(w.Level.Id);
            int copper=Array.IndexOf(ChapterRun.Routes,w.Level.Id);
            if (copper>=0 && (_chapter.Memories & (1<<copper))!=0) record.Collected=true;
            w.RestoreRoom(record,Roads.FromEast,Roads.Upper,Roads.TravelHp,resume);
            RestoreCity(w,resume);
        }

        private bool TryRoadExit()
        {
            var v=_currentView;
            var player=v.Player;
            if (!player.Alive || v.Mode!=GameMode.Playing || _crossing) return false;
            float x=(player.X+player.W/2)/32;
            var level=v.Level;
            bool left=x<.95f && _heldMoveX<-.35f;
            bool right=x>level.Width-.95f && _heldMoveX>.35f;
            if (!left && !right) return false;
            float offset=(left ? level.Spawn.Ty : level.Goal.Ty)+1-(player.Y+player.H)/32;
            bool upper=Mathf.Abs(offset-2)<.65f;
            if (!upper && Mathf.Abs(offset)>.65f) return false;
            string destination=Roads.Destination(Room,left,upper);
            if (destination==null && right && !upper)
            {
                int idx = Array.IndexOf(RingAtlas.Order, Room);
                var w = _engine.GetWorld();
                // Allow stepping back east seamlessly if already cleared or entered from the east bank
                if (idx >= 0 && idx < RingAtlas.Order.Length - 1 && (w.RoadCleared || Roads.FromEast))
                    destination = RingAtlas.Order[idx + 1];
            }
            if (destination==null || (Room=="roofs" && destination=="canal" && _engine.GetWorld().CityExitBlocked)) return false;
            RecordRoad();
            _chapter.Seconds+=v.ElapsedSec;
            _chapter.Deaths+=v.DeathCount;
            _chapter.Parries+=v.ParryCount;
            _chapter.Bounces+=v.EchoBounceCount;
            _chapter.Style+=v.StylePoints;
            Roads.Move(_chapter,destination,left,upper,player.Hp);
            SaveChapter();
            BeginPassage(left,upper);
            if (upper)
            {
                _notice="检修道已贯通 · "+RingAtlas.Names[Array.IndexOf(left ? RingAtlas.West : RingAtlas.East,destination)];
                _noticeUntil=200;
            }
            return true;
        }

        private string RoadHint()
        {
            var v=_currentView;
            float x=(v.Player.X+v.Player.W/2)/32;
            if (x<3)
            {
                int link=Array.IndexOf(RingAtlas.East,Room);
                if (link>=0) return Roads.Open(link) ? "上层 ← "+RingAtlas.Names[link]+"    下层 ← 原路返回" :
                    "头顶有风声 · 跳上格栅，向左探路";
                if (Room!="stage-1") return "← 沿原路返回";
            }
            if (x>v.Level.Width-6)
            {
                int link=Array.IndexOf(RingAtlas.West,Room);
                if (Roads.Open(link)) return "上层 → "+RingAtlas.Names[link]+"    下层 → 沿主路前进";
            }
            return null;
        }
    }
}
