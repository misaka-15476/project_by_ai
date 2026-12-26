using ChronoEcho.Core;
using UnityEngine;
using System.Collections.Generic;
namespace ChronoEcho.Presentation
{
    public sealed partial class WorldPresenter
    {
        private readonly Sprite[,] poses=new Sprite[7,8], effects=new Sprite[7,8];
        private readonly AudioClip[] sounds=new AudioClip[7];
        private SpriteRenderer pulse,warning;
        private AudioSource skill,round,alert;
        private int serial=-1,lastShot=-1,lastAlarm=-100,lastFire=-100,lastTick=-1;
        private string lastZone;
        private bool warned,wasPaused;
        private readonly float[] audioProbe=new float[256];
        public float PulsePeak {get;private set;}
        private float gain;
        public bool measurePulse;
        public int PulseFrame {get;private set;}
        public int PulseSounds {get;private set;}
        public void LoadPulse()
        {
            if(pulse!=null) return;
            Sprite Fetch(string name)
            {
                var tex=Resources.Load<Texture2D>("Pulse/"+name);
                if(tex==null) throw new System.Exception("Missing pulse "+name);
                return Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),Vector2.one*.5f,32,0,SpriteMeshType.FullRect);
            }
            for(int i=1;i<=6;i++)
            {
                sounds[i]=Resources.Load<AudioClip>("Pulse/S"+i);
                if(sounds[i]==null) throw new System.Exception("Missing sound "+i);
                for(int f=0;f<8;f++)
                {
                    poses[i,f]=Fetch("A"+i+"_"+f);
                    effects[i,f]=Fetch("V"+i+"_"+f);
                }
            }
            pulse=CreateSpriteObject("Pulse",_vfxRoot,"VFX",16,effects[1,0]);
            warning=CreateSpriteObject("Threat",_vfxRoot,"VFX",14,effects[6,0]);
            pulse.enabled=warning.enabled=false;
            AudioSource Channel()
            {
                var a=gameObject.AddComponent<AudioSource>();
                a.playOnAwake=false;a.spatialBlend=0;return a;
            }
            skill=Channel();round=Channel();alert=Channel();
            Debug.Log("Pulse loaded 96 frames 6 sounds");
        }
        public void ClearPulse()
        {
            if(pulse==null)return;
            pulse.enabled=warning.enabled=false;
            skill.Stop();round.Stop();alert.Stop();wasPaused=false;
            lastShot=-1;lastAlarm=lastFire=-100;warned=false;lastTick=-1;serial=-1;
        }
        private void Sound(AudioSource a,int k,float offset,float pitch,float loud)
        {
            a.Stop();a.clip=sounds[k];a.pitch=pitch;
            a.volume=gain*loud;
            a.timeSamples=Mathf.RoundToInt(a.clip.frequency*offset);
            a.Play();
            if(k<5){PulseSounds++;PulsePeak=0;}
        }
        public void ShowPulse(GameWorld w,WorldView view,float volume)
        {
            if(!w.Pro || !view.Player.Alive){ClearPulse();return;}
            if(pulse==null)LoadPulse();
            if(lastZone!=w.Level.Id || view.Tick<lastTick) ClearPulse();
            lastZone=w.Level.Id;lastTick=view.Tick;
            gain=volume;
            if((view.Mode==GameMode.Paused)!=wasPaused)
            {
                wasPaused=!wasPaused;
                if(wasPaused){skill.Pause();round.Pause();alert.Pause();}
                else{skill.UnPause();round.UnPause();alert.UnPause();}
            }
            if(skill.isPlaying && measurePulse)
            {
                skill.GetOutputData(audioProbe,0);
                foreach(float sample in audioProbe) PulsePeak=Mathf.Max(PulsePeak,Mathf.Abs(sample));
            }
            skill.mute=round.mute=alert.mute=volume<=0;
            var p=view.Player;
            float h=view.Level.Height*32;
            float danger=0,wx=0,wy=0;
            foreach(var e in view.Enemies)
                if(e.Alive && e.Telegraph>danger && !e.Stunned && Mathf.Abs(e.X-p.X)<435)
                {danger=e.Telegraph;wx=e.X+e.W/2;wy=e.Y+e.H/2;}
            var boss=view.Boss;
            if(boss!=null && boss.Alive && boss.Telegraph>danger)
            {danger=boss.Telegraph;wx=boss.X+boss.W/2;wy=boss.Y+boss.H/2;}
            warning.enabled=danger>0;
            if(warning.enabled)
            {
                warning.sprite=effects[6,Mathf.Clamp((int)(danger*8),0,7)];
                warning.transform.position=WorldToUnity(wx,wy,h);
                Fit(warning,2.8f,2.8f);
                if(!warned && view.Tick-lastAlarm>54){ Sound(alert,6,0,1,.32f);lastAlarm=view.Tick; }
            }
            warned=warning.enabled;
            foreach(var b in view.Bullets)
                if(b.Owner==BulletOwner.Enemy && b.Active && b.Id>lastShot)
                {
                    lastShot=b.Id;
                    if(view.Tick-lastFire>18 && Mathf.Abs(b.X-p.X)<540)
                    {Sound(round,5,0,1,.39f);lastFire=view.Tick;}
                }
            pulse.enabled=w.CastLeft>0;
            int id=w.CastId;
            if(!pulse.enabled)
            {
                if(skill.isPlaying && w.CastId==0) skill.Stop();
                if(p.Dashing)
                    Pose(6,Mathf.Clamp((18-w.Player.DashTicks)*8/18,0,7),p.Facing,p.Grounded);
                else if(p.CounterTicks>22 && p.SlashTimer<=0)
                    Pose(5,Mathf.Clamp((54-p.CounterTicks)/4,0,7),p.Facing,p.Grounded);
                return;
            }
            int t=w.PulseAge;
            if(serial!=w.PulseSerial)
            {
                serial=w.PulseSerial;
                // Source transients: 91ms, 280..670ms, 210/280ms, 551ms.
                Sound(skill,id,id==1?.088f:id==2?.277f:id==3?.207f:.216f,id==3?.5f:1,.83f);
            }
            int frame=id==1?Mathf.Min(7,3+t/5):
                      id==2?Mathf.Min(7,2+t/12):
                      id==3?(t<18?2+t/6:5+(t-18)/6):Mathf.Min(7,t/10);
            PulseFrame=frame;
            Pose(id,frame,w.CastFacing,p.Grounded);
            float x=w.CastX+(id==1?w.CastFacing*125:0),y=w.CastY-(id==3?64:0);
            pulse.transform.position=WorldToUnity(x,y,h);
            pulse.sprite=effects[id,frame];
            pulse.color=new Color(1,1,1,id==1?.92f:id==4?.44f:.63f);
            float width=id==1?10.5f:id==2?16:id==3?11:30;
            Fit(pulse,width*w.CastFacing*(id==3?-1:1),id==1?4.8f:width*.955f);
        }
        private void Pose(int id,int f,int face,bool grounded)
        {
            _playerRenderer.sprite=poses[id,f];
            _playerRenderer.color=Color.white;
            // Unified 1:1 scale with Hero_Master (256x256 @ 180 PPU -> 1.422 tiles, helmet ~0.27 tiles)
            // Pulse A1..A6 are 396x378 (aspect 1.0476, sole at 0.448 below center -> 0.591 tiles @ height 1.32)
            Fit(_playerRenderer,face*1.38f,1.32f);
            _playerRenderer.transform.position+=Vector3.up*(grounded?-0.045f:0.04f);
            _playerScarfLine.gameObject.SetActive(false);
        }
    }
}
