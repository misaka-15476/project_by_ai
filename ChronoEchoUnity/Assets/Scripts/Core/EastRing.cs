using System;
namespace ChronoEcho.Core
{
    public static class EastRing
    {
        public const string Boss="fate.BOS-02", Knight="fate.BOS-01", Done="scene.CH1_TWIST_DONE";
        public static string Grid(int i) => "facility.GRID_D0"+(i+1);
        public static string Quest(int i) => "quest.QST-10"+i;
        public static QuestPhase Phase(StoryProgress s,int i) => (QuestPhase)s.Read(Quest(i));
        public static void Leave(StoryProgress s,string room)
        {
            void Miss(int i)
            {
                if ((int)Phase(s,i)<5) s.Set(Quest(i),(int)QuestPhase.Missed);
            }
            switch(room)
            {
                case "prologue-home": s.Set("scene.prologue_done",1); break;
                case "canal": Miss(1); break;
                case "pendulums": Miss(2); s.Set("item.ITM-005",0); break;
                case "casting": if(s.Read("item.ITM-006")==0) Miss(3); break;
                case "shards": Miss(3); Miss(4); break;
                case "stairs": s.Set("facility.GRID_MAIN",1); break;
            }
            int zone=Array.IndexOf(new[]{"aqueduct","sync","forge","stage-5"},room);
            if(zone>=0) s.Set(Grid(zone),1);
            zone=Array.IndexOf(new[]{"canal","pendulums","knight","mirror"},room);
            if(zone>=0) s.Set(Grid(zone),2);
        }

        public static bool Act(StoryProgress s,string key,int choice=1)
        {
            if(s.Read("scene.CH1_QUESTS_SEALED")!=0 || choice<1 || choice>2) return false;
            if(s.Read("met."+key)>0 && key!="Pipe") return false;
            void Item(int n,int v) => s.Set("item.ITM-00"+n,v);
            void Set(int i,QuestPhase phase) => s.Set(Quest(i),(int)phase);
            switch(key)
            {
                case "Valve":
                    s.Set("choice.QST-101",choice); Set(1,QuestPhase.Complete); break;
                case "Gu":
                    Item(5,1); Set(2,QuestPhase.Carrying);
                    if(choice==1){ Item(7,1); Set(4,QuestPhase.Active); }
                    break;
                case "Elder":
                    if(s.Read("item.ITM-005")==0) return false;
                    s.Set("herbs.share",choice==1?1:0); break;
                case "Tube":
                    if(s.Read("item.ITM-005")==0) return false;
                    s.Set("choice.QST-102",1+s.Read("herbs.share"));
                    Item(5,0); Set(2,QuestPhase.Complete); break;
                case "Basket": Item(6,1); Set(3,QuestPhase.Carrying); break;
                case "Pipe":
                    if(s.Read(Knight)!=1) return false;
                    if(s.Read("met.Pipe")==1)
                    {
                        s.Set("choice.QST-103_pipe",1); s.Set(Knight,2);
                        Set(3,QuestPhase.Failed);
                    }
                    break;
                case "Xiaozhou":
                    if(s.Read("item.ITM-006")==1 && s.Read(Knight)==1)
                    { Item(6,0); Set(3,QuestPhase.Complete); }
                    s.Set("choice.QST-104",s.Read("item.ITM-007")==1?choice:3);
                    s.Set("fate.CHR-013",1); Set(4,QuestPhase.Complete); break;
                case "Kettle": case "Asui": case "Chen": case "Gate": break;
                default: return false;
            }
            return s.Set("met."+key,s.Read("met."+key)+1);
        }

        public static bool Calibrate(StoryProgress s)
        {
            if(s.Read(Boss)!=1 || s.Read(Done)!=0) return false;
            for(int i=0;i<4;i++)
            {
                s.Set(Grid(i),2);
                if((int)Phase(s,i+1)<5) s.Set(Quest(i+1),(int)QuestPhase.Missed);
            }
            s.Set("facility.GRID_MAIN",2); s.Set("facility.LOST_17",17);
            s.Set(Boss,2); s.Set("item.ITM-002",1);
            int dose=s.Read("choice.QST-102");
            s.Set("fate.CHR-002",dose==0?3:dose);
            s.Set("scene.CH1_QUESTS_SEALED",1); s.Set("facility.ESCAPE_SHAFT",1);
            return s.Set(Done,1);
        }
    }
}
