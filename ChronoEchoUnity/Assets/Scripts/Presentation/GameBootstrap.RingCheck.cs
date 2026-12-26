using System;
using System.Collections;
using System.IO;
using System.Collections.Generic;
using ChronoEcho.Core;
using UnityEngine;

namespace ChronoEcho.Presentation
{
    public sealed partial class GameBootstrap
    {
        private sealed class TestSlot : ISaveStorage
        {
            private readonly Dictionary<string,string> data=new Dictionary<string,string>();
            public string GetItem(string key)=>data.TryGetValue(key,out var v)?v:null;
            public void SetItem(string key,string value)=>data[key]=value;
        }

        private bool _routeCheck, _duel;
        private InputFrame DuelInput(int tick)
        {
            var input=InputFrame.CreateEmpty(tick);
            var sim=_engine.GetWorld();
            var unit=sim.Enemies.Find(e=>e.Id=="knight");
            float dx=(sim.Boss?.X??unit.X)-sim.Player.X;
            input.MoveX=Math.Abs(dx)>30?Math.Sign(dx):0;
            input.AimX=Math.Sign(dx);
            input.SlashPressed=tick%6==1;
            if(sim.CastLeft<=1 && sim.FreezeTicks<3 && Math.Abs(dx)<295){
            var cd=sim.SkillWait;
            if(sim.Energy==600 && Math.Abs(dx)<130) input.Freeze=true;
            else if(cd[3]==0 && Math.Abs(dx)<225) sim.CastRequest=4;
            else if(cd[1]==0 && Math.Abs(dx)<175) sim.CastRequest=2;
            else if(cd[0]==0 && Math.Abs(dx)>0) sim.CastRequest=1;
            else if(cd[2]==0 && Math.Abs(dx)<105 && sim.Player.Grounded) sim.CastRequest=3;
            else input.DashPressed=true;
            }
            return input;
        }
        private int _step, _rooms;
        private int _walkRoute;
        private int WalkLink()
        {
            if(_walkRoute==1)
                return Room=="stage-1"?0:Room==OldCity.Tower?1:Room=="roofs"&&!PumpReady?2:-1;
            if(_walkRoute==2)
                return Room=="aqueduct"?3:Room==OldCity.Pool?4:Room==OldCity.Shaft?5:-1;
            return -1;
        }
        private bool WalkUse()
        {
            if(_walkRoute==0 || Room!=_routeRoom || _route==null) return false;
            int index=WalkLink();
            if(index<0 || _step<(_walkRoute==1 && Room=="stage-1"?690:_route.Length)) return false;
            return UseCity(OldCity.Links[index]);
        }
        private string[] _route;
        private string _routeRoom;

        // Consume one recorded input per physics step, including hitstop and respawns.
        private InputFrame RouteInput(int tick)
        {
            var input=InputFrame.CreateEmpty(tick);
            if(_routeRoom!=Room)
            {
                _step=0; _rooms++;
                _routeRoom=Room;
                string file="route_"+Room;
                if((_walkRoute==1||_walkRoute==2) && (OldCity.Side(Room) || (Room=="roofs"&&!PumpReady) || Room=="canal" || (_walkRoute==2 && Room=="aqueduct")))
                    file="walk_"+(Room=="canal"&&_walkRoute==2?"low":Room);
                _route=Room=="prologue-home"?Array.Empty<string>():
                    File.ReadAllLines(Path.Combine(Application.dataPath,"Routes",file+".txt"));
                Debug.Log($"Route {_rooms} {Room}");
            }
            if(ProEdition && _walkRoute==3)
            {
                var combat=_engine.GetWorld();
                if(_step%40==0)
                    Debug.Log($"Battle {Room} frame={_step} hp={combat.Player.Hp} alive={combat.Enemies.FindAll(e=>e.Alive).Count} bullets={combat.Bullets.ActiveCount}");
                if(_step%240==60) combat.CastRequest=2;
                if(_step%720==290) combat.CastRequest=4;
            }
            if(++_step>Math.Max(3000,_route.Length+2400))
            {
                Debug.LogError($"Stalled {Room} at {_engine.GetWorld().Player.X}");
                Application.Quit(2);
                return input;
            }
            if(Room=="prologue-home"){input.MoveX=1;return input;}
            if(Room=="stage-4" && Story.Read(EastRing.Boss)>0)
            {
                var p=_engine.GetWorld().Player;
                float d=20*32-p.X-p.W/2;
                input.MoveX=Story.Read(EastRing.Done)>0?1:Math.Sign(d);
                input.SlashPressed=Math.Abs(d)<40 && _step%24==0;
                return input;
            }
            if(_step>_route.Length)
            {
                // Recordings end at the former marker, a few steps before the outer edge.
                if (!_module && WalkLink()<0) input.MoveX = 1;
                return input;
            }
            return ChapterRouteInput.Parse(_route[_step-1], tick);
        }

        private IEnumerator RunChapter()
        {
            Application.runInBackground=true;
            _store=new CampaignStore(new TestSlot(),s=>JsonUtility.ToJson(s),s=>JsonUtility.FromJson<CampaignSave>(s));
            _selectedChallenge=ChallengeModifier.Standard;
            _routeCheck=true;
            CreateCampaign();
            float deadline=Time.realtimeSinceStartup+300;
            while(!_save.Current.Finished && Time.realtimeSinceStartup<deadline)
            {
                if(_walkRoute!=0 && Room=="roofs" && PumpReady)
                {
                    Debug.Log($"Walk passed {_walkRoute} rooms={_rooms} deaths={_chapter.Deaths} hp={_currentView.Player.Hp}");
                    Application.Quit(0); yield break;
                }
                if(_talk==Letter) { _talk=null; Debug.Log("Letter received"); }
                if(_step>=200 && _step<206 && _routeRoom==Room)
                    ScreenCapture.CaptureScreenshot("run-"+Room+".png");
                yield return null;
            }
            yield return new WaitForSecondsRealtime(.3f);
            ScreenCapture.CaptureScreenshot("summary.png");
            yield return new WaitForSecondsRealtime(.5f);
            bool ok=_rooms==20 && _currentView.Cleared && _save.Current.Finished &&
                _store.Load(_slot,out var file)==SlotStatus.Ready && file.Current.Finished &&
                file.Current.Story.Read(EastRing.Done)==1;
            Debug.Log($"Campaign completed={ok} rooms={_rooms} deaths={_chapter.Deaths+_currentView.DeathCount}");
            Application.Quit(ok?0:2);
        }

        // Standalone rendering and save round-trip check. Never use the player's slots.
        private IEnumerator Start()
        {
            if (TryModule()) yield break;
            if(ProEdition && Array.IndexOf(Environment.GetCommandLineArgs(),"-checkDuels")>=0)
            {
                Application.runInBackground=true;
                _store=new CampaignStore(new TestSlot(),s=>JsonUtility.ToJson(s),s=>JsonUtility.FromJson<CampaignSave>(s));
                foreach(string zone in new[]{"knight","stage-4"})
                {
                    var file=new CampaignSave();
                    file.Current.Story.Set("scene.prologue_done",1);
                    file.Current.Run=MapLibrary.StartAt(zone);
                    LoadCampaign(file);
                    if(_scene.Playing) _scene.Advance(0,true);
                    _duel=true;
                    var sim=_engine.GetWorld();
                    var unit=sim.Enemies.Find(e=>e.Id=="knight");
                    int limit=480;
                    float deadline=Time.realtimeSinceStartup+95;
                    while(Time.realtimeSinceStartup<deadline)
                    {
                        unit=sim.Enemies.Find(e=>e.Id=="knight");
                        int hp=sim.Boss?.Hp??unit.Hp;
                        if(hp<=limit)
                        {
                            Debug.Log($"Duel {zone} hp={hp} player={sim.Player.Hp} deaths={sim.DeathCount} phase={sim.Boss?.Phase} tick={sim.Tick}");
                            limit-=60;
                        }
                        if(hp<=0)break;
                        yield return null;
                    }
                    Debug.Log($"Duel ended {zone} hp={sim.Boss?.Hp??unit.Hp} deaths={sim.DeathCount}");
                    _duel=false;
                }
                Application.Quit(0);yield break;
            }
            if(ProEdition && Array.IndexOf(Environment.GetCommandLineArgs(),"-checkPulse")>=0)
            {
                Application.runInBackground=true;
                _store=new CampaignStore(new TestSlot(),s=>JsonUtility.ToJson(s),s=>JsonUtility.FromJson<CampaignSave>(s));
                bool ok=true;
                foreach(string zone in new[]{"knight","stage-4"})
                for(int k=1;k<=4;k++)
                {
                    var file=new CampaignSave();
                    file.Current.Story.Set("scene.prologue_done",1);
                    file.Current.Run=MapLibrary.StartAt(zone);
                    LoadCampaign(file);
                    if(_scene.Playing) _scene.Advance(0,true);
                    var sim=_engine.GetWorld();
                    var knight=sim.Enemies.Find(e=>e.Id=="knight");
                    float x=sim.Boss?.X ?? knight.X;
                    float y=sim.Boss?.Y ?? knight.Y;
                    sim.Player.X=x-48;
                    sim.Player.Y=y;
                    sim.Player.Facing=1;
                    _presenter.measurePulse=true;
                    int sounds=_presenter.PulseSounds;
                    sim.CastRequest=k;
                    bool snap=false;
                    float deadline=Time.realtimeSinceStartup+2;
                    do
                    {
                        yield return null;
                        if(!snap && sim.PulseHits>0 && sim.CastId==k)
                        {
                            snap=true;
                            Debug.Log($"Pulse impact {zone} {k} tick={sim.PulseAge} frame={_presenter.PulseFrame}");
                            ScreenCapture.CaptureScreenshot(zone+k+".png");
                        }
                    }while((sim.CastLeft>0 || !snap) && Time.realtimeSinceStartup<deadline);
                    float audioWait=Time.realtimeSinceStartup+0.15f;
                    while(_presenter.PulsePeak<=0f && Time.realtimeSinceStartup<audioWait) yield return null;
                    int hp=sim.Boss?.Hp ?? knight.Hp;
                    int count=_presenter.PulseSounds-sounds;
                    Debug.Log($"Pulse result {zone} {k} hp={hp} hits={sim.PulseHits} sounds={count} peak={_presenter.PulsePeak}");
                    ok&=hp<480 && snap && count==1 && sim.PulseHits==new[]{1,5,2,1}[k-1] && _presenter.PulsePeak>0f;
                    yield return new WaitForSecondsRealtime(.26f);
                }
                Debug.Log($"Pulse passed={ok}");
                Application.Quit(ok?0:8);yield break;
            }
            if(ProEdition && Array.IndexOf(Environment.GetCommandLineArgs(),"-checkDepth")>=0)
            {
                Application.runInBackground=true;
                _store=new CampaignStore(new TestSlot(),s=>JsonUtility.ToJson(s),s=>JsonUtility.FromJson<CampaignSave>(s));
                float travel=0;
                foreach(string id in new[]{"stage-1","knight","stage-5","shards","mirror","stairs","stage-4"})
                {
                    var sample=new CampaignSave();
                    sample.Current.Story.Set("scene.prologue_done",1);
                    sample.Current.Run=MapLibrary.StartAt(id);
                    LoadCampaign(sample);
                    if(_scene.Playing) _scene.Advance(0,true);
                    var sim=_engine.GetWorld();
                    var drone=sim.Enemies.Find(e=>e.Drone);
                    var knight=sim.Enemies.Find(e=>e.Id=="knight");
                    int hp=sim.Boss?.MaxHp ?? knight?.MaxHp ?? drone?.MaxHp ?? sim.Enemies[0].MaxHp;
                    if((id=="stage-4" && hp!=480) || (id=="knight" && hp!=240)) { Application.Quit(8); yield break; }
                    float startX=drone?.X??0, peak=0;
                    float end=Time.realtimeSinceStartup+(drone==null ? .4f:2.4f);
                    while(Time.realtimeSinceStartup<end)
                    {
                        yield return null;
                        if(drone!=null) peak=Mathf.Max(peak,Mathf.Abs(drone.X-startX));
                    }
                    travel=Mathf.Max(travel,peak);
                    Debug.Log($"Depth {id} hp={hp} flight={peak}");
                }
                Debug.Log($"Depth passed={travel>96}");
                Application.Quit(travel>96?0:9);
                yield break;
            }
            if(ProEdition && Array.IndexOf(Environment.GetCommandLineArgs(),"-checkOverdrive")>=0)
            {
                Application.runInBackground=true;
                _store=new CampaignStore(new TestSlot(),s=>JsonUtility.ToJson(s),s=>JsonUtility.FromJson<CampaignSave>(s));
                var file=new CampaignSave();
                file.Current.Story.Set("scene.prologue_done",1);
                LoadCampaign(file);
                if(_scene.Playing) _scene.Advance(0,true);
                yield return new WaitForSecondsRealtime(.5f);
                var w=_engine.GetWorld();
                Debug.Log($"Pro start {Room} count={w.Enemies.Count} hp={w.Player.Hp}");
                for(int k=1;k<=4;k++)
                {
                    w.CastRequest=k;
                    yield return new WaitForSecondsRealtime(.1f);
                    Debug.Log($"Pro skill {k} cd={w.SkillWait[k-1]}");
                    if(w.SkillWait[k-1]<=0){Application.Quit(8);yield break;}
                    ScreenCapture.CaptureScreenshot("pro"+k+".png");
                    yield return new WaitForSecondsRealtime(.73f);
                }
                Debug.Log("Pro cast passed");
                Application.Quit(0);yield break;
            }
            foreach(var a in Environment.GetCommandLineArgs())
                if(a=="-walkHigh" || a=="-walkLow" || a=="-walkStreet")
                {
                    _walkRoute=a=="-walkHigh"?1:a=="-walkLow"?2:3;
                    yield return RunChapter(); yield break;
                }
            if (Array.IndexOf(Environment.GetCommandLineArgs(),"-checkCity")>=0) { yield return CheckCity(); yield break; }
            if (Array.IndexOf(Environment.GetCommandLineArgs(),"-checkRoads")>=0)
            {
                yield return CheckRoads();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-checkChapter")>=0 && Directory.Exists(Path.Combine(Application.dataPath,"Routes")))
            {
                yield return RunChapter();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-checkEastRing")<0) yield break;
            _store=new CampaignStore(new TestSlot(),s=>JsonUtility.ToJson(s),s=>JsonUtility.FromJson<CampaignSave>(s));
            Application.runInBackground=true;
            yield return new WaitForSecondsRealtime(.6f);
            CreateCampaign();
            yield return new WaitForSecondsRealtime(.5f);
            if(Room!="prologue-home") throw new InvalidOperationException(Room);
            ScreenCapture.CaptureScreenshot("home.png");
            yield return new WaitForSecondsRealtime(.3f);
            _talk=Sites[0];
            yield return new WaitForSecondsRealtime(.25f);
            ScreenCapture.CaptureScreenshot("speech.png");
            yield return new WaitForSecondsRealtime(.25f);
            EastRing.Leave(Story,Room);
            foreach(int n in new[]{0,2,3,8,5})
            {
                _chapter.Index=n/2; _chapter.Extension=n%2+1;
                StartLevelInternal(_chapter.BuildRoom());
                if(_scene.Playing) _scene.Advance(0,true);
                if(n==5)
                {
                    Story.Set(EastRing.Knight,1);
                    _engine.GetWorld().Player.X=24*32;
                    SyncRing();
                }
                yield return new WaitForSecondsRealtime(.9f);
                ScreenCapture.CaptureScreenshot(Room+".png");
                yield return new WaitForSecondsRealtime(.2f);
                Debug.Log("M1 check "+Room);
            }
            _chapter.Index=4; _chapter.Extension=0;
            StartLevelInternal(_chapter.BuildRoom());
            yield return new WaitForSecondsRealtime(.4f);
            _engine.GetWorld().Boss.Alive=false;
            SyncRing();
            if(_store.Load(_slot,out var loaded)!=SlotStatus.Ready) throw new InvalidOperationException("save");
            LoadCampaign(loaded);
            if(_engine.GetWorld().Boss.Alive || !_engine.GetWorld().AwaitCalibration) throw new InvalidOperationException("unlock");
            _engine.GetWorld().Player.X=19*32;
            yield return new WaitForSecondsRealtime(1);
            ScreenCapture.CaptureScreenshot("socket.png");
            yield return new WaitForSecondsRealtime(.2f);
            BeginTwist();
            yield return new WaitForSecondsRealtime(8);
            ScreenCapture.CaptureScreenshot("twist.png");
            yield return new WaitForSecondsRealtime(1);
            _scene.Advance(0,true);
            yield return new WaitForSecondsRealtime(.4f);
            ScreenCapture.CaptureScreenshot("letter.png");
            yield return new WaitForSecondsRealtime(.4f);
            if(_store.Load(_slot,out loaded)!=SlotStatus.Ready || loaded.Current.Story.Read(EastRing.Done)!=1 ||
                _engine.GetWorld().AwaitCalibration) throw new InvalidOperationException("commit");
            LoadCampaign(loaded);
            if(_engine.GetWorld().Boss.Alive || _engine.GetWorld().AwaitCalibration)
                throw new InvalidOperationException("completed calibration lost on reload");
            Debug.Log("M1 standalone OK");
            Application.Quit();
        }
    }
}
