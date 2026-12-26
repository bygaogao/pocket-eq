using System;
using System.Linq;

namespace PocketEQ
{
    internal sealed class Commands
    {
        internal Action Hide, Show, ShowDevices, CloseDevices, Settings, Keyboard, Power, ChooseSlot, Tune, Share, Exit, ToggleWidget, Back, PreferencesChanged;
        internal Action<string> Warning;
        internal Action Paste;
        internal Action<int> Rename;
        internal Action<ShortcutScheme> SetShortcuts;
        internal Action<string> Control;
    }

    // A single vocabulary for the panel, tray, bar, and screen-reader announcements.
    internal sealed class StateText
    {
        internal readonly DeviceSession Live;
        internal readonly Prefs Prefs;
        internal Shortcuts Hotkeys;
        internal string Notice = "", Tone = "Ok";
        internal bool JustConfirmed { get; private set; }
        internal string LocalIssue = "", SettingsIssue = "";
        Feedback lastFeedback;
        Request lastAction;
        internal StateText(DeviceSession live, Prefs prefs)
        {
            Live = live;
            Prefs = prefs;
        }
        internal string Key { get { return Live.Key; } }
        internal int Mode { get { return Live.Current.Active; } }
        internal bool Ready { get { return Live.Status == Connection.Ready; } }
        internal bool Unknown { get { return Live.Uncertain != null && !Live.Reading; } }
        internal bool Busy { get { return Live.Status == Connection.Busy; } }
        internal bool OfflineTools { get { return !Live.Reading && !Unknown &&
            (Live.Status==Connection.Offline || Live.Status==Connection.Choose); } }
        internal string Alias(int slot) { return Prefs.Name(Key,slot); }
        internal string Name(int slot)
        {
            string s = Alias(slot);
            return s.Length == 0 ? Lang.T("档位 ") + slot : s;
        }
        internal string ModeName(int n)
        {
            if (n == 0) return Lang.T("直通");
            if (n == 4) return Lang.T("外部配置");
            if (n < 0 || n > 4) return Lang.T("状态未知");
            return Alias(n).Length == 0 ? "EQ" + n : Lang.F("「{0}」EQ{1}",Alias(n),n);
        }
        internal string UnitName(Unit u)
        {
            if (u == null) return Lang.T("未连接");
            var ids = Live.Current.Found.Select(d => d.Key);
            if (Live.Selected != null) ids = ids.Concat(new[] { Key });
            int n = 5;
            while (n < u.Key.Length && ids.Any(k => k != u.Key && k.StartsWith(u.Key.Substring(0,n),StringComparison.Ordinal))) n++;
            return "DX1 II · " + u.Key.Substring(0,n);
        }
        internal string UnitLabel
        {
            get
            {
                return Live.Selected == null && Live.Current.Choose ? Lang.T("选择设备") : UnitName(Live.Selected);
            }
        }
        internal string DeviceButtonLabel
        {
            get
            {
                return Live.Online && Live.Current.Found.Count == 1 ? "DX1 II" : UnitLabel;
            }
        }
        internal string Change(Request r)
        {
            if (r == null) return Lang.T("读取状态");
            return r.Destination == 0 ? Lang.T("关闭均衡") : r.From == 0 ? Lang.T("开启均衡") : Lang.T("切到") + ModeName(r.Destination);
        }
        internal string State
        {
            get
            {
                if (Live.Reading) return Lang.T("正在读取耳放状态…");
                if (Live.Pending != null) return Lang.T("等待耳放确认…");
                switch (Live.Status)
                {
                    case Connection.Ready: return Mode == 0 ? Lang.T("均衡已关闭 · 直通") : Mode == 4 ? Lang.T("均衡开启 · 外部配置") : Lang.T("均衡开启");
                    case Connection.Choose: return Lang.T("请选择要控制的耳放");
                    case Connection.Unknown: return Lang.T("结果未知");
                    case Connection.Busy: return Unknown ? Lang.T("被占用 · 结果未知") : Lang.T("被占用");
                    case Connection.Failed: return Lang.T("读取失败");
                    case Connection.Waiting: case Connection.Recovery: return Lang.T("已断开 · 结果未知");
                    default: return Live.Selected == null ? Lang.T("还没有连接耳放") : Lang.T("已断开");
                }
            }
        }
        internal string DisabledReason
        {
            get
            {
                if (Live.Reading) return Lang.T("读取中");
                if (Live.Pending != null) return Lang.T("等待确认");
                if (Unknown) return Lang.T("结果未知");
                if (Busy) return Lang.T("被占用");
                if (Ready && Mode == 0) return Lang.T("均衡已关闭");
                if (Live.Status == Connection.Failed) return Lang.T("读取失败");
                if (Live.Status == Connection.Choose) return Lang.T("选择设备");
                return Live.Selected == null ? Lang.T("未连接") : Lang.T("已断开");
            }
        }
        internal string Icon
        {
            get
            {
                if (Live.Pending != null || Live.Reading) return "pending";
                if (Unknown || Busy || Live.Status == Connection.Failed) return "unknown";
                if (!Ready) return "offline";
                if (Mode == 0) return "bypass";
                return Mode >= 1 && Mode <= 3 ? "eq" + Mode : "normal";
            }
        }
        internal string Dot
        {
            get
            {
                if (Icon == "pending" || Busy) return "WarnLine";
                if (Icon == "unknown") return "Unknown";
                return Ready && Mode > 0 ? "Ok" : "Text3";
            }
        }
        internal string Tooltip
        {
            get
            {
                string info = Live.Pending != null ? Change(Live.Pending) + Lang.T(" · 等待确认") :
                    Live.CanSelect ? ModeName(Mode) : State;
                return Lang.T("音色盘 · ") + info + (Key == "" ? "" : " · " + UnitLabel);
            }
        }
        internal void RefreshLanguage()
        {
            FeedbackText(lastFeedback,lastAction);
        }

        internal void FeedbackText(Feedback kind, Request r)
        {
            lastFeedback=kind;
            lastAction=r;
            string now = ModeName(Mode);
            Tone = "Ok";
            Notice = "";
            JustConfirmed = kind == Feedback.Confirmed && Mode > 0;
            switch (kind)
            {
                case Feedback.Confirmed:
                    if (Mode == 0)
                    {
                        Tone = "Warn";
                        Notice = Lang.T("已直通。若音量过大，请调低耳放音量。");
                    }
                    else Notice = r.From == 0 ? Lang.T("均衡已开启  ·  ")+now : Lang.T("已生效  ·  ")+now;
                    break;
                case Feedback.AlreadyThere:
                    Notice = Lang.F("耳放已在{0}，未重复操作。",now);
                    break;
                case Feedback.Different:
                    Tone = "Warn";
                    Notice = Lang.F("未能{0}。当前为{1}，没有重发。",Change(r),now);
                    break;
                case Feedback.Observed:
                    Notice = Mode == 4 ? "" : Lang.T("当前  ·  ") + now;
                    break;
                case Feedback.Recovered:
                    Tone = r.Destination == Mode ? "Ok" : "Warn";
                    Notice = Lang.F("已读回{0}，没有重发。",now);
                    break;
                case Feedback.Blocked:
                    Tone = "Warn";
                    Notice = Lang.T("设备状态已变化，未发送切换指令。");
                    break;
            }
        }
    }
}
