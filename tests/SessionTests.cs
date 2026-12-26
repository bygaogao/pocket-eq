using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Windows.Threading;

namespace PocketEQ
{
    internal sealed class TestDevices : IDeviceBus
    {
        internal readonly Dictionary<string, int> Slots = new Dictionary<string, int>();
        internal readonly List<Unit> Online = new List<Unit>();
        internal readonly List<string> Writes = new List<string>();
        internal int Reads;
        internal bool Busy, LostReply, BusyOnScan;
        internal int Override = -1;
        internal Action OnSelect;
        internal Action OnRead;
        internal Action OnEnumeration;

        internal void Plug(Unit unit, int slot)
        {
            Online.Add(unit);
            Slots[unit.Key] = slot;
        }

        public List<Unit> Enumerate()
        {
            if (OnEnumeration!=null) OnEnumeration();
            if (BusyOnScan) throw new Win32Exception(32);
            return new List<Unit>(Online);
        }

        public int ReadOrSelect(Unit device, Request command)
        {
            Reads++;
            if (Busy) throw new Win32Exception(32);
            if (OnRead != null) OnRead();
            if (command != null)
            {
                Writes.Add(device.Key + ":" + command.Destination);
                Slots[device.Key] = Override >= 0 ? Override : command.Destination;
                if (OnSelect != null) OnSelect();
                if (LostReply) throw new TimeoutException();
            }
            return Slots[device.Key];
        }
    }

    internal static partial class Tests
    {
        static void SessionTests()
        {
            SleepTests();
            BusyWithOtherDevice();
            var bus = new TestDevices();
            var live = new DeviceSession(new Controller(bus));
            live.Poll();
            DrainUntil(() => !live.Running);
            Assert(live.Status == Connection.Offline && !live.CanSelect, "offline until the first USB read");
            bus.Plug(A, 1);
            live.Poll();
            DrainUntil(() => !live.Running);
            Assert(live.Current.Active == 1 && live.CanSelect && bus.Writes.Count == 0, "first connection observes only");
            bus.LostReply = true;
            live.Select(A.Key, 2);
            Assert(live.Pending != null && live.Current.Active == 1 && !live.CanSelect, "click never changes confirmed state");
            live.Select(A.Key, 3);
            DrainUntil(() => !live.Running);
            Assert(live.Status == Connection.Unknown && live.Uncertain.Destination == 2 && !live.CanSelect, "timeout keeps the exact unconfirmed gesture");
            int before = bus.Reads;
            live.Poll();
            DrainUntil(() => !live.Running);
            Assert(before == bus.Reads && bus.Writes.SequenceEqual(new[]{A.Key + ":2"}), "unknown only checks presence, no retry");
            live.Refresh();
            DrainUntil(() => !live.Running);
            Assert(live.Current.Active == 2 && live.CanSelect && bus.Writes.Count == 1, "explicit reread finds delayed EQ2 without resending it");
            bus.OnSelect = () =>
            {
                bus.OnSelect = null;
                bus.Online.Clear();
                bus.Plug(B, 3);
            };
            live.Select(A.Key, 1);
            Assert(!live.Control(B.Key), "device changes locked while a confirmation is pending");
            DrainUntil(() => !live.Running);
            Assert(live.Status == Connection.Recovery && live.Selected == A && live.Uncertain.Destination == 1, "switch abandoned on disconnect, selection stays with A");
            live.WaitForOriginal();
            live.Poll();
            DrainUntil(() => !live.Running);
            Assert(live.Status == Connection.Waiting && bus.Writes.Count == 2 && bus.Slots[B.Key] == 3, "waiting never transfers the gesture to B");
            Assert(live.Control(B.Key), "explicitly select B");
            DrainUntil(() => !live.Running);
            Assert(live.CanSelect && live.Current.Active == 3 && bus.Writes.Count == 2, "switching devices only reads B");
            Assert(!live.Select(A.Key, 2), "old button from A cannot control B");
            bus.LostReply = false;
            bus.Busy = true;
            live.Poll();
            DrainUntil(() => !live.Running);
            before = bus.Reads;
            live.Poll();
            DrainUntil(() => !live.Running);
            Assert(live.Status == Connection.Busy && bus.Reads == before && !live.CanPower && !live.Control(A.Key), "busy USB is not repeatedly opened");
            bus.Busy = false;
            live.Refresh();
            DrainUntil(() => !live.Running);
            Assert(live.Status == Connection.Ready && live.Current.Active == 3, "retry after releasing the device is read-only");
            bus.Override = 1;
            live.Select(B.Key, 2);
            DrainUntil(() => !live.Running);
            Assert(live.Current.Active == 1 && bus.Writes.Count == 3, "a different readback wins without a retry");
            var permit = new Request(live.Current, 0);
            bus.Slots[B.Key] = 3;
            live.Poll();
            DrainUntil(() => !live.Running);
            Assert(!live.ConfirmOff(permit) && bus.Writes.Count == 3, "bypass consent expires when the mode changes");
            bus.Override = -1;
            live.ConfirmOff(new Request(live.Current, 0));
            DrainUntil(() => !live.Running);
            Assert(!live.Select(B.Key, 2) && live.Current.Active == 0 && live.CanPower, "bypass locks ordinary selection");
            live.Enable(B.Key, 3);
            DrainUntil(() => !live.Running);
            Assert(live.Current.Active == 3 && bus.Writes.Count == 5, "explicit enable returns to requested mode");
            using (var gate = new ManualResetEventSlim())
            {
                bus.OnRead = () => gate.Wait(2000);
                live.Poll();
                live.Select(B.Key, 1);
                Assert(live.Pending != null && !live.CanPower, "user click during background read binds once");
                bus.Slots[B.Key] = 2;
                gate.Set();
                DrainUntil(() => !live.Running);
                bus.OnRead = null;
                Assert(bus.Writes.Count == 5 && live.Current.Active == 2, "queued click cancelled if underlying slot changes");
            }
            using (var gate = new ManualResetEventSlim())
            {
                var seen=new StateText(live,new Prefs(temp));
                live.Changed+=seen.FeedbackText;
                bus.OnRead = () => gate.Wait(2000);
                live.Poll();
                live.Select(B.Key, 1);
                bus.Slots[B.Key]=1;gate.Set();
                DrainUntil(()=>!live.Running);
                live.Changed-=seen.FeedbackText;
                bus.OnRead=null;
                Assert(bus.Writes.Count==5 && live.Current.Active==1 && seen.Notice.Contains("已在") && !seen.Notice.Contains("未能"),
                    "another control reached our target before dispatch");
            }
            bus.LostReply = true;
            bus.OnSelect = () => bus.Online.Clear();
            live.ConfirmOff(new Request(live.Current, 0));
            DrainUntil(() => !live.Running);
            Assert(live.Status == Connection.Waiting && live.Uncertain.Destination == 0, "interrupted bypass is unknown");
            bus.Plug(A, 1);
            live.Poll();
            DrainUntil(() => !live.Running);
            Assert(live.Status == Connection.Recovery && bus.Writes.Count == 6, "hotplug after disconnect still requires a decision");
            live.WaitForOriginal();
            bus.Plug(B, 0);
            live.Poll();
            DrainUntil(() => !live.Running);
            Assert(live.Current.Active == 0 && live.CanPower && live.Uncertain == null && bus.Writes.Count == 6, "original reattached and confirmed bypass without writing");
            live.Stop();
            Assert(!live.Select(B.Key, 2) && !live.Enable(B.Key, 1), "stopped session cannot write");
        }

        static void SleepTests()
        {
            var bus=new TestDevices();
            bus.Plug(A,2);
            var app=Make(bus);
            var s=app.Session;
            app.Start(false,false); Wait(app);
            Hit(app.Main.Panel,"eq1"); Wait(app);
            Hit(app.Main.Panel,"power");
            Assert(s.CanCompare && app.Dialogs.Kind==DialogKind.Off, "sleep fixture has a pair and a pending confirmation");
            s.PowerChanged(true);
            Assert(!s.CanPower && !s.CanCompare && !app.Modal && s.RestoreSlot==0,
                "sleep revokes a bypass confirmation and every volatile compare or restore target");
            bus.Slots[A.Key]=0;
            s.PowerChanged(false); Wait(app);
            Assert(s.Current.Active==0 && s.RestoreSlot==0 && bus.Writes.Count==1, "wake reads without enabling the last slot");
            bus.Slots[A.Key]=1;
            s.Poll(); Wait(app);
            using (var gate=new ManualResetEventSlim())
            {
                bus.OnRead=()=>gate.Wait(3000);
                s.Poll();
                s.Select(A.Key,2);
                s.PowerChanged(true);
                gate.Set(); Wait(app);
                bus.OnRead=null;
                Assert(!s.CanSelect && s.Uncertain==null && bus.Writes.Count==1,
                    "a queued click is discarded, not reported as a write");
                s.PowerChanged(false); Wait(app);
            }
            using (var gate=new ManualResetEventSlim())
            {
                bus.OnEnumeration=()=>gate.Wait(3000);
                s.Select(A.Key,3);
                s.PowerChanged(true);
                s.PowerChanged(false);
                Assert(!s.Select(A.Key,2),"wake never accepts a gesture based on stale state");
                bus.OnEnumeration=null;
                gate.Set(); Wait(app);
                Assert(s.Current.Active==1 && !s.CanCompare && s.Uncertain==null && bus.Writes.Count==1,
                    "abandon enumeration before dispatch, drain old I/O and read again after wake");
            }
            bus.Slots[A.Key]=3;
            s.PowerChanged(false); Wait(app);
            Assert(s.Current.Active==3 && !s.CanCompare && bus.Writes.Count==1,
                "a resume delivered without suspend also breaks history");
            app.Shutdown();
        }

        static void BusyWithOtherDevice()
        {
            var bus = new TestDevices();
            bus.Plug(A,1);
            var app = Make(bus);
            var panel = app.Main.Panel;
            app.Start(false,false); Wait(app);
            bus.Busy = true;
            bus.Plug(B,3);
            app.Poll(); Wait(app);
            Assert(app.Session.Status==Connection.Busy && app.Text.Key==A.Key && !app.Session.CanSelect,
                "a busy device is never silently replaced");
            int before = bus.Reads;
            app.Poll(); Wait(app);
            Hit(panel,"devices");
            Assert(Find<System.Windows.Controls.Button>(panel,"control-"+B.Key).IsEnabled && bus.Reads==before,
                "explicit choice of a second device remains available while the first is busy");
            bus.Busy = false;
            Hit(panel,"control-"+B.Key); Wait(app);
            Assert(app.Text.Key==B.Key && app.Text.Mode==3 && bus.Reads==before+1 && bus.Writes.Count==0,
                "choosing the other unit performs a single read, no retries or switching");
            app.Shutdown();
        }
    }
}
