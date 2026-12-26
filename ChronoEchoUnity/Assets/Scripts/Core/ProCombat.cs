using System;
using System.Collections.Generic;

namespace ChronoEcho.Core
{
    public sealed partial class GameWorld
    {
        public bool Pro;
        private int CombatDepth => !Pro ? -1 : Level.Id switch
        {
            OldCity.Tower => 1, OldCity.Pool => 2, OldCity.Shaft => 3,
            _ => Math.Max(0,Array.IndexOf(RingAtlas.Order,Level.Id))
        };
        public int PulseSerial, PulseAge, PulseHits;
        public int CastRequest, CastId, CastLeft;
        public readonly int[] SkillWait=new int[4];
        public float CastX,CastY;
        public int CastFacing;
        private static readonly int[] Recovery={75,210,150,720};
        private static readonly int[] Duration={24,56,34,84};

        public static void Reinforce(LevelData level)
        {
            int count=level.Enemies.Count;
            for(int j=0;j<count;j++)
            {
                var e=level.Enemies[j];
                for(int n=1;n<=3;n++)
                {
                    int best=int.MaxValue,xBest=-1,yBest=-1;
                    int target=e.Tx+(n==1?-5:n==2?5:10);
                    for(int y=2;y<level.Height-1;y++)
                    for(int x=4;x<level.Width-4;x++)
                    {
                        int i=y*level.Width+x, floor=level.Grid[i+level.Width];
                        if((floor!=1 && floor!=3)|| level.Grid[i]!=0 || level.Grid[i-level.Width]!=0 ||
                           Math.Abs(x-level.Spawn.Tx)<6 || level.Gates.Exists(g=>g.Tx==x) ||
                           level.Enemies.Exists(a=>Math.Abs(x-a.Tx)<2 && Math.Abs(y-a.Ty)<3)) continue;
                        int cost=Math.Abs(x-target)+Math.Abs(y-e.Ty)*3;
                        if(cost<best){best=cost;xBest=x;yBest=y;}
                    }
                    if(xBest<0) continue;
                    level.Enemies.Add(new EnemyDef{Id="pro-"+e.Id+"-"+n,Tx=xBest,Ty=yBest,
                        Kind=n==1?EnemyKind.Shield:n==2?EnemyKind.Turret:EnemyKind.Stalker,
                        PatrolRange=2,Facing=xBest<e.Tx?1:-1});
                }
            }
        }

        public void ReadyPro(bool refill=true)
        {
            CastRequest=CastId=CastLeft=0;
            Array.Clear(SkillWait,0,4);
            if(!Pro) return;
            if(Player.MaxHp==3)
            {
                if(refill && Player.Hp==3) Player.Hp=9;
                Player.MaxHp=9;
            }
        }

        private void ProStep(ref InputFrame input,List<GameEvent> events)
        {
            if(Player.MaxHp==3) ReadyPro();
            for(int i=0;i<4;i++) if(SkillWait[i]>0) SkillWait[i]--;
            if(Player.SlashCooldownTicks>0) Player.SlashCooldownTicks--;
            if(Player.DashCooldownTicks>0) Player.DashCooldownTicks--;
            int k=CastRequest-1;
            CastRequest=0;
            if(k>=0 && k<4 && SkillWait[k]==0 && Player.Alive)
            {
                PulseSerial++; PulseHits=0; CastId=k+1; CastLeft=Duration[k]; SkillWait[k]=Recovery[k];
                CastX=Player.X+Player.W/2; CastY=Player.Y+Player.H/2;
                CastFacing=input.MoveX!=0?Math.Sign(input.MoveX):Player.Facing;
                Player.InvulnTicks=Math.Max(Player.InvulnTicks,CastLeft);
                if(k==0)
                {
                    Player.DashReady=true;Player.DashCooldownTicks=0;
                    input.MoveX=CastFacing; input.MoveY=0;input.DashPressed=true;
                }
                if(k==2){Player.Grounded=false;Player.Vy=-700;Player.DashReady=true;}
                if(k==3) FreezeTicks=Math.Max(FreezeTicks,84);
            }
            if(CastLeft<=0) return;
            int t=PulseAge=Duration[CastId-1]-CastLeft--;
            if(CastId==2 && t%12!=0 || CastId==4 && t!=40 || CastId==3 && t!=0 && t!=18 || CastId==1 && t!=0) return;
            PulseHits++;
            float cx=CastX+(CastId==1?CastFacing*125:0), cy=CastY-(CastId==3?64:0);
            bool InRange(float x,float y)
            {
                float dx=x-cx,dy=y-cy;
                float r=CastId==2?216:CastId==3?142:420;
                return CastId==1 ? Math.Abs(dx)<154 && Math.Abs(dy)<59 : dx*dx+dy*dy<r*r;
            }
            int power=CastId==4?10:CastId==2?2:4;
            foreach(var e in Enemies)
            {
                if(!e.Alive || !InRange(e.X+e.W/2,e.Y+e.H/2)) continue;
                e.Damage(power,events,CastX,true);
                events.Add(new GameEvent{Type=GameEventType.Cross,X=e.X+e.W/2,Y=e.Y+e.H/2});
            }
            if(Boss!=null && Boss.Alive && InRange(Boss.X+Boss.W/2,Boss.Y+Boss.H/2))
                Boss.Damage(power,CastX,true,events);
            foreach(var b in Bullets.GetActiveItems())
                if(b.Active && b.Owner==BulletOwner.Enemy && InRange(b.X,b.Y))
                {
                    b.Owner=BulletOwner.Player; b.Parried=true; b.Vx=-b.Vx; b.Vy=-b.Vy;
                }
        }
    }
}
