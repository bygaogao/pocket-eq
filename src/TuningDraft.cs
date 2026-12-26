using System;
using System.Collections.Generic;
using System.Linq;

namespace PocketEQ
{
    // In-memory document only. A revision owns its ten bands, including values
    // of inactive bands that wouldn't be visible on the graph.
    internal sealed class TuningDraft
    {
        sealed class Revision
        {
            internal PeqFile File;
            internal int Slot;
        }

        readonly List<Revision> undo = new List<Revision>();
        readonly List<Revision> redo = new List<Revision>();
        readonly PeqFile original;
        PeqFile file, gestureStart;
        string saved, content, gestureText;
        readonly string initial;
        internal int Selected { get; private set; }
        internal double Preamp { get { return file.Preamp; } }
        internal int Count { get { return file.Count; } }
        internal bool CanExport { get { return Count!=0; } }
        internal bool Dirty { get { return content!=saved; } }
        internal bool Modified { get { return content!=initial; } }
        bool Moving { get { return gestureStart!=null && gestureText!=content; } }
        internal bool CanUndo { get { return undo.Count!=0 || Moving; } }
        internal bool CanRedo { get { return redo.Count!=0 && !Moving; } }
        internal PeqFile Original { get { return Clone(original); } }
        internal PeqResponse Response { get; private set; }

        internal TuningDraft(PeqFile source)
        {
            original = Clone(source);
            content = saved = initial = original.ToText();
            file = original;
            Selected = file.Filters.First(f=>f.On).Index;
            Response = new PeqResponse(file);
        }

        static PeqFile Clone(PeqFile data)
        {
            var copy = new PeqFile { Preamp=data.Preamp };
            for(int i=1; i<=10; i++)
            {
                var band=data.Filters.FirstOrDefault(f=>f.Index==i);
                copy.Filters.Add(band==null ? Filter.Empty(i) : band.Copy());
            }
            return copy;
        }

        internal PeqFile Export()
        {
            if (!CanExport) throw new InvalidOperationException(Lang.T("请至少启用一个频段。"));
            return Clone(file);
        }

        internal void MarkSaved() { EndGesture(); saved=content; }

        internal void BeginGesture()
        {
            if (gestureStart!=null) return;
            gestureStart=file;
            gestureText=content;
        }

        internal void EndGesture()
        {
            if (Moving) Record(gestureStart);
            gestureStart=null;
            gestureText=null;
        }

        internal void CancelGesture()
        {
            if (Moving) Use(gestureStart,gestureText);
            gestureStart=null;
            gestureText=null;
        }

        static void CheckSlot(int slot)
        {
            if (slot<1 || slot>10) throw new ArgumentOutOfRangeException("slot");
        }

        internal Filter Band(int slot)
        {
            CheckSlot(slot);
            return file.Filters[slot-1].Copy();
        }

        internal void Select(int slot)
        {
            CheckSlot(slot);
            EndGesture();
            Selected=slot;
        }

        internal void Toggle(int slot)
        {
            Select(slot);
            var next=Clone(file);
            next.Filters[slot-1].On=!next.Filters[slot-1].On;
            Change(next);
        }

        internal void SetKind(string kind)
        {
            if (kind!="PK" && kind!="LSC" && kind!="HSC") throw new ArgumentException("kind");
            EndGesture();
            var next=Clone(file);
            next.Filters[Selected-1].Kind=kind;
            Change(next);
        }

        internal void SetValue(Parameter parameter,double value)
        {
            if (!ParameterSpec.For(parameter).Accepts(value)) throw new ArgumentOutOfRangeException("value");
            var next=Clone(file);
            var band=next.Filters[Selected-1];
            switch(parameter)
            {
                case Parameter.Preamp: next.Preamp=value; break;
                case Parameter.Frequency: band.Hz=value; break;
                case Parameter.Gain: band.Gain=value; break;
                case Parameter.Q: band.Q=value; break;
                default: throw new ArgumentOutOfRangeException("parameter");
            }
            Change(next);
        }

        internal bool MoveBand(double hz,double gain)
        {
            if (!ParameterSpec.Frequency.Accepts(hz) || !ParameterSpec.Gain.Accepts(gain))
                throw new ArgumentOutOfRangeException("hz or gain");
            var active=file.Filters[Selected-1];
            if (!active.On || (hz==active.Hz && gain==active.Gain)) return false;
            var next=Clone(file);
            next.Filters[Selected-1].Hz=hz;
            next.Filters[Selected-1].Gain=gain;
            Change(next);
            return true;
        }

        internal void Reset() { EndGesture(); Change(original); }
        internal void Undo() { EndGesture(); Travel(undo,redo); }
        internal void Redo() { EndGesture(); Travel(redo,undo); }

        void Record(PeqFile before)
        {
            undo.Add(new Revision { File=before, Slot=Selected });
            if (undo.Count>64) undo.RemoveAt(0);
            redo.Clear();
        }

        void Change(PeqFile next)
        {
            string value=next.ToText();
            if (value==content) return;
            if (gestureStart==null) Record(file);
            Use(next,value);
        }

        void Travel(List<Revision> from,List<Revision> to)
        {
            if (from.Count==0) return;
            var revision=from[from.Count-1];
            from.RemoveAt(from.Count-1);
            to.Add(new Revision { File=file, Slot=revision.Slot });
            Selected=revision.Slot;
            Use(revision.File);
        }

        void Use(PeqFile next,string value=null)
        {
            file=next;
            content=value??file.ToText();
            Response=new PeqResponse(file);
        }
    }
}
