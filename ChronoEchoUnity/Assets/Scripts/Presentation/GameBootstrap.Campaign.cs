using System;
using ChronoEcho.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ChronoEcho.Presentation
{
    public sealed partial class GameBootstrap
    {
        private CampaignStore _store;
        private CampaignSave _save;
        private int _slot, _rewindZone, _journalPage;
        private bool _slotsOpen, _confirmNew, _journal, _saveFailed;
        private string _slotMessage="";
        private readonly SlotStatus[] _status=new SlotStatus[CampaignStore.Slots];
        private readonly string[] _slotNames=new string[3];
        private readonly CampaignSave[] _files=new CampaignSave[CampaignStore.Slots];
        private StoryProgress Story => _save.Current.Story;
        private static readonly string[] LegacyKeysForImport={
            "CE.v052.test.chapter","CE.v051.test.chapter","CE.v05.test.chapter","CE.v04.chapter"
        };

        private readonly SceneClock _scene=new SceneClock();
        private SpriteAnimationLibrary.Motion _scenePose;
        private float _sceneZoom;
        private Vector3 _sceneOrigin;
        private readonly struct Cue
        {
            public readonly float At;
            public readonly string Caption;
            public readonly PlayerAnimState Pose;
            public readonly float Look, Gain;
            public Cue(float at,string caption,PlayerAnimState pose,float look,float gain)
            { At=at; Caption=caption; Pose=pose; Look=look; Gain=gain; }
        }
        private Cue[] LinkCues;
        private static readonly Cue[] Canal={
            new Cue(0,"暗渠泵站   /   接入中",PlayerAnimState.Idle,0,1),
            new Cue(.6f,"陈伯    听得见吗？",PlayerAnimState.Idle,1.4f,.42f),
            new Cue(1.7f,"Enter / L3 接听通讯    ·    Tab / View 查看行程",PlayerAnimState.Idle,2.5f,.42f),
            new Cue(3f,"",PlayerAnimState.Idle,0,1)
        };
        private int _cueIndex;

        private void BeginRoomScene()
        {
            if (_chapter==null || _currentView.Level.Id!="canal" || Story.Read("scene.link")!=0) return;
            StartCues(Canal);
        }

        private void StartCues(Cue[] cues)
        {
            LinkCues=cues;
            _audio.Twist=_cut;
            var cam=_cameraRig.TargetCamera;
            if (cam==null) return;
            _sceneOrigin=cam.transform.position;
            _sceneZoom=cam.orthographicSize;
            _scenePose=default; _cueIndex=0;
            FlushInputs();
            _audio.UpdateMusic(_currentView);
            _scene.Start(LinkCues[LinkCues.Length-1].At,()=>
            {
                bool finish=_cut;
                RestoreScene();
                if(finish)
                {
                    if(EastRing.Calibrate(Story)) SaveChapter();
                    SyncRing(); _talk=Letter;
                }
                else if (Story.Set("scene.link",1)) SaveChapter();
            });
        }

        private void RestoreScene()
        {
            var cam=_cameraRig.TargetCamera;
            _cut=false; _audio.Twist=false;
            if (cam!=null) { cam.orthographicSize=_sceneZoom; cam.transform.position=_sceneOrigin; }
            _audio.SetStoryMix(1);
            FlushInputs();
        }

        private void CloseStoryUI()
        {
            if (_scene.Playing) { _scene.Cancel(); RestoreScene(); }
            _journal=_slotsOpen=_confirmNew=false;
            _talk=null;
            if (_audio!=null) _audio.SetStoryMix(1);
        }

        private void UpdateRoomScene()
        {
            if (_currentView.Mode==GameMode.Paused) { CloseStoryUI(); return; }
            float dt=Mathf.Min(.1f,Time.unscaledDeltaTime);
            _scene.Advance(dt,ConfirmUI()||CancelUI());
            if (!_scene.Playing) return;
            while (_cueIndex<LinkCues.Length-2 && LinkCues[_cueIndex+1].At<=_scene.Time) _cueIndex++;
            var a=LinkCues[_cueIndex]; var b=LinkCues[_cueIndex+1];
            float t=Mathf.SmoothStep(0,1,Mathf.InverseLerp(a.At,b.At,_scene.Time));
            float shift=Mathf.Lerp(a.Look,b.Look,t);
            _audio.UpdateMusic(_currentView);
            _audio.SetStoryMix(Mathf.Lerp(a.Gain,b.Gain,t));
            var cam=_cameraRig.TargetCamera;
            cam.orthographicSize=_sceneZoom-shift*.42f;
            cam.transform.position=_sceneOrigin+Vector3.right*shift;
            _scenePose.Advance(a.Pose,dt);
            _presenter.SetStoryPose(_scenePose);
        }

        private void DrawRoomScene()
        {
            float w=Screen.width,h=Screen.height;
            GUI.DrawTexture(new Rect(0,0,w,48),_texBgDark);
            GUI.DrawTexture(new Rect(0,h-84,w,84),_texBgDark);
            if(_cut)
            {
                for(int i=0;i<4;i++)
                    GUI.DrawTexture(new Rect(w/2-240+120*i,h/2-35,120,57),Art02.Tex(_scene.Time>1+i*1.3f?"M1_PipeOn":"M1_PipeOff"));
                if(_scene.Time>=13) GUI.DrawTexture(new Rect(w/2-44,h/2+30,88,88),Art02.Tex("M1_Gear"));
            }
            GUI.Label(new Rect(0,h-73,w,34),LinkCues[_cueIndex].Caption,_subtitleStyle);
            GUI.Label(new Rect(0,h-40,w,26),"空格 / A 跳过",_subtitleStyle);
        }

        private void InitCampaign()
        {
            _store=new CampaignStore(_storage,s=>JsonUtility.ToJson(s),s=>JsonUtility.FromJson<CampaignSave>(s));
            _slot=Mathf.Clamp(PlayerPrefs.GetInt("CE.slot",0),0,CampaignStore.Slots-1);
            RefreshSlots();
            if (PlayerPrefs.HasKey("CE.imported.061")) return;
            bool failed=false;
            foreach (var key in LegacyKeysForImport)
            {
                if (!PlayerPrefs.HasKey(key) || PlayerPrefs.HasKey("CE.imported."+key)) continue;
                int free=Array.IndexOf(_status,SlotStatus.Empty);
                if (free<0) { _slotMessage="旧版存档仍在原位置，当前没有空槽。"; failed=true; break; }
                try
                {
                    string raw=PlayerPrefs.GetString(key);
                    if (!raw.Contains("\"Index\"") || !raw.Contains("\"Annex\"")) throw new ArgumentException();
                    var run=JsonUtility.FromJson<ChapterRun>(raw);
                    if (run==null || !run.Valid) throw new ArgumentException();
                    var file=new CampaignSave { Current=new CampaignPoint { Run=run,Story=RadioJobs.Migrate(run) } };
                    _store.MarkEntry(file);
                    if (!_store.Save(free,file)) { failed=true; continue; }
                    PlayerPrefs.SetInt("CE.imported."+key,1);
                    RefreshSlots();
                    _slotMessage="已导入旧进度，原版存档保留。";
                }
                catch (ArgumentException) { _slotMessage="有一份旧进度无法读取，原文件保留。"; failed=true; }
            }
            if (!failed) PlayerPrefs.SetInt("CE.imported.061",1);
            PlayerPrefs.Save();
        }

        private void RefreshSlots()
        {
            for (int i=0;i<_files.Length;i++)
            {
                _status[i]=_store.Load(i,out _files[i]);
                _slotNames[i]=_files[i]?.Current.Run.BuildRoom().Name;
            }
            _rewindZone=_files[_slot]?.Current.Run.Index ?? 0;
        }

        private bool FireStory(StorySignal signal)
        {
            if (_chapter==null || _save==null || _levelOrigin!="chapter" || _chapter.Trial || _save.Current.Finished) return false;
            if(signal==StorySignal.Exit) { EastRing.Leave(Story,Room); return true; }
            return false;
        }

        private void SaveChapter()
        {
            if (_save==null || _chapter==null || _levelOrigin!="chapter") return;
            if (OnRoad && Room==_chapter.RoomId) RecordRoad();
            _store.MarkEntry(_save);
            _saveFailed=!_store.Save(_slot,_save);
            if (!_saveFailed) _status[_slot]=SlotStatus.Ready;
        }

        private void SelectSlot(int i)
        {
            _slot=i; _confirmNew=false; _slotMessage="";
            _rewindZone=_files[i]?.Current.Run.Index ?? 0;
            PlayerPrefs.SetInt("CE.slot",i);
            PlayerPrefs.Save();
        }

        private void OpenSlots()
        {
            RefreshSlots(); _confirmNew=false; _slotsOpen=true;
        }

        private void LoadCampaign(CampaignSave file)
        {
            _slotsOpen=_confirmNew=_saveFailed=false;
            _slotMessage="";
            _save=file; _chapter=file.Current.Run; _resumeRoad=true;
            _selectedChallenge=_chapter.Challenge;
            _levelOrigin="chapter";
            StartLevelInternal(Story.Read("scene.home")==1 && Story.Read("scene.prologue_done")==0 ? BuiltinLevels.Home() : _chapter.BuildRoom());
        }

        private void ContinueChapter()
        {
            RefreshSlots();
            var file=_files[_slot];
            if (file==null || file.Current.Finished || file.Current.Chapter!=1)
            {
                OpenSlots();
                if (file!=null) _slotMessage=file.Current.Finished ? "本周目已通关，可将区域快照复制到空槽。" : "当前版本尚未包含该章节。";
                return;
            }
            bool recovered=_status[_slot]==SlotStatus.Backup;
            LoadCampaign(file);
            if (recovered)
            {
                SaveChapter();
                _notice="已从备份恢复章节进度"; _noticeUntil=300;
            }
        }

        private void StartChapter()
        {
            RefreshSlots();
            if (_status[_slot]!=SlotStatus.Empty)
            {
                OpenSlots();
                _confirmNew=_status[_slot]!=SlotStatus.Newer;
                return;
            }
            CreateCampaign();
        }

        private void CreateCampaign()
        {
            var file=new CampaignSave();
            file.Current.Run.Challenge=_selectedChallenge;
            file.Current.Story.Set("scene.home",1);
            _store.MarkEntry(file);
            if (!_store.Save(_slot,file,true)) { _slotMessage="写入失败，请检查存储空间。"; OpenSlots(); return; }
            RefreshSlots();
            LoadCampaign(file);
        }

        private void CopyEntry()
        {
            int free=Array.IndexOf(_status,SlotStatus.Empty);
            if (free<0) { _slotMessage="回溯需要一个空槽，原存档未更改。"; return; }
            var branch=_store.Rewind(_files[_slot],_rewindZone);
            if (branch==null || !_store.Save(free,branch))
            { _slotMessage="没有可用的区域快照，或写入失败。"; return; }
            RefreshSlots();
            SelectSlot(free);
            LoadCampaign(branch);
        }

        private static bool CancelUI() => KeyDown(Key.Escape) || Gamepad.current?.buttonEast.wasPressedThisFrame==true;
        private static bool ConfirmUI() => WasConfirmPressed() || Gamepad.current?.buttonSouth.wasPressedThisFrame==true;
        private static bool ToggleBook() => KeyDown(Key.Tab) || Gamepad.current?.selectButton.wasPressedThisFrame==true;
        private static int PageStep()
        {
            var pad=Gamepad.current;
            if (KeyDown(Key.LeftArrow) || pad?.dpad.left.wasPressedThisFrame==true) return -1;
            return KeyDown(Key.RightArrow) || pad?.dpad.right.wasPressedThisFrame==true ? 1 : 0;
        }

        private bool UpdateBook()
        {
            if (_slotsOpen)
            {
                if (CancelUI() || ToggleBook())
                {
                    if (_confirmNew) _confirmNew=false; else _slotsOpen=false;
                }
                else if (_confirmNew)
                {
                    if (ConfirmUI()) CreateCampaign();
                }
                else
                {
                    int step=PageStep();
                    if (step!=0) SelectSlot((_slot+step+3)%3);
                    var pad=Gamepad.current;
                    if (KeyDown(Key.R) || pad?.buttonWest.wasPressedThisFrame==true) StartChapter();
                    else if (ConfirmUI())
                    {
                        if (_status[_slot]==SlotStatus.Empty) StartChapter();
                        else ContinueChapter();
                    }
                    else if (_files[_slot]!=null)
                    {
                        int delta=KeyDown(Key.UpArrow)||pad?.dpad.up.wasPressedThisFrame==true ? -1 :
                            KeyDown(Key.DownArrow)||pad?.dpad.down.wasPressedThisFrame==true ? 1 : 0;
                        _rewindZone=Mathf.Clamp(_rewindZone+delta,0,_files[_slot].Current.Run.Index);
                        if (KeyDown(Key.Y) || pad?.buttonNorth.wasPressedThisFrame==true) CopyEntry();
                    }
                }
                return true;
            }
            if (_journal)
            {
                if (_saveFailed && ConfirmUI()) SaveChapter();
                if (ToggleBook() || CancelUI() || Gamepad.current?.startButton.wasPressedThisFrame==true) { _journal=false; _audio.SetStoryMix(1); }
                else _journalPage=(_journalPage+PageStep()+Heading.Length)%Heading.Length;
                return true;
            }
            if (!ToggleBook() || _binding>=0 || _archiveOpen) return false;
            if (_currentView.Mode==GameMode.Title) { OpenSlots(); return true; }
            if (_chapter==null || _currentView.Cleared || !_currentView.Player.Alive) return false;
            FlushInputs(); _audio.SetStoryMix(0); _journal=true; _journalPage=0;
            return true;
        }

        private static readonly string[] Heading={"行程与委托","人物通讯","关键物品","设施与区域","检修捷径"};
        private static readonly string[] Status={"未发现","未接取","进行中","待交付","可补交","已完成","已错过","未完成"};
        private static readonly string[] Objectives={
            "越过引水桥，沿屋脊前往档案馆", "穿过双生锁室，从天井下到铸造厂",
            "解除熔炉封锁，突破摆锤骑士的防线", "沿断轨与镜廊前往圣堂", "穿过钟鸣前厅，击败东环守卫"
        };

        private void DrawBook()
        {
            var matrix=GUI.matrix;
            float scale=Mathf.Min(Screen.width/900f,Screen.height/560f);
            GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-860*scale)/2,(Screen.height-520*scale)/2,0),
                Quaternion.identity,new Vector3(scale,scale,1));
            GUI.DrawTexture(new Rect(0,0,860,520),_texBgDark);
            GUI.DrawTexture(new Rect(0,0,860,4),_texCyan);
            GUI.Label(new Rect(24,16,810,38),_slotsOpen?"章节存档":"第一章   /   行程日志",_titleStyle);
            if (_slotsOpen) DrawSlots(); else DrawJournal();
            GUI.matrix=matrix;
        }

        private void DrawSlots()
        {
            if (_confirmNew)
            {
                GUI.Label(new Rect(50,145,760,42),$"覆盖存档 0{_slot+1} 的本周目进度和全部区域快照？",_titleStyle);
                GUI.Label(new Rect(40,203,780,30),"全局档案和试炼纪录保留。此操作无法撤销。",_subtitleStyle);
                if (GUI.Button(new Rect(186,292,228,46),"返回  Esc / B",_buttonStyle)) _confirmNew=false;
                if (GUI.Button(new Rect(442,292,228,46),"确定新开  Enter / A",_accentButtonStyle)) CreateCampaign();
                return;
            }
            for (int i=0;i<3;i++)
            {
                var file=_files[i]; var point=file?.Current;
                int x=28+272*i;
                GUI.DrawTexture(new Rect(x,76,256,144),_texBgPanel);
                if (GUI.Button(new Rect(x,76,256,40),"存档  0"+(i+1),i==_slot?_accentButtonStyle:_buttonStyle)) SelectSlot(i);
                string summary=point==null ? (_status[i]==SlotStatus.Empty?"空槽":_status[i]==SlotStatus.Newer?"需要更高版本":"存档损坏") :
                    (point.Finished?"已通关":_slotNames[i])+"   ·   记忆 "+point.Run.Found+"/10";
                GUI.Label(new Rect(x,122,256,26),summary,_subtitleStyle);
                if (point != null && point.Roads != null)
                {
                    int seenRooms = point.Roads.Rooms != null ? point.Roads.Rooms.Count : 0;
                    string sealLine = $"探索 {Mathf.Min(OldCity.TotalWorldRooms, seenRooms)}/{OldCity.TotalWorldRooms} 房  ·  {OldCity.FormatExploreSeals(point.Roads.CityFlags)}";
                    GUI.Label(new Rect(x,150,256,24), sealLine, _monoStyle);
                }
                if (point!=null)
                {
                    GUI.Label(new Rect(x,153,256,25),_status[i]==SlotStatus.Backup?"将使用备份":ChallengeLabels[(int)point.Run.Challenge],_subtitleStyle);
                    if (file.SavedUtc>0 && file.SavedUtc<=DateTime.MaxValue.Ticks)
                        GUI.Label(new Rect(x,179,256,24),new DateTime(file.SavedUtc,DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd  HH:mm"),_subtitleStyle);
                }
            }
            var selected=_files[_slot];
            if (selected!=null)
            {
                for (int i=0;i<=selected.Current.Run.Index;i++)
                    if (!string.IsNullOrEmpty(selected.Entries[i]) &&
                        GUI.Button(new Rect(30+i*162,244,150,34),DistrictNames[i],i==_rewindZone?_accentButtonStyle:_buttonStyle)) _rewindZone=i;
                if (GUI.Button(new Rect(258,292,344,36),"从该区快照复制到空槽  [Y]",_buttonStyle)) { CopyEntry(); return; }
            }
            GUI.Label(new Rect(22,340,816,30),_slotMessage,_subtitleStyle);
            if (GUI.Button(new Rect(50,384,220,44),"返回  Esc / B",_buttonStyle)) _slotsOpen=false;
            if (_status[_slot]!=SlotStatus.Newer && GUI.Button(new Rect(316,384,220,44),"新周目  R / X",_buttonStyle)) StartChapter();
            if (selected!=null && !selected.Current.Finished && GUI.Button(new Rect(582,384,220,44),"继续  Enter / A",_accentButtonStyle)) ContinueChapter();
            GUI.Label(new Rect(10,456,840,30),"← → 选择槽位     ↑ ↓ 选择快照     自动保存剧情进度，继续时从所在房间入口开始",_subtitleStyle);
        }

        private void DrawJournal()
        {
            for (int i=0;i<Heading.Length;i++)
                if (GUI.Button(new Rect(36+i*159,68,152,36),Heading[i],i==_journalPage?_accentButtonStyle:_buttonStyle)) _journalPage=i;
            GUI.Label(new Rect(44,122,780,30),_currentView.Level.Name+"   /   "+
                (_chapter.Trial?ChapterRun.TrialRules[_chapter.Index]:Objectives[_chapter.Index]),_headerStyle);
            for (int i=0;i<5;i++)
            {
                int y=162+i*52;
                string detail=_journalPage==4 ? (Roads.Open(i) ?
                    RingAtlas.Names[i]+"    "+RoadPairs[i] : "尚未贯通    ·    "+RoadClues[i]) : Detail(i);
                GUI.DrawTexture(new Rect(36,y,788,46),_texBgPanel);
                GUI.Label(new Rect(50,y+12,158,26),_journalPage==4 ? (Roads.Open(i) ? "已贯通" : "未发现") : DistrictNames[i],_headerStyle);
                GUI.Label(new Rect(212,y+12,600,26),detail,_labelStyle);
            }
            GUI.Label(new Rect(42,432,760,26),_saveFailed?"保存失败，检查可用空间后按 Enter / A 重试":"剧情选择即时保存   ·   重新挑战时保留已提交的选择与委托物品",_subtitleStyle);
            if (GUI.Button(new Rect(280,468,300,36),"返回  Tab / Esc / 手柄 View",_buttonStyle)) { _journal=false; _audio.SetStoryMix(1); }
        }
    }
}
