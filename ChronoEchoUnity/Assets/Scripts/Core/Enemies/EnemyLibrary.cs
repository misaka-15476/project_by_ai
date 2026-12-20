using System;

namespace ChronoEcho.Core
{
    public static class EnemyLibrary
    {
        public static LevelData Arena(string id)
        {
            if(id=="Zhou") return MapLibrary.Build("knight");
            if(id=="Archon") return MapLibrary.Build("stage-4");
            if(id=="Relay") return MapLibrary.Build("forge");
            if(id=="Stalker") return BuiltinLevels.HuntYard();
            var room=BuiltinLevels.CreateBlankEditableLevel();
            room.Name=id;
            room.Id="lab-"+id;
            var unit=new EnemyDef{Id="lab-unit",Tx=12,Ty=11,Facing=-1,PatrolRange=3};
            switch(id)
            {
                case "Shield": unit.Kind=EnemyKind.Shield; break;
                case "Turret": unit.Kind=EnemyKind.Turret; break;
                case "Hammer": unit.Id="dojo-hammer"; unit.Kind=EnemyKind.Stalker; break;
                case "Jammer": unit.Id="dojo-drone"; unit.Kind=EnemyKind.Turret; unit.Ty=8; break;
                default: throw new ArgumentOutOfRangeException(nameof(id));
            }
            room.Enemies.Add(unit);
            return room;
        }
    }
}
