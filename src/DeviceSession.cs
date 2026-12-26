using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace PocketEQ
{
    internal enum Connection { Offline, Choose, Ready, Busy, Failed, Unknown, Waiting, Recovery }
    internal enum Feedback { None, Pending, Confirmed, AlreadyThere, Different, Unconfirmed, Recovered, Observed, Blocked }

    // One dispatcher owns the state for every surface. Only a user gesture can create a Request.
    // A poll that overlaps a click must finish on the exact same unit and mode before the click runs.
    internal sealed class DeviceSession
    {
        readonly Controller controller;
        readonly Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
        readonly Dictionary<string, Request> unanswered = new Dictionary<string, Request>();
        int sequence;
        bool stopped, waiting, asleep, drain;
        Request queued;
        internal event Action<Feedback, Request> Changed;
        internal Snapshot Current { get; private set; }
        internal Unit Selected { get; private set; }
        internal int LastConfirmed { get; private set; }
        // Only a slot observed on this uninterrupted connection can be restored
        // in one click. A preferences file may predate a failed save or a remote change.
        internal int RestoreSlot { get; private set; }
        // Volatile A/B pair. Only consecutive local readbacks on the same
        // uninterrupted connection count, never the cached preference.
        internal int PreviousSlot { get; private set; }
        internal Connection Status { get; private set; }
        internal Request Pending { get; private set; }
        internal bool Running { get; private set; }
        internal bool Reading { get; private set; }
        internal string Key { get { return Selected == null ? "" : Selected.Key; } }
        internal Request Uncertain
        {
            get { Request item; return unanswered.TryGetValue(Key, out item) ? item : null; }
        }
        internal bool Online { get { return Current.Found.Any(u => u.Key == Key); } }
        internal bool Locked { get { return stopped || asleep || drain || Pending != null || Reading; } }
        internal bool CanPower { get { return !Locked && Status == Connection.Ready && Current.Connected; } }
        internal bool CanSelect { get { return CanPower && Current.Active > 0; } }
        internal bool CanCompare { get { return CanSelect && PreviousSlot != 0; } }

        internal DeviceSession(Controller device)
        {
            controller = device;
            Current = new Snapshot();
            LastConfirmed = -1;
        }

        void Publish(Feedback kind, Request action = null)
        {
            if (Changed != null && !stopped) Changed(kind, action);
        }

        internal void Poll()
        {
            if (Running || Locked) return;
            bool scan = Status == Connection.Unknown || Status == Connection.Busy ||
                        Status == Connection.Waiting || Status == Connection.Recovery;
            Begin(null, scan, false);
        }

        internal void Refresh()
        {
            if (Locked) return;
            if (Running)
            {
                // The current poll already does the read, unless it is a presence scan.
                Reading = true;
                Publish(Feedback.None);
                return;
            }
            Begin(null, false, true);
        }

        internal bool Select(string seenKey, int slot)
        {
            if (!CanSelect || Key != seenKey || slot < 1 || slot > 3 || slot == Current.Active) return false;
            Submit(new Request(Current, slot));
            return true;
        }

        internal bool Compare(string seenKey, int seenSlot, int previous)
        {
            return CanCompare && Current.Active == seenSlot && previous == PreviousSlot &&
                Select(seenKey, previous);
        }

        internal bool Enable(string seenKey, int slot)
        {
            if (!CanPower || Key != seenKey || Current.Active != 0 || slot < 1 || slot > 3) return false;
            Submit(new Request(Current, slot));
            return true;
        }

        internal bool ConfirmOff(Request permit)
        {
            if (!CanPower || Current.Active <= 0 || permit == null || permit.Destination != 0 || !permit.Matches(Current))
                return false;
            Submit(permit);
            return true;
        }

        void Submit(Request request)
        {
            Pending = request;
            if (Running)
            {
                queued = request;
                Publish(Feedback.Pending, request);
            }
            else Begin(request, false, false);
        }

        internal bool Control(string key)
        {
            if (Locked) return false;
            Unit choice = Current.Found.FirstOrDefault(u => u.Key == key);
            if (choice == null || choice.Key == Key) return false;
            // Only a background read may be superseded here. A pending write locks Control.
            sequence++;
            Selected = choice;
            LastConfirmed = -1;
            PreviousSlot = 0;
            RestoreSlot = 0;
            Current = new Snapshot { Found = Current.Found, Unit = choice };
            waiting = false;
            Begin(null, false, true);
            return true;
        }

        internal void WaitForOriginal()
        {
            if (Status != Connection.Recovery || Locked) return;
            waiting = true;
            Status = Connection.Waiting;
            Publish(Feedback.None);
        }

        void Begin(Request request, bool scan, bool visibleRead)
        {
            int id = ++sequence;
            string chosen = Selected == null ? null : Key;
            Running = true;
            Reading = visibleRead;
            if (request != null || Reading) Publish(request == null ? Feedback.None : Feedback.Pending, request);
            Task.Run(() => controller.Inspect(chosen, request, scan)).ContinueWith(task =>
            {
                if (dispatcher.HasShutdownStarted) return;
                dispatcher.BeginInvoke(new Action(() =>
                {
                    if (stopped || id != sequence) return;
                    if (drain)
                    {
                        // The old handle has been disposed. Only a fresh read
                        // may establish status after a power transition.
                        drain = Running = Reading = false;
                        if (!asleep) Refresh();
                        return;
                    }
                    var next = task.IsFaulted ? new Snapshot { Fault = ReadError.Failed, Error = "读取失败，请重试" } : task.Result;
                    Complete(next, request, scan);
                }));
            });
        }

        void Complete(Snapshot next, Request request, bool scan)
        {
            Running = false;
            bool visible = Reading;
            Reading = false;
            bool devicesChanged = !next.Found.Select(u => u.Key+":"+u.Port).SequenceEqual(Current.Found.Select(u => u.Key+":"+u.Port));
            var prior = Status;
            int before = Current.Active;
            if (scan)
            {
                if (next.Fault == ReadError.None)
                {
                    bool wasOnline = Online;
                    Current.Found = next.Found;
                    if (Selected == null)
                    {
                        // Discovery itself was busy. A successful scan can now
                        // distinguish an unplug from a new single or multi-unit setup.
                        if (next.Found.Count == 1) { Begin(null, false, true); return; }
                        Current = next;
                        Status = next.Choose ? Connection.Choose : Connection.Offline;
                    }
                    else if (!Online)
                    {
                        Current.Active = -1;
                        RestoreSlot = 0;
                        Status = MissingState();
                    }
                    else if (!wasOnline && Online)
                    {
                        Begin(null, false, true);
                        return;
                    }
                }
                if (visible) { Begin(null, false, true); return; }
                if (devicesChanged || Status != prior) Publish(Feedback.None);
                return;
            }

            Current = next;
            if (next.Unit != null) Selected = next.Unit;
            Request old = Uncertain;
            var action = queued;
            queued = null;
            if (action != null && action.Matches(next))
            {
                Begin(action, false, false);
                return;
            }

            Pending = null;
            Feedback feedback = Feedback.None;
            if (next.Connected)
            {
                waiting = false;
                if (prior != Connection.Ready || before < 1 || before > 3 || next.Active < 1 || next.Active > 3)
                    PreviousSlot = 0;
                else if (before != next.Active)
                    PreviousSlot = before;
                LastConfirmed = next.Active;
                if (next.Active != 0) RestoreSlot = next.Active <= 3 ? next.Active : 0;
                Status = Connection.Ready;
                unanswered.Remove(Key);
                if (request != null)
                    feedback = next.Active == request.Destination ? Feedback.Confirmed : Feedback.Different;
                else if (action != null) feedback = next.Active == action.Destination ? Feedback.AlreadyThere : Feedback.Different;
                else if (old != null) feedback = Feedback.Recovered;
                else if (visible || (prior == Connection.Ready && before != next.Active)) feedback = Feedback.Observed;
            }
            else
            {
                RestoreSlot = 0;
                PreviousSlot = 0;
                if (request != null)
                {
                    unanswered[request.Key] = request;
                    feedback = Feedback.Unconfirmed;
                }
                else if (action != null) feedback = Feedback.Blocked;
                if (next.Fault == ReadError.Busy) Status = Connection.Busy;
                else if (next.Fault == ReadError.Missing) Status = MissingState();
                else if (Uncertain != null) Status = Connection.Unknown;
                else if (next.Fault != ReadError.None) Status = Connection.Failed;
                else Status = next.Choose ? Connection.Choose : Connection.Offline;
            }
            if (feedback != Feedback.None || prior != Status || devicesChanged || visible || before != next.Active)
                Publish(feedback, request ?? action ?? old);
        }

        Connection MissingState()
        {
            if (Uncertain == null) return Connection.Offline;
            if (!waiting && Current.Found.Any(u => u.Key != Key)) return Connection.Recovery;
            return Connection.Waiting;
        }

        internal void PowerChanged(bool suspend)
        {
            if (stopped || (asleep && suspend)) return;
            if (!asleep)
            {
                asleep=true;
                drain=Running;
                var old=Pending;
                bool dispatched=old!=null && queued==null;
                if (old!=null) old.Withdraw();
                if (dispatched) unanswered[old.Key]=old;
                queued=Pending=null;
                waiting=Reading=false;
                LastConfirmed=-1;
                PreviousSlot=RestoreSlot=0;
                Current=new Snapshot { Fault=ReadError.Missing };
                Status=MissingState();
                Publish(dispatched ? Feedback.Unconfirmed : old!=null ? Feedback.Blocked : Feedback.None,old);
            }
            if (suspend) return;
            asleep=false;
            if (drain) { Reading=true; Publish(Feedback.None); }
            else Refresh();
        }

        internal void Resume()
        {
            if (!stopped) return;
            stopped = false;
            // The goodbye view can show the last reading, but reopening starts
            // a new observation window even if the interface path is identical.
            LastConfirmed = -1;
            Current = new Snapshot { Unit = Selected };
            Status = Connection.Offline;
            Refresh();
        }

        internal void Stop()
        {
            sequence++;
            stopped = true;
            if (Pending!=null) Pending.Withdraw();
            asleep=drain=false;
            PreviousSlot = 0;
            RestoreSlot = 0;
            Running = Reading = false;
            queued = Pending = null;
        }
    }
}
