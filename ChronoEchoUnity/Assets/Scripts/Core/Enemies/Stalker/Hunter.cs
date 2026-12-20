using System;

namespace ChronoEcho.Core
{
    public enum HunterMove { None, Pursue, Retreat, Claw, DoubleClaw, Thrust, Rising, Pounce }

    public sealed partial class EnemyEntity
    {
        public HunterMove Move { get; private set; }
        private bool IsHunter => Kind==EnemyKind.Stalker && !Hammer && !Drone && !Dummy;
        private int _beat;
        private bool _followUp;

        private int Windup => Move switch
        {
            HunterMove.Claw => 34,
            HunterMove.DoubleClaw => _followUp ? 32 : 46,
            HunterMove.Rising => 38,
            HunterMove.Pounce => 58,
            _ => StalkerTelegraphTicks
        };

        private bool Walkable(LevelData level,int dir)
        {
            int tx=(int)((X+W*.5f+dir*(W*.5f+5))/32);
            int ty=(int)((Y+H-3)/32);
            return HasFloorAhead(level,dir) && Physics2D.GetTile(level,tx,ty)!=TileType.Solid;
        }

        private void UpdateStalker(EnemyUpdateContext ctx)
        {
            float cx=X+W/2, cy=Y+H/2;
            float dx=ctx.PlayerRect.X+ctx.PlayerRect.W/2-cx;
            float dy=ctx.PlayerRect.Y+ctx.PlayerRect.H/2-cy;
            float range=Math.Abs(dx);
            if(State==EnemyState.Telegraph)
            {
                // Commit to a lane before the tell. A player crossing behind stays safe.
                Vx=0;
                ApplyGroundPhysics(ctx);
                Telegraph=Math.Min(1f,++_stateTicks/(float)Windup);
                if(_stateTicks<Windup) return;
                State=EnemyState.Lunge;
                _stateTicks=0;
                if(Move==HunterMove.Rising) Vy=-386;
                if(Move==HunterMove.Pounce) Vy=-325;
                return;
            }
            Telegraph=0;
            if(State==EnemyState.Lunge)
            {
                _stateTicks++;
                bool leap=Move==HunterMove.Rising || Move==HunterMove.Pounce;
                Vx=Facing*(Move switch
                {
                    HunterMove.Thrust => StalkerLungeSpeed,
                    HunterMove.Rising => 68f,
                    HunterMove.Pounce => 182f,
                    _ => 225f
                });
                bool wall=ApplyGroundPhysics(ctx);
                int duration=Move==HunterMove.Thrust?StalkerLungeTicks:leap?94:17;
                if(!wall && _stateTicks<duration && (leap?!_grounded:(!_grounded || Walkable(ctx.Level,Facing)))) return;
                Vx=0; _stateTicks=0;
                if(!wall && Move==HunterMove.DoubleClaw && !_followUp && dx*Facing>0 && range<64 && ctx.PlayerAlive)
                {
                    _followUp=true;
                    State=EnemyState.Telegraph;
                    return;
                }
                State=EnemyState.Recover;
                return;
            }
            if(State==EnemyState.Recover)
            {
                // Leave a guaranteed punish window before an optional short disengage.
                _stateTicks++;
                bool retreat=_stateTicks>36 && range<62 && _grounded && Walkable(ctx.Level,-Facing);
                Move=retreat?HunterMove.Retreat:HunterMove.None;
                Vx=retreat?-Facing*112:0;
                ApplyGroundPhysics(ctx);
                if(_stateTicks>=StalkerRecoverTicks)
                {
                    State=EnemyState.Idle; _cooldownTicks=18; _stateTicks=0;
                }
                return;
            }

            if(_cooldownTicks>0) _cooldownTicks--;
            bool sees=ctx.PlayerAlive && range<=StalkerDetectX && Math.Abs(dy)<=StalkerDetectY &&
                !Physics2D.RaycastWorld(ctx.Level,ctx.ExtraSolids,cx,cy,cx+dx,cy+dy).Hit;
            Move=HunterMove.None;
            if(!sees)
            {
                State=EnemyState.Patrol;
                if((cx-HomeX)*Facing>=PatrolRangePx || (_grounded && !Walkable(ctx.Level,Facing))) Facing=-Facing;
                Vx=_grounded && Walkable(ctx.Level,Facing)?Facing*44:0;
                if(ApplyGroundPhysics(ctx)) Facing=-Facing;
                return;
            }

            State=EnemyState.Alert;
            Facing=dx>=0?1:-1;
            bool above=dy < -30;
            if(!_grounded || _cooldownTicks>0 || range>136 || dy>36 || (above && range>62))
            {
                Move=HunterMove.Pursue;
                Vx=(!_grounded || Walkable(ctx.Level,Facing)) && range>26?Facing*(104+6*_tier):0;
                ApplyGroundPhysics(ctx);
                return;
            }
            _followUp=false;
            if(above) Move=HunterMove.Rising;
            else if(range<48) Move=_beat%2==0?HunterMove.Claw:HunterMove.DoubleClaw;
            else Move=range>=86 && _beat%3==1 && SafeLanding(ctx.Level,cx+Facing*110,Y+H)
                    ?HunterMove.Pounce:HunterMove.Thrust;
            _beat++;
            State=EnemyState.Telegraph;
            _stateTicks=0; Vx=0;
            ApplyGroundPhysics(ctx);
        }

        private static bool SafeLanding(LevelData level,float center,float feet)
        {
            int row=(int)(feet/32);
            for(int x=(int)((center-11)/32);x<=(int)((center+11)/32);x++)
            {
                if(!IsSupportTile(Physics2D.GetTile(level,x,row)) ||
                    Physics2D.GetTile(level,x,row-1)!=TileType.Empty) return false;
            }
            return true;
        }
    }
}
