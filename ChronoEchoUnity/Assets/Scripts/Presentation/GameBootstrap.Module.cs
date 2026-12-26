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
            if (map && id == "aqueduct" && Array.IndexOf(Environment.GetCommandLineArgs(), "-checkAqueduct") >= 0)
                StartCoroutine(CheckAqueduct());
            if (!map && Array.IndexOf(Environment.GetCommandLineArgs(), "-inspectAtlas") >= 0)
                _inspectAtlas = EnemyAtlas.Sheets(id);
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-checkModule")>=0)
                StartCoroutine(CheckModule(level.Id));
            return true;
        }

        private Sprite[] _inspectAtlas;
        private int _strip;
        private bool _pauseArt;
        private int _artStep;

        // Optional module review screen. Play four synchronized rows, including
        // unassigned choreography and detached equipment; no campaign writes.
        private void DrawEnemySheets()
        {
            int total = _inspectAtlas.Length / 16;
            if (!_pauseArt) _artStep = (int)(Time.unscaledTime * 7) % 4;
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.grayTexture);
            if (GUI.Button(new Rect(12,12,74,34), "Prev")) _strip = (_strip + total - 1) % total;
            if (GUI.Button(new Rect(92,12,74,34), "Next")) _strip = (_strip + 1) % total;
            if (GUI.Button(new Rect(172,12,74,34), _pauseArt ? "Play" : "Pause")) _pauseArt = !_pauseArt;
            if (GUI.Button(new Rect(252,12,74,34), "Step")) { _pauseArt = true; _artStep = (_artStep+1)%4; }
            if (GUI.Button(new Rect(332,12,100,34), "Play arena")) { _inspectAtlas = null; return; }
            float size = Mathf.Min((Screen.height-96)/2f, Screen.width/2f);
            for (int row=0;row<4;row++)
            {
                var sprite = _inspectAtlas[_strip*16 + row*4 + _artStep];
                var t = sprite.texture;
                var r = sprite.rect;
                float x = Screen.width/2f + (row%2-1)*size, y = 52 + row/2*(size+20);
                GUI.DrawTextureWithTexCoords(new Rect(x,y,size,size), t,
                    new Rect(r.x/t.width,r.y/t.height,r.width/t.width,r.height/t.height));
                GUI.Label(new Rect(x,y+size,200,20),sprite.name);
            }
        }

        private IEnumerator CheckAqueduct()
        {
            Application.runInBackground = true;
            _routeCheck = true;
            // The fastest route drops at x=31. Walk farther on the first pass
            // to inspect the crown at x=36, then replay the unmodified solution.
            bool visible = true;
            for (int pass = 0; pass < 2; pass++)
            {
                _step = 0;
                _routeRoom = null;
                if (pass == 1) StartLevelInternal(MapLibrary.Build("aqueduct"));
                float deadline = Time.realtimeSinceStartup + 65;
                int[] ticks = pass == 0 ? new[] { 720 } : new[] { 750, 1452 };
                if (pass == 0)
                {
                    while (_step == 0 && Time.realtimeSinceStartup < deadline) yield return null;
                    if (_step == 0) { Application.Quit(2); yield break; }
                    for (int i = 464; i < _route.Length; i++)
                        _route[i] = i < 538 ? "1,0,0,0,0,0" : "0,0,0,0,0,0";
                }
                foreach (int target in ticks)
                {
                    while (_step < target && Time.realtimeSinceStartup < deadline) yield return null;
                    if (_step < target) { Debug.LogError($"Timed out at {_step}"); Application.Quit(2); yield break; }
                    var cam = _cameraRig.TargetCamera;
                    var gate = cam.WorldToViewportPoint(new Vector3(45, _currentView.Level.Height - 10, 0));
                    var player = _currentView.Player;
                    float x = (player.X + player.W/2)/32;
                    Debug.Log($"Aqueduct {_step} {Screen.width}x{Screen.height} x={x:F2} gateRight={gate.x:F3}");
                    if (pass == 0) visible = Mathf.Abs(x - 36) < 1 && gate.x > 0 && gate.x <= 1;
                    ScreenCapture.CaptureScreenshot($"aqueduct-{Screen.width}-{target}.png");
                    yield return new WaitForEndOfFrame();
                }
            }
            yield return new WaitForSecondsRealtime(.6f);
            Application.Quit(visible ? 0 : 3);
        }

        private IEnumerator CheckModule(string expected)
        {
            Application.runInBackground=true;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-checkEnemyArt") >= 0)
            {
                yield return new WaitForSecondsRealtime(.45f);
                var world = _engine.GetWorld();
                world.Player.InvulnTicks = 1500;
                var target = world.Enemies.Find(x => x.Id == "relay" || x.Id == "knight")
                    ?? (world.Enemies.Count > 0 ? world.Enemies[0] : null);
                if (world.Boss != null) world.Player.X = world.Boss.X - 142;
                else if (target != null) world.Player.X = target.X - (target.Id == "knight" ? 76 : 88);
                var seen = new System.Collections.Generic.HashSet<string>();
                for (int i = 0; i < 44; i++)
                {
                    yield return new WaitForSecondsRealtime(.1f);
                    foreach (var sr in FindObjectsOfType<SpriteRenderer>())
                        if (sr.enabled && sr.sprite && sr.sprite.texture.width == 2048 &&
                            sr.sprite.name.StartsWith(sr.sprite.texture.name + "_"))
                            seen.Add(sr.sprite.name);
                    if (i == 13) ScreenCapture.CaptureScreenshot("attack.png");
                }
                Debug.Log("Atlas frames " + string.Join(" ", seen));
            }
            else yield return new WaitForSecondsRealtime(4);
            ScreenCapture.CaptureScreenshot("preview.png");
            yield return new WaitForSecondsRealtime(.6f);
            bool ok=Room==expected && _currentView.ElapsedSec>0;
            Debug.Log($"Module {Room} running={ok}");
            Application.Quit(ok?0:2);
        }
    }
}
