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

        private bool _routeCheck;
        private int _step, _rooms;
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
                string file=Room=="stage-1"?"route1":Room=="stage-2"?"route2":"route_"+Room;
                _route=Room=="prologue-home"?Array.Empty<string>():
                    File.ReadAllLines(Path.Combine(Application.dataPath,"Routes",file+".txt"));
                Debug.Log($"Route {_rooms} {Room}");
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
            if(_step>_route.Length) return input;
            var data=_route[_step-1].Split(',');
            input.MoveX=int.Parse(data[0]); input.MoveY=int.Parse(data[1]);
            input.JumpHeld=true;
            input.JumpPressed=data[2]=="1"; input.DashPressed=data[3]=="1";
            input.SlashPressed=data[4]=="1"; input.EchoPressed=data[5]=="1";
            input.Freeze=data.Length>6 && data[6]=="1";
            input.AttackHeld=data.Length>7 && data[7]=="1";
            return input;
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
