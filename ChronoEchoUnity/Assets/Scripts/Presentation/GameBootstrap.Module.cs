using System;
using System.Collections;
using System.IO;
using ChronoEcho.Core;
using UnityEngine;

namespace ChronoEcho.Presentation
{
    public sealed partial class GameBootstrap
    {
        private bool _module;

        private bool TryModule()
        {
            string file=Path.Combine(Application.dataPath,"module.txt");
            if(!File.Exists(file)) return false;
            var parts=File.ReadAllText(file).Trim().Split(':');
            if(parts.Length!=2 || (parts[0]!="map" && parts[0]!="enemy"))
                throw new FormatException("Expected map:canal or enemy:Stalker");
            bool map=parts[0]=="map";
            string id=parts[1];
            var level=map ? MapLibrary.Build(id) : EnemyLibrary.Arena(id);
            _module=true;
            _storage=new TestSlot();
            _saveData=SaveStore.LoadSaveData(_storage);
            _store=new CampaignStore(_storage,s=>JsonUtility.ToJson(s),s=>JsonUtility.FromJson<CampaignSave>(s));
            _selectedChallenge=ChallengeModifier.Standard;
            _levelOrigin="training";
            if(map || id=="Zhou" || id=="Archon")
            {
                _levelOrigin="chapter";
                _save=new CampaignSave();
                _chapter=_save.Current.Run=MapLibrary.StartAt(level.Id);
                if(level.Id=="pendulums" || level.Id=="shards") EastRing.Act(Story,"Gu");
                if(level.Id=="knight") EastRing.Act(Story,"Basket");
                if(level.Id=="shards") Story.Set(EastRing.Knight,1);
            }
            StartLevelInternal(level);
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-checkModule")>=0)
                StartCoroutine(CheckModule(level.Id));
            return true;
        }

        private IEnumerator CheckModule(string expected)
        {
            Application.runInBackground=true;
            yield return new WaitForSecondsRealtime(4);
            ScreenCapture.CaptureScreenshot("preview.png");
            yield return new WaitForSecondsRealtime(.6f);
            bool ok=Room==expected && _currentView.ElapsedSec>0;
            Debug.Log($"Module {Room} running={ok}");
            Application.Quit(ok?0:2);
        }
    }
}
