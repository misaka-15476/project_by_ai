using System.Collections;
using ChronoEcho.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ChronoEcho.Presentation
{
    public sealed partial class GameBootstrap
    {
        private bool _cityMap;
        private bool _cityRadarMode; // false = Hollow Knight World Graph, true = single-room tile radar
        private int _mapSelectedNode = -1;
        private float _mapFade = 1f;
        private bool SeenCity(string id) => id == Room || Roads.Rooms.Exists(r=>r.Id==id);
        private bool PumpReady => Roads.Rooms.Exists(r=>r.Id=="canal" && r.Cleared);
        private void RestoreCity(GameWorld world,bool resume)
        {
            _cityMap=false;
            var id=world.Level.Id;
            if(id=="roofs" && Roads.CityEntry>0 && !PumpReady) Roads.CityFlags|=16;
            world.CityExitBlocked=id=="roofs" && !PumpReady && !Roads.Get(id).Cleared && (Roads.CityFlags&16)!=0;
            if (Roads.CityEntry < 0)
            {
                int stIdx = -Roads.CityEntry - 1;
                if (stIdx >= 0 && stIdx < OldCity.Stations.Length && OldCity.Stations[stIdx].Room == id)
                {
                    world.CityLanding(OldCity.Stations[stIdx].ToBank(), Roads.TravelHp);
                    return;
                }
            }
            int index=Roads.CityEntry-1;
            if(index>=0 && index<OldCity.Links.Length && OldCity.Links[index].Has(id) &&
                !(resume && !string.IsNullOrEmpty(Roads.Get(id).LastCheckpoint)))
                world.CityLanding(OldCity.Links[index].Here(id),Roads.TravelHp);
        }

        private bool NearCity(OldCity.Bank b)
        {
            var p=_currentView.Player;
            return Mathf.Abs((p.X+p.W/2)/32-b.X-.5f)<1.6f && Mathf.Abs((p.Y+p.H)/32-b.Y-1)<.55f;
        }
        private int FindNodeIndex(string id)
        {
            for (int i = 0; i < WorldNodes.Length; i++)
                if (WorldNodes[i].Id == id) return i;
            return 0;
        }

        private bool FastTravelTo(OldCity.BellStation target)
        {
            if (target == null || !target.Unlocked(Roads.CityFlags)) return false;
            var v = _currentView;
            if (target.Room == Room)
            {
                _cityMap = false;
                var w = _engine.GetWorld();
                w.Player.Hp = w.Player.MaxHp;
                _notice = "已在 " + target.Name + " · 生命已恢复";
                _noticeUntil = 110;
                return true;
            }
            RecordRoad();
            _chapter.Seconds += v.ElapsedSec; _chapter.Deaths += v.DeathCount;
            _chapter.Parries += v.ParryCount; _chapter.Bounces += v.EchoBounceCount; _chapter.Style += v.StylePoints;
            int maxHp = v.Player != null ? v.Player.MaxHp : 9;
            Roads.Move(_chapter, target.Room, false, false, maxHp);
            int stIdx = System.Array.IndexOf(OldCity.Stations, target);
            Roads.CityEntry = -(stIdx + 1);
            _cityMap = false;
            SaveChapter();
            StartLevelInternal(_chapter.BuildRoom());
            _audio.PlayEvent(new GameEvent { Type = GameEventType.PlateToggle, Id = "ch3", Pressed = true });
            _notice = "钟声驿站抵达 · " + target.Name + "（生命全满）";
            _noticeUntil = 150;
            return true;
        }

        private bool CityInput()
        {
            if(!OnRoad || _currentView.Mode!=GameMode.Playing || _currentView.Cleared) { _cityMap=false; return false; }

            // Auto-discover & chime Bell Station upon approaching it
            OldCity.BellStation hereStation = OldCity.StationIn(Room);
            if (!_cityMap && hereStation != null && _currentView.Player.Alive && NearCity(hereStation.ToBank()))
            {
                if (!hereStation.Unlocked(Roads.CityFlags))
                {
                    Roads.CityFlags |= hereStation.Bit;
                    var w = _engine.GetWorld();
                    w.Player.Hp = w.Player.MaxHp;
                    SaveChapter();
                    _audio.PlayEvent(new GameEvent { Type = GameEventType.PlateToggle, Id = "ch3", Pressed = true });
                    _notice = "钟声驿站已点亮 · " + hereStation.Name + "（生命恢复 · 按 N 或 B 快捷传送）";
                    _noticeUntil = 190;
                }
            }

            if(KeyDown(_keys[KeyCityMap]) || (_cityMap && KeyDown(Key.Escape)))
            {
                _cityMap = !_cityMap;
                if (_cityMap) { _mapSelectedNode = FindNodeIndex(Room); _mapFade = 0.1f; }
                FlushInputs();
                return true;
            }
            if(_cityMap)
            {
                if(KeyDown(Key.Tab)) _cityRadarMode = !_cityRadarMode;
                if(!_cityRadarMode)
                {
                    if (_mapSelectedNode < 0 || _mapSelectedNode >= WorldNodes.Length) _mapSelectedNode = FindNodeIndex(Room);
                    if (KeyDown(Key.LeftArrow) || KeyDown(Key.A)) _mapSelectedNode = (_mapSelectedNode + WorldNodes.Length - 1) % WorldNodes.Length;
                    if (KeyDown(Key.RightArrow) || KeyDown(Key.D)) _mapSelectedNode = (_mapSelectedNode + 1) % WorldNodes.Length;
                    if (KeyDown(Key.Digit1) && OldCity.Stations[0].Unlocked(Roads.CityFlags)) return FastTravelTo(OldCity.Stations[0]);
                    if (KeyDown(Key.Digit2) && OldCity.Stations[1].Unlocked(Roads.CityFlags)) return FastTravelTo(OldCity.Stations[1]);
                    if (KeyDown(Key.Digit3) && OldCity.Stations[2].Unlocked(Roads.CityFlags)) return FastTravelTo(OldCity.Stations[2]);
                    if (KeyDown(Key.Enter) || KeyDown(Key.Space))
                    {
                        var selSt = OldCity.StationIn(WorldNodes[_mapSelectedNode].Id);
                        if (selSt != null && selSt.Unlocked(Roads.CityFlags)) return FastTravelTo(selSt);
                    }
                }
                return true;
            }
            if(KeyDown(_keys[KeyInteract]))
            {
                if (hereStation != null && NearCity(hereStation.ToBank()))
                {
                    var w = _engine.GetWorld();
                    w.Player.Hp = w.Player.MaxHp;
                    Roads.CityFlags |= hereStation.Bit;
                    SaveChapter();
                    _cityRadarMode = false;
                    _cityMap = true;
                    _mapSelectedNode = FindNodeIndex(Room);
                    _mapFade = 0.1f;
                    FlushInputs();
                    return true;
                }
                foreach(var link in OldCity.Links)
                    if(link.Has(Room) && NearCity(link.Here(Room))) return UseCity(link);
            }
            return false;
        }
        private bool UseCity(OldCity.Link link)
        {
            var v=_currentView;
            if(!v.Player.Grounded || !v.Player.Alive || !NearCity(link.Here(Room)) ||
               !link.Allows(Room,Roads.CityFlags) || (link.Bit==8 && !PumpReady)) return false;
            var destination=link.Other(Room);
            RecordRoad();
            _chapter.Seconds+=v.ElapsedSec; _chapter.Deaths+=v.DeathCount;
            _chapter.Parries+=v.ParryCount; _chapter.Bounces+=v.EchoBounceCount; _chapter.Style+=v.StylePoints;
            int prevSeals = GlobalExploreSeals();
            Roads.CityFlags|=link.Bit;
            SyncExploreSeals(Roads.CityFlags);
            int newSeals = GlobalExploreSeals();
            if(link.Bit==2) Roads.Get(OldCity.Shaft).Cleared=true;
            if(link.Bit==1) Roads.Get(OldCity.Pool).Cleared=true;
            if(link.Bit==512) Roads.Get(OldCity.ChronoVault).Cleared=true;
            if(link.Bit==1024) Roads.Get(OldCity.PrismChamber).Cleared=true;
            if(link.Bit==2048) Roads.Get(OldCity.ChimeSanctum).Cleared=true;
            Roads.Move(_chapter,destination.Room,false,false,v.Player.Hp);
            Roads.CityEntry=System.Array.IndexOf(OldCity.Links,link)+1;
            SaveChapter();
            StartLevelInternal(_chapter.BuildRoom());
            if (!OldCity.HasWhiteSkin(prevSeals) && OldCity.HasWhiteSkin(newSeals))
            {
                _notice = "★ 时序白宫印记已获 · 解锁【圣白幻光围巾】外观（可在设置切换）！";
                _noticeUntil = 240;
            }
            else if (!OldCity.HasPrismSkin(prevSeals) && OldCity.HasPrismSkin(newSeals))
            {
                _notice = "◆ 三座解密殿堂全破 · 解锁【紫晶星纹围巾】外观（可在设置切换）！";
                _noticeUntil = 240;
            }
            else
            {
                _notice="抵达 · "+_currentView.Level.Name+"    N  查看路线";
                _noticeUntil=110;
            }
            return true;
        }

        private GUIStyle _cityStyle;
        private void DrawCity()
        {
            if(!OnRoad) return;
            if(_cityStyle==null) _cityStyle=new GUIStyle(_subtitleStyle){alignment=TextAnchor.MiddleCenter,wordWrap=false};
            _cityStyle.fontSize=Mathf.Clamp(Screen.width/81,12,20);
            void Tag(float x,float y,string label,bool active)
            {
                float w=_cityStyle.CalcSize(new GUIContent(label)).x+22;
                var rect=new Rect(Mathf.Clamp(x-w/2,0,Screen.width-w),y,w,_cityStyle.fontSize+11);
                var old=GUI.color;
                GUI.color=active?new Color(.04f,.32f,.34f,.95f):new Color(.08f,.09f,.14f,.92f);
                GUI.DrawTexture(rect,Texture2D.whiteTexture); GUI.color=old;
                GUI.Label(rect,label,_cityStyle);
            }
            var level=_currentView.Level;
            if(!_cityMap)
            {
                foreach(var link in OldCity.Links)
                {
                    if(!link.Has(Room)) continue;
                    var b=link.Here(Room);
                    bool near=NearCity(b);
                    if(!near) continue;
                    var at=_cameraRig.TargetCamera.WorldToScreenPoint(new Vector3(b.X+.5f,level.Height-b.Y+1.4f,0));
                    if(at.x<0 || at.x>Screen.width || at.y<0 || at.y>Screen.height) continue;
                    bool open=link.Allows(Room,Roads.CityFlags) && (link.Bit!=8 || PumpReady);
                    string name=open?"["+KeyLabel(_keys[KeyInteract])+"]  "+b.Label:(link.Bit==8?"主闸尚未放行":"另一侧上锁");
                    Tag(at.x,Mathf.Clamp(Screen.height-at.y-28,74,Screen.height-90),name,open);
                }
                OldCity.BellStation st = OldCity.StationIn(Room);
                if (st != null && NearCity(st.ToBank()))
                {
                    var at = _cameraRig.TargetCamera.WorldToScreenPoint(new Vector3(st.X + .5f, level.Height - st.Y + 2.6f, 0));
                    if (at.x >= 0 && at.x <= Screen.width && at.y >= 0 && at.y <= Screen.height)
                        Tag(at.x, Mathf.Clamp(Screen.height - at.y - 24, 74, Screen.height - 90),
                            "[" + KeyLabel(_keys[KeyInteract]) + "]  " + st.Name + " · 歇息 / 快捷传送", true);
                }
                if(Room=="stage-1" && _currentView.Tick<340)
                    Tag(Screen.width/2,76,KeyLabel(_keys[KeyCityMap])+"  地形图     靠近石拱门按 "+KeyLabel(_keys[KeyInteract])+" 探索通道",true);
                if(_engine.GetWorld().CityExitBlocked && _currentView.Player.X>75*32)
                    Tag(Screen.width/2,88,"高架断电 · 回瓦谷下层进入泵站",false);
                return;
            }
            if (Event.current.type == EventType.Repaint && _mapFade < 1f)
                _mapFade = Mathf.MoveTowards(_mapFade, 1f, Time.unscaledDeltaTime * 7.0f);
            var prior=GUI.color;
            GUI.color=new Color(.023f,.038f,.067f,.96f * _mapFade);
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
            GUI.color=new Color(prior.r, prior.g, prior.b, prior.a * _mapFade);
            if(!_cityRadarMode)
            {
                DrawWorldGraphMap(Tag);
                GUI.color=prior;
                return;
            }
            float scale=Mathf.Min(Screen.width*.83f/level.Width,Screen.height*.52f/level.Height);
            float ox=(Screen.width-level.Width*scale)/2,oy=Screen.height*.42f-level.Height*scale/2;
            for(int i=0;i<level.Grid.Length;i++)
            {
                int tile=level.Grid[i]; if(tile==0) continue;
                GUI.color=tile==2?new Color(1,.4f,.25f):tile==3?Color.cyan:new Color(.32f,.48f,.55f);
                GUI.DrawTexture(new Rect(ox+i%level.Width*scale,oy+i/level.Width*scale,scale+.4f,tile==3?2:scale+.4f),Texture2D.whiteTexture);
            }
            GUI.color=prior;
            var p=_currentView.Player;
            Tag(ox+(p.X+p.W/2)/32*scale,oy+p.Y/32*scale-22,"▼",true);
            Tag(Screen.width/2,18,level.Name+"    /    N  收起     B  使用通道",true);
            int row=0;
            foreach(var link in OldCity.Links)
            {
                if(!link.Has(Room)) continue;
                var b=link.Here(Room);
                var dest=link.Other(Room);
                string label=link.Allows(Room,Roads.CityFlags) && (link.Bit!=8 || PumpReady)?b.Label:"锁闭";
                Tag(ox+(b.X+.5f)*scale,oy+(b.Y+1)*scale,""+(++row),false);
                Tag(Screen.width/2,Screen.height*.7f+(row-1)*32,row+"    "+label+"    /    "+(SeenCity(dest.Room)?MapLibrary.Build(dest.Room).Name:"未探索"),false);
            }
            Tag(Screen.width/2,24,"当前房间雷达  ·  按 Tab 切回全城连通总图  ·  Esc / N 关闭",true);
        }

        private readonly struct MapNode
        {
            public readonly string Id, Label;
            public readonly float Nx, Ny; // normalized 0..1 coordinates on world map canvas
            public readonly int Zone; // 0..4 districts, 5=vertical hub, 6=parkour, 7=boss
            public MapNode(string id, string label, float nx, float ny, int zone) { Id=id; Label=label; Nx=nx; Ny=ny; Zone=zone; }
        }

        private static readonly MapNode[] WorldNodes =
        {
            // West Ring (District 1 + OldCity + Parkour 1)
            new MapNode("stage-1", "墨境初醒", 0.07f, 0.56f, 0),
            new MapNode("aqueduct", "引水渠", 0.14f, 0.62f, 0),
            new MapNode("canal", "泵站", 0.21f, 0.56f, 0),
            new MapNode("roofs", "雨幕屋脊", 0.21f, 0.36f, 0),
            new MapNode(OldCity.Tower, "报时塔", 0.12f, 0.32f, 5),
            new MapNode(OldCity.Pool, "蓄水池", 0.14f, 0.78f, 5),
            new MapNode(OldCity.Shaft, "排水井", 0.21f, 0.78f, 5),
            new MapNode(OldCity.PendulumChasm, "★钟摆深渊", 0.24f, 0.16f, 6),
            new MapNode(OldCity.ChronoVault, "◆双音时律室", 0.06f, 0.76f, 8),

            // Mid Ring (District 2-3 + Furnace Hub + Parkour 2 + Puzzle 2 + Knight Boss)
            new MapNode("stage-2", "档案馆", 0.30f, 0.52f, 1),
            new MapNode("sync", "同步廊", 0.36f, 0.52f, 1),
            new MapNode("stacks", "书库", 0.42f, 0.52f, 1),
            new MapNode("pendulums", "双摆天井", 0.42f, 0.34f, 1),
            new MapNode("stage-3", "破盾连斩", 0.49f, 0.52f, 2),
            new MapNode("forge", "锻造间", 0.55f, 0.52f, 2),
            new MapNode(OldCity.FurnaceWell, "熔炉深井", 0.58f, 0.34f, 5),
            new MapNode(OldCity.PrismChamber, "◆折射棱镜厅", 0.54f, 0.74f, 8),
            new MapNode("casting", "铸造廊", 0.63f, 0.52f, 2),
            new MapNode(OldCity.SlagGauntlet, "★熔渣尖刺廊", 0.66f, 0.16f, 6),
            new MapNode("knight", "⚔摆锤骑士", 0.70f, 0.44f, 7),

            // East Ring (District 4-5 + Spire Hub + Parkour 3 White Spire + Puzzle 3 + ARCHON-0)
            new MapNode("stage-5", "时序回廊", 0.76f, 0.56f, 3),
            new MapNode("rift", "裂隙", 0.81f, 0.66f, 3),
            new MapNode("shards", "碎轨", 0.85f, 0.56f, 3),
            new MapNode("mirror", "镜背密道", 0.85f, 0.38f, 3),
            new MapNode(OldCity.SpireShaft, "钟楼尖塔", 0.90f, 0.28f, 5),
            new MapNode(OldCity.ChimeSanctum, "◆三钟圣律室", 0.80f, 0.22f, 8),
            new MapNode(OldCity.WhiteSpire, "★时序白宫", 0.91f, 0.12f, 6),
            new MapNode("stairs", "阶梯", 0.91f, 0.56f, 4),
            new MapNode("vestry", "圣堂前厅", 0.93f, 0.44f, 4),
            new MapNode("stage-4", "⚔东环执鸣", 0.94f, 0.72f, 7),
        };

        private void DrawWorldGraphMap(System.Action<float,float,string,bool> tag)
        {
            float padX = Screen.width * 0.04f, padY = Screen.height * 0.10f;
            float cw = Screen.width * 0.92f, ch = Screen.height * 0.68f;
            if (_mapSelectedNode < 0 || _mapSelectedNode >= WorldNodes.Length) _mapSelectedNode = FindNodeIndex(Room);

            Vector2 NodePos(string id)
            {
                for (int i = 0; i < WorldNodes.Length; i++)
                    if (WorldNodes[i].Id == id)
                        return new Vector2(padX + WorldNodes[i].Nx * cw, padY + WorldNodes[i].Ny * ch);
                return new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            }

            void DrawLinkLine(Vector2 a, Vector2 b, Color c, float thickness)
            {
                var mat = GUI.matrix;
                var old = GUI.color;
                Vector2 d = b - a;
                float len = d.magnitude;
                if (len < 1f) return;
                float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                GUI.color = c;
                GUIUtility.RotateAroundPivot(ang, a);
                GUI.DrawTexture(new Rect(a.x, a.y - thickness * 0.5f, len, thickness), Texture2D.whiteTexture);
                GUI.matrix = mat;
                GUI.color = old;
            }

            // 1. Mainline backbone edges
            for (int i = 0; i < RingAtlas.Order.Length - 1; i++)
            {
                DrawLinkLine(NodePos(RingAtlas.Order[i]), NodePos(RingAtlas.Order[i + 1]),
                    new Color(0.35f, 0.56f, 0.68f, 0.55f), 2.5f);
            }
            // 2. OldCity, Expansion & Puzzle portal edges
            for (int i = 0; i < OldCity.Links.Length; i++)
            {
                var lk = OldCity.Links[i];
                bool unlocked = lk.Bit == 0 || (Roads.CityFlags & lk.Bit) != 0;
                Color col = (OldCity.IsPuzzle(lk.A.Room) || OldCity.IsPuzzle(lk.B.Room))
                    ? new Color(0.76f, 0.48f, 1f, unlocked ? 0.88f : 0.45f)
                    : (OldCity.IsParkour(lk.A.Room) || OldCity.IsParkour(lk.B.Room))
                    ? new Color(1f, 0.82f, 0.28f, unlocked ? 0.85f : 0.45f)
                    : new Color(0.28f, 0.92f, 0.84f, unlocked ? 0.80f : 0.35f);
                DrawLinkLine(NodePos(lk.A.Room), NodePos(lk.B.Room), col, unlocked ? 2.8f : 1.6f);
            }

            // 3. Draw clickable 30 room nodes (Hollow Knight color-coded blocks + Bell Station markers)
            var nodeStyle = new GUIStyle(_cityStyle) { fontSize = Mathf.Clamp(Screen.width / 100, 10, 13), alignment = TextAnchor.MiddleCenter };
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 5f);
            int seenCount = 0;
            for (int i = 0; i < WorldNodes.Length; i++)
            {
                var n = WorldNodes[i];
                Vector2 p = new Vector2(padX + n.Nx * cw, padY + n.Ny * ch);
                bool here = n.Id == Room;
                bool seen = SeenCity(n.Id);
                if (seen) seenCount++;
                bool selected = i == _mapSelectedNode;
                var st = OldCity.StationIn(n.Id);
                bool stUnlocked = st != null && st.Unlocked(Roads.CityFlags);

                float nw = n.Zone >= 6 ? 80f : 66f, nh = 24f;
                Rect r = new Rect(p.x - nw * 0.5f, p.y - nh * 0.5f, nw, nh);
                if (selected)
                {
                    GUI.color = new Color(1f, 0.92f, 0.42f, 0.95f);
                    GUI.DrawTexture(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), Texture2D.whiteTexture);
                }
                Color bg = here ? new Color(0.12f, 0.76f, 0.84f, pulse) :
                    n.Zone == 8 ? new Color(0.42f, 0.22f, 0.62f, seen ? 0.94f : 0.60f) :
                    n.Zone == 7 ? new Color(0.58f, 0.16f, 0.20f, seen ? 0.92f : 0.55f) :
                    n.Zone == 6 ? new Color(0.56f, 0.42f, 0.12f, seen ? 0.94f : 0.62f) :
                    n.Zone == 5 ? new Color(0.14f, 0.42f, 0.48f, seen ? 0.94f : 0.58f) :
                    new Color(0.14f, 0.20f, 0.30f, seen ? 0.90f : 0.48f);
                GUI.color = bg;
                GUI.DrawTexture(r, Texture2D.whiteTexture);
                GUI.color = here ? Color.white : (seen ? new Color(0.94f, 0.97f, 1f, 0.96f) : new Color(0.68f, 0.74f, 0.82f, 0.75f));
                string prefix = here ? "● " : stUnlocked ? "◈ " : "";
                if (GUI.Button(r, prefix + n.Label, nodeStyle))
                {
                    if (selected && stUnlocked) FastTravelTo(st);
                    else _mapSelectedNode = i;
                }
            }

            // 4. Bottom Inspector + Bell Station Fast-Travel Dock
            float dockH = 82f;
            float dockY = Screen.height - dockH - 12f;
            Rect dock = new Rect(Screen.width * 0.04f, dockY, Screen.width * 0.92f, dockH);
            GUI.color = new Color(0.04f, 0.07f, 0.12f, 0.94f);
            GUI.DrawTexture(dock, Texture2D.whiteTexture);
            GUI.color = Color.white;

            var sel = WorldNodes[_mapSelectedNode];
            var selRec = Roads.Rooms.Find(x => x != null && x.Id == sel.Id);
            bool selSeen = SeenCity(sel.Id);
            bool selCleared = selRec != null && selRec.Cleared;
            var selStation = OldCity.StationIn(sel.Id);
            string kindText = sel.Zone == 8 ? "◆ 复杂解密殿堂" : sel.Zone == 7 ? "⚔ 首领决斗场" :
                sel.Zone == 6 ? "★ 精密跳跳乐" : selStation != null ? "◈ 纵轴枢纽 · 钟声驿站" : sel.Zone == 5 ? "纵轴枢纽" : "主线区域";
            string statusText = sel.Id == Room ? "● 当前所在" : selCleared ? "✓ 已通关/已解封" : selSeen ? "已探索" : "尚未踏足";
            int unlockedStations = 0;
            for (int s = 0; s < OldCity.Stations.Length; s++)
                if (OldCity.Stations[s].Unlocked(Roads.CityFlags)) unlockedStations++;

            var leftInfo = new GUIStyle(_labelStyle) { fontSize = Mathf.Clamp(Screen.width / 74, 12, 15) };
            GUI.Label(new Rect(dock.x + 16f, dock.y + 10f, dock.width * 0.48f, 24f),
                $"选中：{sel.Label}   [{kindText}]   ·   {statusText}", leftInfo);
            GUI.Label(new Rect(dock.x + 16f, dock.y + 38f, dock.width * 0.48f, 24f),
                $"全城探索：{seenCount}/{WorldNodes.Length} 房（{Mathf.RoundToInt(seenCount * 100f / WorldNodes.Length)}%） · 驿站 {unlockedStations}/3 · 印记 {OldCity.FormatExploreSeals(Roads.CityFlags)}", _monoStyle);

            // Right side: 3 Bell Station quick-travel buttons
            float btnW = Mathf.Min(152f, (dock.width * 0.48f - 28f) / 3f);
            float startX = dock.xMax - btnW * 3f - 24f;
            GUI.Label(new Rect(startX, dock.y + 6f, btnW * 3f + 16f, 20f), "钟声驿站快捷传送（点亮后可按 1/2/3 或点击直达）", _monoStyle);
            for (int s = 0; s < OldCity.Stations.Length; s++)
            {
                var st = OldCity.Stations[s];
                bool ok = st.Unlocked(Roads.CityFlags);
                bool current = st.Room == Room;
                Rect br = new Rect(startX + s * (btnW + 6f), dock.y + 30f, btnW, 38f);
                var prevBg = GUI.backgroundColor;
                GUI.backgroundColor = current ? new Color(0.20f, 0.85f, 0.90f) : ok ? new Color(0.16f, 0.62f, 0.68f) : new Color(0.24f, 0.26f, 0.32f);
                string shortName = s == 0 ? "报时塔" : s == 1 ? "熔炉深井" : "钟楼尖塔";
                string label = current ? $"[{s + 1}] {shortName}(当前)" : ok ? $"[{s + 1}] 传送·{shortName}" : $"[{s + 1}] {shortName}(未点亮)";
                if (GUI.Button(br, label, nodeStyle) && ok)
                    FastTravelTo(st);
                GUI.backgroundColor = prevBg;
            }

            tag(Screen.width * 0.5f, 18f, "东环子钟城 · 30 房可交互总图   |   青◈=钟声驿站   紫◆=解密   金★=跳跳乐   红⚔=首领   |   点击/←→ 选房 · Tab 切雷达 · Esc/N 关闭", true);
        }

        private IEnumerator CheckCity()
        {
            Application.runInBackground=true;
            _store=new CampaignStore(new TestSlot(),s=>JsonUtility.ToJson(s),s=>JsonUtility.FromJson<CampaignSave>(s));
            foreach(var link in OldCity.Links)
            {
                var file=new CampaignSave();
                file.Current.Run=MapLibrary.StartAt(link.A.Room);
                file.Current.Story.Set("scene.prologue_done",1);
                if(link.Bit==8) file.Current.Roads.Get("canal").Cleared=true;
                _store.Save(_slot,file,true);
                LoadCampaign(file);
                if(_scene.Playing) _scene.Advance(0,true);
                foreach(var b in new[]{link.A,link.B})
                {
                    _engine.GetWorld().CityLanding(b,3);
                    yield return new WaitForSecondsRealtime(.25f);
                    Debug.Log($"City {Room} {b.X},{b.Y} grounded={_currentView.Player.Grounded} near={NearCity(b)}");
                    if(!UseCity(link) || Room!=link.Other(b.Room).Room || _store.Load(_slot,out var saved)!=SlotStatus.Ready)
                    { Application.Quit(5); yield break; }
                    LoadCampaign(saved);
                    if(_scene.Playing) _scene.Advance(0,true);
                    yield return new WaitForSecondsRealtime(.22f);
                    if(!NearCity(link.Other(b.Room))) { Debug.LogError("Landing failed "+Room); Application.Quit(6); yield break; }
                    if(OldCity.Side(Room))
                    {
                        ScreenCapture.CaptureScreenshot(Room+".png");
                        yield return new WaitForSecondsRealtime(.15f);
                        _cityMap=true;
                        yield return new WaitForSecondsRealtime(.12f);
                        ScreenCapture.CaptureScreenshot(Room+"-map.png");
                        yield return new WaitForSecondsRealtime(.15f);
                        _cityMap=false;
                    }
                }
            }
            Debug.Log("City links passed");
            Application.Quit(0);
        }
    }
}
