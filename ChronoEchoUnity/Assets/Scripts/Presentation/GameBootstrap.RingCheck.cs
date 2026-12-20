using System;
using System.Collections;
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

        // Standalone rendering and save round-trip check. Never use the player's slots.
        private IEnumerator Start()
        {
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
