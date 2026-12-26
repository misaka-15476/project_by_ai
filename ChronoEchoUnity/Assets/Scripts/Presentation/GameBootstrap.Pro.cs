using UnityEngine;
using System.IO;
namespace ChronoEcho.Presentation
{
    public sealed partial class GameBootstrap
    {
        private static bool? proEdition;
        public static bool ProEdition => proEdition ??= File.Exists(Path.Combine(Application.dataPath,"pro.flag"));
        private static readonly string[] SkillNames={"穿锋","星阵","升空","停摆"};
        private void DrawPro()
        {
            var w=_engine.GetWorld();
            if(!w.Pro || _cityMap) return;
            var color=GUI.color;
            var matrix=GUI.matrix;
            float x0=Screen.width/2f;
            for(int n=0;n<4;n++)
            {
                int cd=w.SkillWait[n];
                var box=new Rect(x0+(n-2)*116,Screen.height-32,112,26);
                GUI.color=cd>0?new Color(.12f,.1f,.14f,.9f):new Color(.04f,.29f,.34f,.93f);
                GUI.DrawTexture(box,Texture2D.whiteTexture);
                GUI.color=color;
                string keyTag = KeyLabel(_keys[KeySkill1 + n]);
                GUI.Label(box,keyTag+" "+SkillNames[n]+(cd>0?" "+(cd/120f).ToString("0.0"):""),_subtitleStyle);
            }
            GUI.color=new Color(.75f,.86f,.92f,.68f);
            GUI.Label(new Rect(10,Screen.height-24,180,20),"v"+Application.version+(ProEdition?" PRO":""),_labelStyle);
            GUI.color=new Color(.35f,.94f,.98f,.82f);
            GUI.Label(new Rect(10,Screen.height-44,240,20),"✦ 无限蓝量 · 极短CD · [F1] 技能图鉴",_labelStyle);
            GUI.color=color;
        }
    }
}
