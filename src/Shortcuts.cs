using System;

namespace PocketEQ
{
    // These are the two supported MOD_* combinations, never single unmodified keys.
    internal enum ShortcutScheme { Off=0, CtrlAlt=3, CtrlShift=6 }

    internal interface IShortcutHost
    {
        event Action<int,int,int> Pressed;
        bool Register(int id, int modifiers, int virtualKey);
        void Release(int id);
    }

    internal sealed class Shortcuts : IDisposable
    {
        const int NoRepeat = 0x4000, FirstId = 0x100, LastBase = 0xbff8;
        readonly IShortcutHost host;
        int activeBase, nextBase = FirstId;
        bool disposed;
        internal ShortcutScheme Active { get; private set; }
        string unavailable="";
        internal string Error { get { return unavailable.Length==0 ? "" :
            unavailable+Lang.T(" 不可用，请换一组或重试。"); } }
        internal event Action<int> Command;

        internal Shortcuts(IShortcutHost source)
        {
            host=source;
            if (host!=null) host.Pressed+=OnKey;
        }

        internal static string Label(ShortcutScheme scheme)
        {
            return scheme==ShortcutScheme.CtrlAlt ? "Ctrl + Alt" :
                scheme==ShortcutScheme.CtrlShift ? "Ctrl + Shift" : Lang.English ? "Off" : "关闭";
        }

        // Reserve all four before retiring the old group. A collision never
        // leaves a half-working set or disables an existing choice.
        internal bool Apply(ShortcutScheme scheme)
        {
            unavailable="";
            if (disposed) return false;
            if (scheme==Active) return true;
            if (scheme==ShortcutScheme.Off)
            {
                Pause();
                return true;
            }
            if (scheme!=ShortcutScheme.CtrlAlt && scheme!=ShortcutScheme.CtrlShift) return false;
            int candidate;
            do
            {
                candidate=nextBase;
                nextBase=nextBase>=LastBase ? FirstId : nextBase+4;
            } while (candidate==activeBase);
            for(int digit=1; digit<=4; digit++)
            {
                if (host!=null && host.Register(candidate+digit, NoRepeat|(int)scheme, 48+digit)) continue;
                for(int n=1; n<digit; n++) host.Release(candidate+n);
                unavailable=Label(scheme)+" + "+digit;
                return false;
            }
            Pause();
            activeBase=candidate;
            Active=scheme;
            return true;
        }

        void OnKey(int id,int modifiers,int virtualKey)
        {
            if (disposed || Active==ShortcutScheme.Off || (modifiers & ~NoRepeat)!=(int)Active) return;
            int digit=id-activeBase;
            if (digit<1 || digit>4 || virtualKey!=48+digit) return;
            if (Command!=null) Command(digit);
        }

        internal void Pause()
        {
            if (Active==ShortcutScheme.Off) return;
            Active=ShortcutScheme.Off;
            for (int i=1; i<=4; i++) host.Release(activeBase+i);
            activeBase=0;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed=true;
            Pause();
            if (host!=null) host.Pressed-=OnKey;
        }
    }
}
