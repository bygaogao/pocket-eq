using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Controls;

namespace PocketEQ
{
    internal sealed class KeyHost : IShortcutHost
    {
        internal readonly Dictionary<int,int> Keys = new Dictionary<int,int>();
        internal readonly List<int> Released = new List<int>();
        internal int Refuse;
        public event Action<int,int,int> Pressed;
        public bool Register(int id,int mods,int key)
        {
            if (id<0 || id>0xbfff || (mods & 0x4000)==0) throw new Exception("unbounded or repeating chord");
            int gesture = (mods & 15)*256+key;
            if (gesture==Refuse || Keys.ContainsValue(gesture)) return false;
            Keys.Add(id,gesture);
            return true;
        }
        public void Release(int id)
        {
            if (!Keys.Remove(id)) throw new Exception("releasing an unrelated chord");
            Released.Add(id);
        }
        internal void Send(int id,int mods,int key)
        {
            if (Pressed!=null) Pressed(id,mods,key);
        }
        internal void Press(int mods,int digit)
        {
            int key=48+digit;
            Send(Keys.Single(c=>c.Value==mods*256+key).Key,mods,key);
        }
    }

    internal static partial class Tests
    {
        static void ShortcutTests()
        {
            string dir=Path.Combine(temp,"keys");
            var bus=new TestDevices();
            bus.Plug(A,1);
            var host=new KeyHost();
            var prefs=new Prefs(dir);
            var client=new Presenter(prefs,new Controller(bus),new VirtualDesktop(),
                new Startup(new VirtualStartup(),prefs,TestExe),host);
            var panel=client.Main.Panel;
            client.Start(false,false); Wait(client);
            Hit(panel,"settings"); Hit(panel,"keyboard");
            Assert(host.Keys.Count==0 && Words(panel).Contains("关闭"), "global shortcuts require opt-in");
            host.Refuse=3*256+50;
            Hit(panel,"keys-alt");
            Capture(panel,"33-Shortcut-conflict");
            Assert(host.Keys.Count==0 && Words(panel).Contains("Ctrl + Alt + 2") && Words(panel).Contains("不可用"),
                "partial registration rolls back and identifies the unavailable chord");
            host.Refuse=0;
            Hit(panel,"keys-alt");
            Assert(host.Keys.Count==4 && !Words(panel).Contains("不可用") && bus.Writes.Count==0,
                "retry enables a complete set without touching the device");
            Capture(panel,"34-Shortcuts");
            Assert(new Prefs(dir).Shortcuts==ShortcutScheme.CtrlAlt, "persist successful shortcut choice");
            int oldId=host.Keys.Single(k=>k.Value==3*256+50).Key;
            host.Refuse=6*256+52;
            Hit(panel,"keys-shift");
            Assert(host.Keys.Count==4 && host.Keys.ContainsKey(oldId) && new Prefs(dir).Shortcuts==ShortcutScheme.CtrlAlt,
                "unsuccessful rebinding keeps the entire previous group and its setting");
            host.Press(3,2); Wait(client);
            Assert(bus.Writes.Count==0, "changing a shortcut cannot also send an EQ command");
            host.Refuse=0;
            Hit(panel,"keys-shift");
            Assert(!host.Keys.ContainsKey(oldId) && host.Keys.Count==4 &&
                new Prefs(dir).Shortcuts==ShortcutScheme.CtrlShift, "replacing a set retires old IDs");
            Hit(panel,"keyboard-back"); Hit(panel,"back");
            client.Hide();
            host.Send(oldId,3,50);
            host.Send(host.Keys.First().Key,3,50);
            host.Send(host.Keys.Single(k=>k.Value==6*256+50).Key,6,49);
            host.Press(6,4); Wait(client);
            Assert(bus.Writes.Count==0 && !client.PanelOpen, "ignore stale, mismatched and unavailable A/B shortcuts");
            host.Press(6,2);
            host.Press(6,3);
            Wait(client);
            Assert(bus.Writes.SequenceEqual(new[]{A.Key+":2"}) && !client.PanelOpen && client.ToastOpen,
                "one global gesture at a time with readback and no panel activation");
            host.Press(6,4); Wait(client);
            Assert(client.Text.Mode==1 && bus.Writes.Count==2, "fourth chord compares only confirmed slots");
            client.Show(); Wait(client);
            Hit(panel,"power");
            host.Press(6,3); Wait(client);
            Assert(client.Dialogs.Kind==DialogKind.Off && bus.Writes.Count==2, "global keys cannot bypass the confirmation dialog");
            Hit(client.Dialogs.Dialog,"keep");
            Hit(panel,"share");
            host.Press(6,2); Wait(client);
            Assert(client.Share.Open && bus.Writes.Count==2, "global keys do not change the EQ during file edits");
            client.CloseShare(); client.Hide();
            foreach(int mode in new[]{0,4})
            {
                bus.Slots[A.Key]=mode;
                client.Poll(); Wait(client); host.Press(6,2); Wait(client);
                Assert(client.Text.Mode==mode && bus.Writes.Count==2, "never enable bypassed EQ or overwrite external selection using a global key");
            }
            bus.Slots[A.Key]=1;
            client.Poll(); Wait(client);
            client.Show(); Wait(client);
            Hit(panel,"settings"); Hit(panel,"keyboard");
            Hit(panel,"quiet-switches");
            Hit(panel,"keyboard-back"); Hit(panel,"back"); client.Hide();
            host.Press(6,3);
            Assert(!client.ToastOpen,"quiet mode skips routine pending feedback");
            Wait(client);
            Assert(!client.ToastOpen && bus.Writes.Count==3 && client.Text.Icon=="eq3",
                "quiet feedback still updates the tray after a successful global key");
            bus.LostReply=true;
            host.Press(6,2); Wait(client);
            Assert(client.ToastOpen && client.Text.Icon=="unknown" && bus.Writes.Count==4,
                "quiet feedback never hides unconfirmed results");
            host.Press(6,1); Wait(client);
            Assert(bus.Writes.Count==4, "unknown state cannot be cleared by a global key");
            client.Shutdown();
            Assert(host.Keys.Count==0, "shutdown releases every registered combination");
        }
    }
}
