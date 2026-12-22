using System;
using System.Collections.Generic;
using System.Linq;

namespace WeiWen
{
    internal sealed partial class BuddyWindow
    {
        sealed class SavedLesson
        {
            public Lesson Notes;
            public Entry Record;
            public string Scope;
            public double Completed,Confirmed;
            public int Turn;
            public Kind Next;
        }
        readonly List<SavedLesson> saved=new List<SavedLesson>();
        string scope,lastEvidence;
        int account;
        string ReadingScope(Mode mode)=>mode+"|"+Config.WholeDesktop+
            (mode==Mode.Cloud?"|"+account+"|"+Config.Endpoint:"");

        void PauseReading(bool finish)
        {
            StopDialogue();
            ClearWindow();
            SaveEntry(finish);learned="";
            if(finish)
            {
                foreach(var item in saved)item.Notes.Clear();
                saved.Clear();lesson.Clear();
            }
            else if(State.Sharing && lesson.Count>0)
            {
                lesson.Compact();
                saved.Add(new SavedLesson{Notes=lesson,Record=entry,Scope=scope,Completed=completed,
                    Confirmed=confirmed,Turn=State.Turn,Next=State.NextKind});
            }
            entry=null;lesson=new Lesson();
            confirmed=completed=nextCheck=0;
            ResetSegment();
        }

        // Until a fresh match, only the empty, new lesson can enter an outgoing request.
        double TryResume(string text,string concept=null)
        {
            if(manualSession || lesson.Count!=0 || saved.Count==0 || string.IsNullOrWhiteSpace(text))return 0;
            text=Lesson.Excerpt(text,1200);
            if(text==lastEvidence)return 0;
            lastEvidence=text;
            concept=concept??Prompts.Concept(text);
            var matches=saved.Where(x=>x.Scope==scope)
                .Select(x=>new {Item=x,Score=x.Notes.Match(text,concept)})
                .Where(x=>x.Score>0).OrderByDescending(x=>x.Score).Take(2).ToArray();
            if(matches.Length==0 || matches.Length>1 && matches[0].Score-matches[1].Score<3)return 0;
            var match=matches[0].Item;
            saved.Remove(match);entry=match.Record;learned=entry?.Learned??"";
            lastEvidence=null;lesson=match.Notes;completed=match.Completed;confirmed=match.Confirmed;
            State.RestoreTurn(match.Turn,match.Next);
            if(State.Phase==Phase.Reading)
            {
                State.ResumeAt(Now,State.Elapsed+confirmed);
                State.SetPause(false,Now);
            }
            if(forceAsk)manualElapsed+=confirmed;
            checkpoint=confirmed+FirstCheck;
            Art.Flash("接着上次的内容学",3);
            return confirmed;
        }
    }
}
