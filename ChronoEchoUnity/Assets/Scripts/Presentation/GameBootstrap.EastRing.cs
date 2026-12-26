using System;
using ChronoEcho.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ChronoEcho.Presentation
{
    public sealed partial class GameBootstrap
    {
        private sealed class Contact
        {
            public readonly string Key,Line,Options;
            public readonly float X,Y;
            public Contact(string key,float x,float y,string line,string options="")
            { Key=key; X=x; Y=y; Line=line; Options=options; }
        }
        private Contact _talk;
        private int _choice;
        private bool _cut, _swing;
        private float _bossAt;
        private bool Campaign => _chapter!=null && !_chapter.Trial && _levelOrigin=="chapter" && !_save.Current.Finished;
        private string Room => _currentView.Level.Id;
        private static readonly Contact Letter=new Contact("Letter",34,14,"温婆托气动筒送来的纸条：哥，水滚开了！我在高坡药铺。药有点苦，回来给我带块饼。——阿穗");
        private static readonly Contact Socket=new Contact("Socket",20,14,"主轴已解锁。按下校准杆，将东环重新并网。","校准主轴|暂时离开");
        private static readonly Contact[] Sites={
            new Contact("Kettle",10,12,"林迟：九十九度。再添多少煤，水面也只冒这一圈白泡。得去东环松开子钟。"),
            new Contact("Asui",19,12,"阿穗：哥，别再拿手试水了。你去修钟，我替你听着锅。"),
            new Contact("Chen",6,12,"陈伯：下层暗阀能救北岸的人。全开会泡掉粮仓，半开还得等港口接应。过了闸就回不来了。"),
            new Contact("Valve",22,18,"东渠止回阀 · 开度将保持到中环接手。","全开分洪|半开保粮"),
            new Contact("Gu",6,12,"顾明：林迟？听得到吗？药检柜还有三包草引。带上。往下走，井口能寄回去。柜底那张复写蓝纸……你自己拿主意。","取药和蓝纸|只取药"),
            new Contact("Elder",57,12,"西巷老妇：我家还有人等着退热。你手里那几包药，能匀一包吗？","分她一包|全部留下"),
            new Contact("Tube",75,20,"井口气动筒 · 将剩下的草引送往高坡温婆药铺？","寄药|暂不寄出"),
            new Contact("Basket",7,12,"郑嫂的饼篮里夹着一块工牌。背面写着：阿铁。请把它交给断轨站的邮差。"),
            new Contact("Pipe",38,14,"周衡：别动那根红管。闸后十二个人，还靠它喘气。"),
            new Contact("Xiaozhou",78,12,"陆小舟：信号通了！工牌我可以捎走。那张复写蓝纸呢？","抄送工联|只送总馆"),
            new Contact("Gate",6,12,"圣堂旧广播：东环执鸣拒绝远程接管。手动校准将解除本地保护。")
        };
        private static readonly string[] SiteRooms={"prologue-home","prologue-home","canal","canal","stacks","pendulums","pendulums","casting","knight","shards","stairs"};
        private static readonly string[] Devices={"Zipline","Shaft","Cage","Bridge"};
        private static readonly string[] Tasks={"北岸分洪","三包草引","阿铁的工牌","断轨送信","东环校准"};
        private static readonly string[] People={"陈伯","顾明","郑嫂","陆小舟","圣堂旧广播"};
        private static readonly string[] Items={"草引","阿铁工牌","复写蓝纸","校准齿 C-07",""};
        private static readonly string[] Met={"Chen","Gu","Basket","Xiaozhou","Gate"};
        private string Detail(int i)
        {
            if(_journalPage==1) return People[i]+(Story.Read("met."+Met[i])>0?"   已联系":"   尚未联系");
            if(_journalPage==2) return i==4?"":Items[i]+(Story.Read("item.ITM-00"+(i==3?2:i+5))>0?"   持有":"   未持有");
            if(_journalPage==3) return (i==4?"主轴":"回流管")+new[]{"   熄灭","   待机","   接通"}[Story.Read(i==4?"facility.GRID_MAIN":EastRing.Grid(i))];
            return Tasks[i]+"   "+(i==4?(Story.Read(EastRing.Done)>0?"已并网":"待校准"):Status[(int)EastRing.Phase(Story,i+1)]);
        }
        private bool Near(Contact c)
        {
            var p=_currentView.Player;
            return Mathf.Abs((p.X+p.W/2)/32-c.X)<2.6f && Mathf.Abs((p.Y+p.H)/32-c.Y)<3.5f;
        }
        private Contact NearbyContact()
        {
            if(!Campaign || !_currentView.Player.Alive) return null;
            if(Room=="stage-4")
            {
                if(Story.Read(EastRing.Boss)==1 && Near(Socket)) return Socket;
                if(Story.Read(EastRing.Done)>0 && Near(Letter)) return Letter;
            }
            for(int i=0;i<Sites.Length;i++) if(SiteRooms[i]==Room && Near(Sites[i])) return Sites[i];
            return null;
        }
        private bool Blocked(Contact c)
        {
            if(c.Key=="Xiaozhou") foreach(var enemy in _currentView.Enemies)
                if(enemy.Alive && (enemy.Id=="dojo-drone" || enemy.Id=="outrider")) return true;
            return (c.Key=="Tube" || c.Key=="Elder") && Story.Read("item.ITM-005")==0;
        }
        private string Options(Contact c)
        {
            if(Blocked(c) || Story.Read("met."+c.Key)>0 || (c.Key=="Xiaozhou" && Story.Read("item.ITM-007")==0)) return "";
            return c.Options;
        }
        private bool TalkPressed()=>KeyDown(Key.Enter)||Gamepad.current?.leftStickButton.wasPressedThisFrame==true;
        private bool UpdateConversation()
        {
            if(!Campaign || _currentView.Mode!=GameMode.Playing) return false;
            if(_talk==null)
            {
                if(!TalkPressed() || (_talk=NearbyContact())==null) return false;
                _choice=0; FlushInputs(); _audio.SetStoryMix(.45f); return true;
            }
            string options=Options(_talk);
            if(options!="" && PageStep()!=0) _choice=1-_choice;
            bool cancel=CancelUI();
            if(!cancel && !TalkPressed() && !ConfirmUI()) return true;
            var target=_talk;
            _talk=null; FlushInputs(); _audio.SetStoryMix(1);
            if(cancel || Blocked(target)) return true;
            if(target==Socket) { if(_choice==0) BeginTwist(); }
            else if(target.Key!="Pipe" && !(target.Key=="Tube" && _choice==1) && EastRing.Act(Story,target.Key,_choice+1))
            {
                SaveChapter(); _notice="行程已更新 · Tab 查看"; _noticeUntil=_currentView.Tick+190;
            }
            return true;
        }
        private void DrawConversation()
        {
            float w=Mathf.Min(Screen.width-16,720),x=(Screen.width-w)/2,y=Screen.height-218;
            bool paper=_talk==Letter;
            GUI.DrawTexture(new Rect(x,y,w,208),Art02.Tex(paper?"M1_Letter":"M1_Archive"));
            var style=new GUIStyle(_labelStyle){wordWrap=true,fontSize=17,alignment=TextAnchor.MiddleCenter};
            style.normal.textColor=paper?Color.black:Color.white;
            string line=_talk.Line;
            if(Blocked(_talk)) line=_talk.Key=="Xiaozhou"?"先拆掉干扰机，击退游猎者！":"没有可投递的草引。";
            else if(_talk.Key=="Xiaozhou" && Story.Read("item.ITM-007")==0) line="陆小舟：谢谢你！我能走了。要是有工牌，我替你捎过去。";
            if(Story.Read("met."+_talk.Key)>0 && _talk.Options!="") line="已记录本次选择。可在行程日志中查看。";
            GUI.Label(new Rect(x+40,y+24,w-80,104),line,style);
            string opt=Options(_talk);
            GUI.Label(new Rect(x+25,y+129,w-50,50),opt==""?"Enter / A  收起":"← →    "+(_choice==0?"◆ ":"◇ ")+opt.Replace("|",_choice==0?"     ◇ ":"     ◆ ")+"    Enter / A",style);
        }

        private float _transit;
        private bool _landed;
        private void Ride()
        {
            _transit+=Mathf.Min(.1f,Time.unscaledDeltaTime);
            float t=Mathf.SmoothStep(0,1,_transit/1.25f);
            _presenter.RideDevice(_chapter.Index,t);
            if(_transit<1.25f && !ConfirmUI()) return;
            _transit=0; _landed=true;
            FlushInputs();
        }
        private void DrawRide()
        {
            int z=_chapter.Index;
            float t=Mathf.SmoothStep(0,1,_transit/1.25f);
            float x=(_currentView.Player.X+_currentView.Player.W*.5f)/32, y=_currentView.Level.Goal.Ty+1;
            switch(z)
            {
                case 0: x+=3*t; y+=3*t-1; break;
                case 1: y+=6*t*t; break;
                case 2: y-=8*t; break;
                case 3: x+=3*t; y-=3*Mathf.Sin(t*Mathf.PI); break;
            }
            Stamp(Devices[z],x,y,3,3);
            GUI.Label(new Rect(0,Screen.height-88,Screen.width,44),PassageRoutes[z],_subtitleStyle);
        }
        private void TrackGrid()
        {
            if(!Campaign || _chapter.Index>=4) return;
            int next=0;
            if(Room=="aqueduct" || Room=="sync" || Room=="canal" || Room=="pendulums" || Room=="mirror" || Room=="stage-5")
            {
                bool open=_currentView.Gates.Count>0;
                foreach(var gate in _currentView.Gates) open &= gate.Open;
                if(open) next=_chapter.Extension>0?2:1;
            }
            if(Room=="forge" || Room=="knight")
                foreach(var e in _currentView.Enemies)
                    if(!e.Alive && (e.Id=="relay" || e.Id=="knight")) next=Room=="forge"?1:2;
            string key=EastRing.Grid(_chapter.Index);
            if(next>Story.Read(key)) { Story.Set(key,next); SaveChapter(); }
        }
        private void SyncRing()
        {
            if(!Campaign) return;
            var world=_engine.GetWorld();
            bool changed=false;
            if(Room=="knight" && world.Enemies.Count>0)
            {
                var e=world.Enemies[0];
                if(Story.Read(EastRing.Knight)>0){e.Alive=false;e.Hp=0;}
                else if(!e.Alive) changed=Story.Set(EastRing.Knight,1);
            }
            if(Room=="stage-4" && world.Boss!=null)
            {
                var boss=world.Boss;
                if(Story.Read(EastRing.Boss)>0){boss.Alive=false;boss.Hp=0;boss.Active=false;}
                else if(!boss.Alive){changed=Story.Set(EastRing.Boss,1); _bossAt=Time.unscaledTime;}
                world.AwaitCalibration=Story.Read(EastRing.Done)==0;
            }
            if(changed) SaveChapter();
        }
        private void RingStrike()
        {
            bool swing=_currentView.Player.SlashTimer>0;
            bool hit=swing && !_swing;
            _swing=swing;
            if(!Campaign || !hit) return;
            var target=NearbyContact();
            if(target==Socket) BeginTwist();
            if(target?.Key=="Pipe" && EastRing.Act(Story,"Pipe"))
            {
                SaveChapter();
                _notice=Story.Read(EastRing.Knight)==2?"供铜中断 · 十二盏灯熄灭":"再斩一刀将切断十二人的供铜！";
                _noticeUntil=_currentView.Tick+300;
            }
        }
        private void BeginTwist()
        {
            if(_scene.Playing || Story.Read(EastRing.Boss)!=1) return;
            _cut=true;
            StartCues(Twist);
        }
        private static readonly Cue[] Twist={
            new Cue(0,"主轴咬合",PlayerAnimState.Idle,0,.8f),
            new Cue(3,"东渠   ·   档案馆   ·   铸造厂   ·   星轨",PlayerAnimState.Idle,1,.9f),
            new Cue(7,"顾明：谢谢你，林迟。东环现在归我接管。",PlayerAnimState.Idle,2,.32f),
            new Cue(10,"清欠倒抽启动   /   东渠北岸十七户失联",PlayerAnimState.Idle,1,.6f),
            new Cue(13,"校准齿 C-07   ·   这道斜凿痕……师父？",PlayerAnimState.Idle,0,.45f),
            new Cue(16,"东侧逃生井开启   /   收到高坡来信",PlayerAnimState.Idle,1,.25f),
            new Cue(18,"",PlayerAnimState.Idle,0,1)
        };
        private void Stamp(string id,float x,float y,float width,float height)
        {
            var camera=_cameraRig.TargetCamera;
            float scale=Screen.height/(2*camera.orthographicSize);
            var pos=camera.WorldToScreenPoint(new Vector3(x,_currentView.Level.Height-y,0));
            GUI.DrawTexture(new Rect(pos.x-width*scale/2,Screen.height-pos.y-height*scale,width*scale,height*scale),Art02.Tex("M1_"+id),ScaleMode.ScaleToFit);
        }
        private void DrawRing()
        {
            if(!Campaign || _currentView.Mode!=GameMode.Playing) return;
            for(int i=0;i<Sites.Length;i++) if(SiteRooms[i]==Room)
            {
                var c=Sites[i];
                if(c.Key!="Pipe")
                {
                    float size=c.Key=="Asui"?1.45f:c.Key=="Kettle"?1.25f:1.6f;
                    Stamp(c.Key,c.X,c.Y,c.Key=="Asui"?2.1f:size,size);
                }
            }
            if(Room=="canal" && Story.Read("choice.QST-101")!=1)
            {
                float depth=Story.Read("choice.QST-101")==2?1:2;
                var cam=_cameraRig.TargetCamera;
                var at=cam.WorldToScreenPoint(new Vector3(15,2+depth,0));
                float scale=Screen.height/(2*cam.orthographicSize);
                var old=GUI.color;
                GUI.color=new Color(.18f,.52f,.72f,.34f);
                GUI.DrawTexture(new Rect(at.x,Screen.height-at.y,15*scale,depth*scale),Texture2D.whiteTexture);
                GUI.color=old;
            }
            if(Room=="knight")
            {
                bool broken=Story.Read(EastRing.Knight)==2;
                Stamp(broken?"PipeOff":"RedPipe",38,13,3,1.5f);
                if(!broken) for(int i=0;i<12;i++) Stamp("Lamp",25+i*.5f,9,.45f,.45f);
            }
            if(Room=="stage-4" && Story.Read(EastRing.Boss)>0)
            {
                if (EnemyAtlas.Has("Archon"))
                {
                    float scale = Screen.height / (2 * _cameraRig.TargetCamera.orthographicSize);
                    var pos = _cameraRig.TargetCamera.WorldToScreenPoint(new Vector3(18, _currentView.Level.Height - 14, 0));
                    var frame = EnemyAtlas.ArchonFrame(132 + Mathf.Clamp((int)((Time.unscaledTime-_bossAt)*12),0,11));
                    var texture = frame.texture;
                    var uv = frame.rect;
                    GUI.DrawTextureWithTexCoords(new Rect(pos.x-1.5f*scale,Screen.height-pos.y-3*scale,3*scale,3*scale),
                        texture,new Rect(uv.x/texture.width,uv.y/texture.height,uv.width/texture.width,uv.height/texture.height));
                }
                else Stamp("Archon"+Mathf.Clamp((int)((Time.unscaledTime-_bossAt)*8),0,3),18,14,3,3);
                Stamp(Story.Read(EastRing.Done)>0?"PipeOn":"Socket",20,14,1.5f,1.5f);
                if(Story.Read(EastRing.Done)>0) Stamp("Tube",34,14,2,2);
                else GUI.Label(new Rect(20,185,600,30),"旧锁已解除 · 到大厅中央按 Enter 或挥刀校准",_headerStyle);
            }
            if(_module && _chapter.Extension==2 && _chapter.Index<4)
                Stamp(Devices[_chapter.Index],_currentView.Level.Goal.Tx,_currentView.Level.Goal.Ty+1,3,3);
            if(Room=="roofs")
            {
                Stamp("Xiaozhou",31,6,1.5f,1.5f);
                if(Mathf.Abs(_currentView.Player.X/32-31)<5)
                    GUI.Label(new Rect(20,186,520,32),"陆小舟  ·  看见穹顶了吗？顺滑索下去就是档案馆。",_headerStyle);
            }
            if(Room=="vestry")
            {
                Stamp("Gate",84,12,3,3);
                for(int i=0;i<4;i++) Stamp(Story.Read(EastRing.Grid(i))==2?"PipeOn":"PipeOff",79+i*2,7,2,1);
            }
            var near=NearbyContact();
            if(near!=null) GUI.Label(new Rect(20,153,520,30),"Enter / L3   ·   "+(near==Socket?"校准主轴":"调查 / 交谈"),_headerStyle);
            if(Room=="prologue-home") GUI.Label(new Rect(20,115,600,28),"东渠阁楼   ·   99℃     调查药锅与病榻，向右出门",_headerStyle);
            else
            {
                var barColor=GUI.color;
                GUI.color=new Color(.05f,.07f,.11f,.78f);
                GUI.DrawTexture(new Rect(Screen.width-196,140,184,30),Texture2D.whiteTexture);
                GUI.color=barColor;
                for(int i=0;i<4;i++)
                    GUI.DrawTexture(new Rect(Screen.width-188+i*42,145,42,20),Art02.Tex(Story.Read(EastRing.Grid(i))==2?"M1_PipeOn":"M1_PipeOff"));
            }
        }
    }
}
