using System;
using System.Reflection;
using HarmonyLib;
using TorannMagic.GrimoireEditing;
using TorannMagic.Utils;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations.CharacterEditorCompat
{
    public static class CharacterEditorSummaryPanel
    {
        private static PropertyInfo api,pawnProperty;
        public static void Install(Harmony harmony)
        {
            var root=AccessTools.TypeByName("CharacterEditor.CEditor");
            var type=AccessTools.TypeByName("CharacterEditor.CEditor+EditorUI+BlockBio");
            var draw=type==null?null:AccessTools.Method(type,"DrawTraits",new[]{typeof(int),typeof(int),typeof(int)});
            api=root==null?null:AccessTools.Property(root,"API");
            pawnProperty=root==null?null:AccessTools.Property(root,"Pawn");
            if(draw==null || api==null || pawnProperty==null)
            {Log.Warning("[RWoM Integrations] CE trait layout unavailable; summary panel inactive.");return;}
            harmony.Patch(draw,prefix:new HarmonyMethod(typeof(CharacterEditorSummaryPanel),nameof(Before)),
                postfix:new HarmonyMethod(typeof(CharacterEditorSummaryPanel),nameof(After)));
        }
        private static Pawn SelectedPawn
        {
            get
            {
                if (pawnProperty == null) return null;
                var apiObj = api?.GetValue(null);
                if (apiObj == null && pawnProperty.GetMethod?.IsStatic == false) return null;
                return pawnProperty.GetValue(apiObj) as Pawn;
            }
        }
        public static Rect[] Layout(int x,int y,int h,int count)
        {
            float top=y+28;
            float available=Mathf.Max(0,h-top);
            float summary=Mathf.Min(138,Mathf.Max(28,available-33));
            float list=Mathf.Min(Mathf.Max(25,count*25),Mathf.Max(0,available-summary-8));
            return new[]{new Rect(x,top,280,list),new Rect(x,top+list+8,280,summary)};
        }
        private static void Before(int __0,int __1,ref int __2,out Rect __state)
        {
            __state=default;
            var pawn=SelectedPawn;
            if(pawn?.story?.traits==null || __2-__1<90)return;
            var layout=Layout(__0,__1,__2,pawn.story.traits.allTraits.Count);
            __state=layout[1];__2=(int)layout[0].yMax;
        }
        private static void After(Rect __state)
        {
            var pawn=SelectedPawn;
            if(pawn==null || __state.height<=0)return;
            var oldFont=Text.Font;var oldAnchor=Text.Anchor;var oldColor=GUI.color;
            try
            {
                TMIsekaiUI.Panel(__state);
                var summary=GrimoireEditorSummary.Read(pawn);
                var label=summary.ClassLabel.NullOrEmpty()?"TM_EditorNoClass".Translate().ToString():summary.ClassLabel;
                string levels="";
                if(summary.HasMagic)levels+="TM_EditorMagicLevel".Translate()+": "+summary.MagicLevel;
                if(summary.HasMight)levels+=(levels.Length>0?" · ":"")+"TM_EditorMightLevel".Translate()+": "+summary.MightLevel;
                Text.Font=GameFont.Tiny;Text.Anchor=TextAnchor.UpperLeft;
                GUI.color=TMIsekaiUI.LabelGold;
                Widgets.Label(new Rect(__state.x+8,__state.y+5,__state.width-16,34),"RWoM — "+label);
                GUI.color=oldColor;
                if(__state.height>=105)
                {
                    Widgets.Label(new Rect(__state.x+8,__state.y+40,__state.width-16,22),levels);
                    Widgets.Label(new Rect(__state.x+8,__state.y+65,__state.width-16,22),"TM_EditorLearnedCount".Translate(summary.LearnedCount));
                }
                TooltipHandler.TipRegion(__state,label+"\n"+levels+"\n"+"TM_EditorLearnedCount".Translate(summary.LearnedCount)+"\n\n"+"TM_EditorCountTip".Translate());
                var button=new Rect(__state.x+8,__state.yMax-34,__state.width-16,27);
                Text.Font=GameFont.Small;
                if(Widgets.ButtonText(button,"TM_EditorOpen".Translate()))Window_GrimoireEditor.OpenFor(pawn);
                TooltipHandler.TipRegion(button,"TM_EditorOpenTip".Translate());
            }
            finally{Text.Font=oldFont;Text.Anchor=oldAnchor;GUI.color=oldColor;}
        }
    }
}
