using System;
using System.Collections.Generic;

namespace ChronoEcho.Core
{
    public enum HunterMove { None, Pursue, Retreat, Claw, DoubleClaw, Thrust, Rising, Pounce }

    public sealed partial class EnemyEntity
    {
        public HunterMove Move { get; private set; }
        private bool IsHunter => Kind==EnemyKind.Stalker && !Hammer && !Drone && !Dummy;
        private int _beat;
        private bool _followUp;

        private const int HunterInvestigateMaxTicks = 150;
        private const int HunterWallJumpCooldownTicks = 90;
        private const int HunterPlatformChangeCooldownTicks = 60;
        private const int HunterGuaranteedPunishTicks = 36;
        private const int HunterWhiffSlideMaxTicks = 6;
        private const float HunterWhiffSlideDecay = 0.68f;

        // R2 physics-based Rising launch & landing constants (matched to EnemyEntity Gravity=1050, FixedDtF=1/120).
        private const float HunterRiseBaseVy = 386f;
        private const float HunterRiseMaxVy = 492f;
        private const float HunterRiseVx = 68f;
        private const float HunterRiseClearMarginPx = 12f;
        private const float HunterRiseBaseHeightPx = 65f;
        private const float HunterRiseMaxHeightPx = 104f;
        private const float HunterRiseMinDiffPx = 30f;
        private const float HunterRiseMaxHorizontalPx = 76f;
        private const float HunterRiseAltDirMaxDxPx = 40f;
        private const float HunterRiseFootHalfWidthPx = 13f;
        private const float HunterRiseRepositionStepPx = 16f;
        private const int HunterRiseRepositionMaxSteps = 8;
        private const int HunterRiseMaxSimTicks = 130;
        private const int HunterRiseMinDurationTicks = 94;
        private const int HunterRiseMaxDurationTicks = 128;
        private const int HunterRiseUnreachableTimeoutTicks = 120;
        private const int HunterGiveUpCooldownTicks = 180;
        private const float HunterGiveUpResetDxPx = 48f;
        private const float HunterGiveUpResetDyPx = 24f;

        private struct HunterRisePlan
        {
            public bool Valid;
            public int Dir;
            public float LaunchVy;
            public float LandCx;
            public int FlightTicks;
            public int DurationTicks;
        }

        private bool _hunterHasLastSeen;
        private float _hunterLastSeenX;
        private float _hunterLastSeenY;
        private int _hunterLoseSightTicks;
        private int _hunterWallJumpCooldown;
        private int _hunterLastPlatformRow = -1;
        private bool _hunterWhiffed;
        private bool _hunterLungeContact;
        private float _hunterSlideVx;
        private float _hunterPlannedRiseVy;
        private int _hunterPlannedRiseDuration;
        private int _hunterUnreachableTicks;
        private bool _hunterGiveUpActive;
        private float _hunterGiveUpX;
        private float _hunterGiveUpY;
        private int _hunterGiveUpTicks;

        private int Windup => Move switch
        {
            HunterMove.Claw => 34,
            HunterMove.DoubleClaw => _followUp ? 32 : 46,
            HunterMove.Rising => 38,
            HunterMove.Pounce => 58,
            _ => StalkerTelegraphTicks
        };

        private static int HunterFloorToTile(float px)
        {
            return (int)Math.Floor((double)px / GameConstants.TileSize);
        }

        private int HunterPostRecoverCooldown()
        {
            if (_tier >= 4) return _hunterWhiffed ? 12 : 8;
            if (_tier >= 3) return _hunterWhiffed ? 14 : 10;
            if (_tier >= 2) return 16;
            return 18;
        }

        private void HunterTrackElevation()
        {
            if (!_grounded) return;
            int feetRow = HunterFloorToTile(Y + H + 2f);
            if (_hunterLastPlatformRow >= 0 && feetRow != _hunterLastPlatformRow)
            {
                _hunterWallJumpCooldown = Math.Max(_hunterWallJumpCooldown, HunterPlatformChangeCooldownTicks);
            }
            _hunterLastPlatformRow = feetRow;
        }

        private void HunterClearMemory()
        {
            _hunterHasLastSeen = false;
            _hunterLoseSightTicks = 0;
        }

        private float HunterClampEdgeVx(LevelData level, float vx, out bool clamped)
        {
            clamped = false;
            if (!_grounded || vx == 0f) return vx;
            int dir = vx > 0f ? 1 : -1;
            int feetRow = HunterFloorToTile(Y + H + 2f);
            int bodyRow = HunterFloorToTile(Y + H - 3f);
            float curEdge = dir > 0 ? X + W : X;
            float nextEdge = curEdge + vx * GameConstants.FixedDtF;
            int nextEdgeTx = HunterFloorToTile(nextEdge + dir * 0.5f);
            TileType below = Physics2D.GetTile(level, nextEdgeTx, feetRow);
            TileType body = Physics2D.GetTile(level, nextEdgeTx, bodyRow);
            if (IsSupportTile(below) && body != TileType.Solid && body != TileType.Spike)
            {
                return vx;
            }
            clamped = true;
            float edgeLimit = dir > 0 ? nextEdgeTx * GameConstants.TileSize - 0.5f : (nextEdgeTx + 1) * GameConstants.TileSize + 0.5f;
            float allowedDelta = (edgeLimit - curEdge) * dir;
            if (allowedDelta <= 0f) return 0f;
            return dir * (allowedDelta / GameConstants.FixedDtF);
        }

        private void HunterClearLungeTracking()
        {
            _hunterWhiffed = false;
            _hunterLungeContact = false;
            _hunterSlideVx = 0f;
        }

        private bool Walkable(LevelData level,int dir)
        {
            int tx=HunterFloorToTile(X+W*.5f+dir*(W*.5f+5));
            int ty=HunterFloorToTile(Y+H-3);
            TileType front=Physics2D.GetTile(level,tx,ty);
            return HasFloorAhead(level,dir) && front!=TileType.Solid && front!=TileType.Spike;
        }

        private static bool HunterFindTargetPlatformTop(LevelData level, float targetCx, float targetFeetY, out float platTopY)
        {
            int row = HunterFloorToTile(targetFeetY + 2f);
            int tx = HunterFloorToTile(targetCx);
            float rowTop = row * GameConstants.TileSize;
            if (IsSupportTile(Physics2D.GetTile(level, tx, row)) && Math.Abs(targetFeetY - rowTop) <= 8f)
            {
                platTopY = rowTop;
                return true;
            }
            platTopY = targetFeetY;
            return false;
        }

        private static float HunterComputeRiseVy(float riseHeight)
        {
            if (riseHeight <= HunterRiseBaseHeightPx)
            {
                // Preserve exact original 2-tile Rising velocity (-386 px/s -> ~69.35 px discrete apex).
                return -HunterRiseBaseVy;
            }
            // Exact symplectic Euler inverse for discrete step: v^2/(2g) - v*dt/2 = desiredApex.
            float desiredApex = riseHeight + HunterRiseClearMarginPx;
            float gDt = Gravity * GameConstants.FixedDtF;
            float needed = 0.5f * (gDt + (float)Math.Sqrt((double)gDt * gDt + 8.0 * Gravity * desiredApex));
            return -Math.Min(needed, HunterRiseMaxVy);
        }

        private static int HunterComputeRiseDuration(float launchVy)
        {
            if (Math.Abs(launchVy) <= HunterRiseBaseVy + 0.5f)
            {
                return HunterRiseMinDurationTicks;
            }
            int fullArcTicks = (int)Math.Ceiling(2.0 * Math.Abs(launchVy) / Gravity / GameConstants.FixedDtF) + 8;
            return Math.Max(HunterRiseMinDurationTicks, Math.Min(HunterRiseMaxDurationTicks, fullArcTicks));
        }

        private static bool HunterSafeRiseLanding(LevelData level, float center, float feet)
        {
            int row = HunterFloorToTile(feet + 1f);
            int leftTx = HunterFloorToTile(center - HunterRiseFootHalfWidthPx);
            int rightTx = HunterFloorToTile(center + HunterRiseFootHalfWidthPx);
            for (int x = leftTx; x <= rightTx; x++)
            {
                TileType support = Physics2D.GetTile(level, x, row);
                TileType body = Physics2D.GetTile(level, x, row - 1);
                if (!IsSupportTile(support) || body == TileType.Solid || body == TileType.Spike)
                {
                    return false;
                }
            }
            return true;
        }

        private static bool HunterSimulateRiseArc(
            LevelData level,
            IReadOnlyList<SolidRect> extraSolids,
            float launchCx,
            float feetY,
            int dir,
            float launchVy,
            bool hasPlatform,
            float platTopY,
            out float landCx,
            out int landTick)
        {
            float simCx = launchCx;
            float simFeet = feetY;
            float simVx = dir * HunterRiseVx;
            float simVy = launchVy;
            float halfW = StalkerW * 0.5f;
            bool clearedPlatform = false;
            landCx = launchCx;
            landTick = 0;

            for (int t = 1; t <= HunterRiseMaxSimTicks; t++)
            {
                simVy = Math.Min(MaxFallSpeed, simVy + Gravity * GameConstants.FixedDtF);
                float prevFeet = simFeet;
                float nextCx = simCx + simVx * GameConstants.FixedDtF;
                float nextFeet = simFeet + simVy * GameConstants.FixedDtF;

                // Horizontal wall check (OneWay does not block side or upward leaps).
                if (Physics2D.OverlapsAnySolid(level, extraSolids, nextCx - halfW, simFeet - StalkerH, StalkerW, StalkerH))
                {
                    return false;
                }
                simCx = nextCx;

                // Resolve valid landing BEFORE rejecting downward solid floor overlap.
                if (hasPlatform)
                {
                    if (nextFeet <= platTopY - 2f)
                    {
                        clearedPlatform = true;
                    }
                    if (clearedPlatform && simVy > 0f &&
                        prevFeet <= platTopY + Physics2D.OneWaySnapTolerancePx && nextFeet >= platTopY)
                    {
                        if (HunterSafeRiseLanding(level, simCx, platTopY))
                        {
                            landCx = simCx;
                            landTick = t;
                            return true;
                        }
                        return false;
                    }
                }
                else if (simVy > 0f && nextFeet >= feetY)
                {
                    if (HunterSafeRiseLanding(level, simCx, feetY))
                    {
                        landCx = simCx;
                        landTick = t;
                        return true;
                    }
                    return false;
                }

                // Vertical headroom / ceiling check (OneWay allowed when jumping upward).
                if (Physics2D.OverlapsAnySolid(level, extraSolids, simCx - halfW, nextFeet - StalkerH, StalkerW, StalkerH))
                {
                    return false;
                }
                simFeet = nextFeet;
            }
            return false;
        }

        private static bool HunterTryPlanRising(
            LevelData level,
            IReadOnlyList<SolidRect> extraSolids,
            float launchCx,
            float feetY,
            float targetCx,
            float targetFeetY,
            out HunterRisePlan plan)
        {
            plan = default;
            float rawRise = feetY - targetFeetY;
            if (rawRise <= HunterRiseMinDiffPx)
            {
                return false;
            }

            bool hasPlatform = HunterFindTargetPlatformTop(level, targetCx, targetFeetY, out float platTopY);
            float riseHeight = hasPlatform ? (feetY - platTopY) : rawRise;
            if (riseHeight <= HunterRiseMinDiffPx || riseHeight > HunterRiseMaxHeightPx)
            {
                return false;
            }

            float dx = targetCx - launchCx;
            if (Math.Abs(dx) > HunterRiseMaxHorizontalPx)
            {
                return false;
            }

            float launchVy = HunterComputeRiseVy(riseHeight);
            int preferredDir = dx >= 0f ? 1 : -1;

            if (HunterSimulateRiseArc(level, extraSolids, launchCx, feetY, preferredDir, launchVy, hasPlatform, platTopY,
                out float landCx, out int landTick))
            {
                plan = new HunterRisePlan
                {
                    Valid = true,
                    Dir = preferredDir,
                    LaunchVy = launchVy,
                    LandCx = landCx,
                    FlightTicks = landTick,
                    DurationTicks = HunterComputeRiseDuration(launchVy)
                };
                return true;
            }

            // Near platform edges, allow launching the opposite way if it still lands safely near the target.
            if (Math.Abs(dx) <= HunterRiseAltDirMaxDxPx &&
                HunterSimulateRiseArc(level, extraSolids, launchCx, feetY, -preferredDir, launchVy, hasPlatform, platTopY,
                    out float altLandCx, out int altLandTick))
            {
                plan = new HunterRisePlan
                {
                    Valid = true,
                    Dir = -preferredDir,
                    LaunchVy = launchVy,
                    LandCx = altLandCx,
                    FlightTicks = altLandTick,
                    DurationTicks = HunterComputeRiseDuration(launchVy)
                };
                return true;
            }

            return false;
        }

        private static bool HunterIsFloorReachable(LevelData level, float startCx, float candCx, float feetY)
        {
            int dir = candCx >= startCx ? 1 : -1;
            int feetRow = HunterFloorToTile(feetY + 2f);
            int bodyRow = HunterFloorToTile(feetY - 3f);
            float halfW = StalkerW * 0.5f;

            // Sample along the walkable span so walls, pits, and spikes stop lateral search.
            float step = 8f;
            float dist = Math.Abs(candCx - startCx);
            for (float d = step; d <= dist + 0.01f; d += step)
            {
                float probeCx = startCx + dir * Math.Min(d, dist);
                float edgeX = probeCx + dir * (halfW + 1f);
                int tx = HunterFloorToTile(edgeX);
                int bodyTx = HunterFloorToTile(probeCx + dir * halfW);
                TileType below = Physics2D.GetTile(level, tx, feetRow);
                TileType body = Physics2D.GetTile(level, bodyTx, bodyRow);
                if (!IsSupportTile(below) || body == TileType.Solid || body == TileType.Spike)
                {
                    return false;
                }
            }
            return HunterSafeRiseLanding(level, candCx, feetY);
        }

        private static bool HunterTryFindRiseReposition(
            LevelData level,
            IReadOnlyList<SolidRect> extraSolids,
            float startCx,
            float feetY,
            float targetCx,
            float targetFeetY,
            out int moveDir)
        {
            moveDir = 0;
            float riseHeight = feetY - targetFeetY;
            if (HunterFindTargetPlatformTop(level, targetCx, targetFeetY, out float platTopY))
            {
                riseHeight = feetY - platTopY;
            }
            if (riseHeight <= HunterRiseMinDiffPx || riseHeight > HunterRiseMaxHeightPx)
            {
                return false;
            }

            float bestScore = float.MaxValue;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int step = 1; step <= HunterRiseRepositionMaxSteps; step++)
                {
                    float candCx = startCx + side * step * HunterRiseRepositionStepPx;
                    if (!HunterIsFloorReachable(level, startCx, candCx, feetY))
                    {
                        break;
                    }
                    if (HunterTryPlanRising(level, extraSolids, candCx, feetY, targetCx, targetFeetY, out HunterRisePlan plan))
                    {
                        float score = Math.Abs(candCx - startCx) + Math.Abs(plan.LandCx - targetCx) * 0.25f;
                        if (score < bestScore)
                        {
                            bestScore = score;
                            moveDir = side;
                        }
                        break;
                    }
                }
            }
            return moveDir != 0;
        }

        private void HunterClearGiveUp()
        {
            _hunterGiveUpActive = false;
            _hunterGiveUpTicks = 0;
            _hunterUnreachableTicks = 0;
        }

        private void HunterEnterPatrol(EnemyUpdateContext ctx, float cx)
        {
            State = EnemyState.Patrol;
            Move = HunterMove.None;
            if ((cx - HomeX) * Facing >= PatrolRangePx || (_grounded && !Walkable(ctx.Level, Facing)))
            {
                Facing = -Facing;
            }
            Vx = _grounded && Walkable(ctx.Level, Facing) ? Facing * 44 : 0;
            if (ApplyGroundPhysics(ctx)) Facing = -Facing;
            HunterTrackElevation();
        }

        private static bool HunterSafePounce(LevelData level, float startCx, int dir, float feet)
        {
            float targetCx = startCx + dir * 112f;
            if (!SafeLanding(level, targetCx, feet)) return false;

            int row = HunterFloorToTile(feet + 1f);
            int headRow = row - 2;
            int startTx = HunterFloorToTile(startCx);
            int endTx = HunterFloorToTile(targetCx);
            int minTx = Math.Min(startTx, endTx);
            int maxTx = Math.Max(startTx, endTx);

            if (Physics2D.GetTile(level, startTx, headRow) == TileType.Solid) return false;

            int step = dir >= 0 ? 1 : -1;
            for (int tx = startTx + step; tx >= minTx && tx <= maxTx; tx += step)
            {
                TileType bodyTile = Physics2D.GetTile(level, tx, row - 1);
                if (bodyTile == TileType.Solid || bodyTile == TileType.Spike) return false;
            }

            int midTx = HunterFloorToTile(startCx + dir * 56f);
            if (Physics2D.GetTile(level, midTx, headRow) == TileType.Solid) return false;

            return true;
        }

        private int _hunterDropTicks;

        private void UpdateStalker(EnemyUpdateContext ctx)
        {
            if (_hunterDropTicks > 0)
            {
                _hunterDropTicks--;
                ApplyGroundPhysics(ctx,true);
                return;
            }
            if(_hunterWallJumpCooldown>0) _hunterWallJumpCooldown--;
            float cx=X+W/2, cy=Y+H/2;
            float dx=ctx.PlayerRect.X+ctx.PlayerRect.W/2-cx;
            float dy=ctx.PlayerRect.Y+ctx.PlayerRect.H/2-cy;
            float range=Math.Abs(dx);
            if(State==EnemyState.Telegraph)
            {
                // Commit to a lane before the tell. A player crossing behind stays safe.
                Vx=0;
                ApplyGroundPhysics(ctx);
                HunterTrackElevation();
                Telegraph=Math.Min(1f,++_stateTicks/(float)Windup);
                if(_stateTicks<Windup) return;
                State=EnemyState.Lunge;
                _stateTicks=0;
                HunterClearLungeTracking();
                if(Move==HunterMove.Rising)
                {
                    Vy=_hunterPlannedRiseVy<0f?_hunterPlannedRiseVy:-HunterRiseBaseVy;
                    _hunterWallJumpCooldown=HunterWallJumpCooldownTicks;
                }
                if(Move==HunterMove.Pounce) Vy=-325;
                return;
            }
            Telegraph=0;
            if(State==EnemyState.Lunge)
            {
                _stateTicks++;
                bool leap=Move==HunterMove.Rising || Move==HunterMove.Pounce;
                if(ctx.PlayerAlive && Physics2D.RectOverlap(GetRect(),ctx.PlayerRect))
                    _hunterLungeContact=true;
                float desiredVx=Facing*(Move switch
                {
                    HunterMove.Thrust => StalkerLungeSpeed,
                    HunterMove.Rising => 68f,
                    HunterMove.Pounce => 182f,
                    _ => 225f
                });
                bool edgeClamped=false;
                Vx=leap?desiredVx:HunterClampEdgeVx(ctx.Level,desiredVx,out edgeClamped);
                bool wall=ApplyGroundPhysics(ctx);
                HunterTrackElevation();
                if(ctx.PlayerAlive && Physics2D.RectOverlap(GetRect(),ctx.PlayerRect))
                    _hunterLungeContact=true;
                int duration=Move==HunterMove.Thrust?StalkerLungeTicks
                    :Move==HunterMove.Rising?(_hunterPlannedRiseDuration>0?_hunterPlannedRiseDuration:HunterRiseMinDurationTicks)
                    :Move==HunterMove.Pounce?HunterRiseMinDurationTicks
                    :17;
                if(!wall && _stateTicks<duration && (leap?!_grounded:(!_grounded || (!edgeClamped && Walkable(ctx.Level,Facing))))) return;
                Vx=0; _stateTicks=0;
                if(Move==HunterMove.Rising)
                {
                    _hunterWallJumpCooldown=HunterWallJumpCooldownTicks;
                    _hunterPlannedRiseVy=0f;
                    _hunterPlannedRiseDuration=0;
                }
                if(!wall && !edgeClamped && Move==HunterMove.DoubleClaw && !_followUp && dx*Facing>0 && range<64 && ctx.PlayerAlive && Walkable(ctx.Level,Facing))
                {
                    _followUp=true;
                    State=EnemyState.Telegraph;
                    return;
                }
                _hunterWhiffed=!_hunterLungeContact;
                // Apply brief whiff slide only when safely grounded with floor ahead (never slide off ledges).
                if(_hunterWhiffed && !wall && !edgeClamped && !leap && _grounded && Walkable(ctx.Level,Facing))
                    _hunterSlideVx=Facing*(Move==HunterMove.Thrust?180f:110f);
                else
                    _hunterSlideVx=0f;
                State=EnemyState.Recover;
                return;
            }
            if(State==EnemyState.Recover)
            {
                // Leave a guaranteed punish window (>= 30 ticks) before an optional short disengage.
                _stateTicks++;
                bool slidePhase=_hunterWhiffed && _hunterSlideVx!=0f && _stateTicks<=HunterWhiffSlideMaxTicks;
                if(slidePhase)
                {
                    int slideDir=_hunterSlideVx>=0f?1:-1;
                    if(_grounded && Walkable(ctx.Level,slideDir))
                    {
                        bool slideClamped;
                        Vx=HunterClampEdgeVx(ctx.Level,_hunterSlideVx,out slideClamped);
                        if(slideClamped) _hunterSlideVx=0f;
                        else
                        {
                            _hunterSlideVx*=HunterWhiffSlideDecay;
                            if(Math.Abs(_hunterSlideVx)<8f) _hunterSlideVx=0f;
                        }
                    }
                    else
                    {
                        Vx=0f;
                        _hunterSlideVx=0f;
                    }
                    Move=HunterMove.None;
                }
                else
                {
                    _hunterSlideVx=0f;
                    float disengageRange=_tier>=3?72f:62f;
                    bool retreat=_stateTicks>HunterGuaranteedPunishTicks && range<disengageRange && _grounded && Walkable(ctx.Level,-Facing);
                    Move=retreat?HunterMove.Retreat:HunterMove.None;
                    Vx=retreat?-Facing*112f:0f;
                }
                ApplyGroundPhysics(ctx);
                HunterTrackElevation();
                if(_stateTicks>=StalkerRecoverTicks)
                {
                    State=EnemyState.Idle;
                    _cooldownTicks=HunterPostRecoverCooldown();
                    _stateTicks=0;
                    HunterClearLungeTracking();
                }
                return;
            }

            HunterClearLungeTracking();
            _hunterPlannedRiseVy=0f;
            _hunterPlannedRiseDuration=0;
            _followUp=false;
            if(_cooldownTicks>0) _cooldownTicks--;
            float playerCx=cx+dx;
            float playerFeetY=ctx.PlayerRect.Y+ctx.PlayerRect.H;
            float feetY=Y+H;
            bool sees=ctx.PlayerAlive && range<=StalkerDetectX+(_hunterHasLastSeen?64f:0f) && Math.Abs(dy)<=StalkerDetectY &&
                !Physics2D.RaycastWorld(ctx.Level,ctx.ExtraSolids,cx,cy,cx+dx,cy+dy).Hit;
            Move=HunterMove.None;
            if(!ctx.PlayerAlive)
            {
                HunterClearMemory();
                HunterClearGiveUp();
            }
            if(_hunterGiveUpActive && sees)
            {
                bool targetMoved=Math.Abs(playerCx-_hunterGiveUpX)>HunterGiveUpResetDxPx ||
                    Math.Abs(playerFeetY-_hunterGiveUpY)>HunterGiveUpResetDyPx;
                if(targetMoved ||
                    HunterTryPlanRising(ctx.Level,ctx.ExtraSolids,cx,feetY,playerCx,playerFeetY,out _) ||
                    HunterTryFindRiseReposition(ctx.Level,ctx.ExtraSolids,cx,feetY,playerCx,playerFeetY,out _))
                {
                    HunterClearGiveUp();
                }
                else
                {
                    if(_hunterGiveUpTicks>0) _hunterGiveUpTicks--;
                    HunterClearMemory();
                    HunterEnterPatrol(ctx,cx);
                    return;
                }
            }
            if(sees)
            {
                _hunterHasLastSeen=true;
                _hunterLastSeenX=playerCx;
                _hunterLastSeenY=cy+dy;
                _hunterLoseSightTicks=0;
            }
            else if(_hunterHasLastSeen)
            {
                _hunterUnreachableTicks=0;
                _hunterLoseSightTicks++;
                float lastDx=_hunterLastSeenX-cx;
                int lastDir=lastDx>=0?1:-1;
                if(Math.Abs(lastDx)<=18f || _hunterLoseSightTicks>=HunterInvestigateMaxTicks || (_grounded && !Walkable(ctx.Level,lastDir)))
                {
                    HunterClearMemory();
                }
                else
                {
                    State=EnemyState.Alert;
                    Facing=lastDir;
                    Move=HunterMove.Pursue;
                    bool invClamped;
                    Vx=(!_grounded || Walkable(ctx.Level,Facing))?HunterClampEdgeVx(ctx.Level,Facing*(104+6*_tier),out invClamped):0;
                    bool hitWall=ApplyGroundPhysics(ctx);
                    HunterTrackElevation();
                    if(hitWall) HunterClearMemory();
                    return;
                }
            }
            if(!sees)
            {
                _hunterUnreachableTicks=0;
                HunterEnterPatrol(ctx,cx);
                return;
            }

            State=EnemyState.Alert;
            Facing=dx>=0?1:-1;
            // Drop through a one-way ledge only over a clear, shallow landing.
            if (_grounded && range > 80 && Math.Abs(dy) < 48)
            {
                int row = HunterFloorToTile(feetY + 1);
                int left = HunterFloorToTile(X);
                int right = HunterFloorToTile(X + W - 0.01f);
                bool safe = true;
                for (int tx = left; tx <= right; tx++)
                {
                    if (Physics2D.GetTile(ctx.Level,tx,row) != TileType.OneWay ||
                        Physics2D.GetTile(ctx.Level,tx,row+1) != TileType.Empty ||
                        !IsSupportTile(Physics2D.GetTile(ctx.Level,tx,row+2))) safe=false;
                }
                if (safe && !Walkable(ctx.Level,Facing))
                {
                    Move=HunterMove.Pursue;
                    Vx=0;
                    Vy=150;
                    // Clear the one-way collider's six-pixel snap margin.
                    _hunterDropTicks=5;
                    ApplyGroundPhysics(ctx,true);
                    return;
                }
            }
            bool above=dy < -HunterRiseMinDiffPx;
            HunterRisePlan risePlan=default;
            bool canRise=above && _grounded && _hunterWallJumpCooldown<=0 &&
                HunterTryPlanRising(ctx.Level,ctx.ExtraSolids,cx,feetY,playerCx,playerFeetY,out risePlan);
            if(!above || canRise)
            {
                _hunterUnreachableTicks=0;
            }
            if(!_grounded || _cooldownTicks>0 || range>136 || dy>36 || (above && !canRise))
            {
                if(above && !canRise && _grounded && _hunterWallJumpCooldown<=0)
                {
                    int repoDir;
                    if(HunterTryFindRiseReposition(ctx.Level,ctx.ExtraSolids,cx,feetY,playerCx,playerFeetY,out repoDir))
                    {
                        _hunterUnreachableTicks=0;
                        Facing=repoDir;
                        Move=HunterMove.Pursue;
                        bool repoClamped;
                        Vx=Walkable(ctx.Level,Facing)?HunterClampEdgeVx(ctx.Level,Facing*(104+6*_tier),out repoClamped):0f;
                        ApplyGroundPhysics(ctx);
                        HunterTrackElevation();
                        return;
                    }

                    // Only count toward give-up when height itself is unreachable or we cannot make progress horizontally.
                    float riseHeight=feetY-playerFeetY;
                    if(HunterFindTargetPlatformTop(ctx.Level,playerCx,playerFeetY,out float platTopY))
                        riseHeight=feetY-platTopY;
                    bool blockedOrHeightCap=riseHeight>HunterRiseMaxHeightPx || range<=HunterRiseMaxHorizontalPx || !Walkable(ctx.Level,Facing);
                    if(blockedOrHeightCap)
                    {
                        _hunterUnreachableTicks++;
                        if(_hunterUnreachableTicks>=HunterRiseUnreachableTimeoutTicks)
                        {
                            _hunterUnreachableTicks=0;
                            _hunterGiveUpActive=true;
                            _hunterGiveUpX=playerCx;
                            _hunterGiveUpY=playerFeetY;
                            _hunterGiveUpTicks=HunterGiveUpCooldownTicks;
                            HunterClearMemory();
                            HunterEnterPatrol(ctx,cx);
                            return;
                        }
                    }
                }
                Move=HunterMove.Pursue;
                bool pursueClamped;
                Vx=(!_grounded || Walkable(ctx.Level,Facing)) && range>26?HunterClampEdgeVx(ctx.Level,Facing*(104+6*_tier),out pursueClamped):0;
                ApplyGroundPhysics(ctx);
                HunterTrackElevation();
                return;
            }
            _followUp=false;
            if(canRise)
            {
                Move=HunterMove.Rising;
                Facing=risePlan.Dir;
                _hunterPlannedRiseVy=risePlan.LaunchVy;
                _hunterPlannedRiseDuration=risePlan.DurationTicks;
            }
            else if(range<48) Move=_beat%2==0?HunterMove.Claw:HunterMove.DoubleClaw;
            else
            {
                float pounceMin=_tier>=1?80f:86f;
                bool pounceBeat=_tier>=1?(_beat%2==1):(_beat%3==1);
                Move=range>=pounceMin && pounceBeat && HunterSafePounce(ctx.Level,cx,Facing,Y+H)
                    ?HunterMove.Pounce:HunterMove.Thrust;
            }
            _beat++;
            State=EnemyState.Telegraph;
            _stateTicks=0; Vx=0;
            ApplyGroundPhysics(ctx);
            HunterTrackElevation();
        }

        private static bool SafeLanding(LevelData level,float center,float feet)
        {
            int row=HunterFloorToTile(feet+1f);
            int leftTx=HunterFloorToTile(center-13f);
            int rightTx=HunterFloorToTile(center+13f);
            for(int x=leftTx;x<=rightTx;x++)
            {
                if(!IsSupportTile(Physics2D.GetTile(level,x,row)) ||
                    Physics2D.GetTile(level,x,row-1)!=TileType.Empty) return false;
            }
            return true;
        }
    }
}
