using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace PocketEQ
{
    // A working set is independent of both the editor document and device slots.
    // The source caption helps identify the file here. Only Label is exported.
    internal sealed partial class TuningCenter
    {
        sealed class ListeningItem
        {
            internal PeqFile File;
            internal string Source,Label;
        }

        readonly List<ListeningItem> tracks=new List<ListeningItem>();
        bool inSet, setIssue;
        string setMessage="";
        TextBlock setStatus;
        Button previewSet,saveSet;
        internal bool SetUnsaved { get; private set; }

        void OpenSet()
        {
            if (!Open || Loading || !inLibrary) return;
            inSet=true;
            DrawSet(false);
        }

        void BackFromSet()
        {
            if (!inSet) return;
            if (Loading) { generation++; Loading=false; }
            inSet=false;
            setMessage="";
            setIssue=false;
            DrawLibrary(false);
            Workspace.Focus("library-set");
        }

        void SetKeys(KeyEventArgs e)
        {
            if (e.Key==Key.Escape) { e.Handled=true; BackFromSet(); return; }
            if (Keyboard.Modifiers!=ModifierKeys.Control || e.IsRepeat || Loading) return;
            switch (e.Key)
            {
                case Key.O: BrowseForSet(); break;
                case Key.S: RenderSet(true); break;
                case Key.Enter: RenderSet(false); break;
                default: return;
            }
            e.Handled=true;
        }

        void BrowseForSet()
        {
            if (!inSet || Loading || tracks.Count>=3) return;
            try
            {
                var paths=desktop.BrowseSet();
                if (paths!=null) AddFilesToSet(paths);
            }
            catch (Exception) { SetFeedback(Lang.T("无法打开文件，请拖入 TXT。"),true); }
        }

        void AddDraftToSet()
        {
            if (!inSet || Loading || !draft.CanExport || tracks.Count>=3) return;
            AddTracks(new[]{new ListeningItem {File=draft.Export()}});
        }

        void AddFilesToSet(string[] paths)
        {
            if (!inSet || Loading || paths==null || paths.Length==0) return;
            if (paths.Length>3-tracks.Count)
            {
                SetFeedback(Lang.T("最多添加 3 档。"),true);
                return;
            }
            int ticket=++generation;
            Loading=true;
            DrawSet(true);
            Task.Run(()=>{
                var batch=new List<ListeningItem>();
                string error="";
                try
                {
                    foreach(string path in paths)
                    {
                        var file=new ShareData(PresetSource.Load(path));
                        if (!file.IsPreset) throw new FormatException(Lang.T("分享码与链接请在分享中心打开。"));
                        batch.Add(new ListeningItem { File=file.Peq,Source=Path.GetFileName(path) });
                    }
                }
                catch (FormatException ex) { error=ex.Message; }
                catch (Exception) { error=Lang.T("无法读取文件，请使用原图或 TXT。"); }
                if (dispatcher.HasShutdownStarted) return;
                dispatcher.BeginInvoke(new Action(()=>{
                    if (ticket!=generation || !Open || !inSet) return;
                    Loading=false;
                    if (error.Length>0)
                    {
                        DrawSet(false);
                        SetFeedback(Lang.F("第 {0} 份读取失败，本次未添加。",batch.Count+1)+error,true);
                    }
                    else AddTracks(batch);
                }));
            });
        }

        void AddTracks(IEnumerable<ListeningItem> files)
        {
            int first=tracks.Count+1;
            foreach(var source in files)
            {
                string label=Enumerable.Range(1,3).Select(n=>Lang.F("预设 {0}",n))
                    .First(s=>tracks.All(t=>!string.Equals(t.Label.Trim(),s,StringComparison.OrdinalIgnoreCase)));
                source.Label=label;
                tracks.Add(source);
            }
            SetChanged(first);
        }

        void ShiftTrack(int index,int delta)
        {
            if (!inSet || Loading || index<0 || index>=tracks.Count) return;
            int next=index+delta;
            if (next<0 || next>=tracks.Count) return;
            var item=tracks[index];
            tracks.RemoveAt(index);
            if (delta!=0) tracks.Insert(next,item);
            SetChanged(Math.Min(next+1,tracks.Count));
        }

        void SetChanged(int focus)
        {
            SetUnsaved=tracks.Count!=0;
            setIssue=false;
            setMessage="";
            DrawSet(false);
            Workspace.Focus(focus==0 ? "set-browse" : "set-title-"+focus);
        }

        string[] DisplayNames() { return tracks.Select(t=>t.Label).ToArray(); }

        void SetFeedback(string message="",bool issue=false)
        {
            setMessage=message;
            setIssue=issue;
            string invalid=ListeningPage.LabelError(DisplayNames(),Lang.English);
            saveSet.IsEnabled=previewSet.IsEnabled=!Loading && tracks.Count!=0 && invalid=="";
            if (Loading) message=Lang.T("正在读取…");
            else if (invalid!="" && !issue) { issue=true; message=invalid; }
            setStatus.Text=message;
            setStatus.ToolTip=message.Length==0 ? null : message;
            AutomationProperties.SetName(setStatus,message);
            Ui.Colorize(setStatus,TextBlock.ForegroundProperty,issue?"Danger":"Text2");
            Workspace.Fit();
        }

        void RenderSet(bool savePage)
        {
            if (!Open || !inSet || Loading || !saveSet.IsEnabled) return;
            try
            {
                var page=new ListeningPage(tracks.Select(t=>t.File).ToArray(),DisplayNames(),Lang.English);
                if (savePage)
                {
                    if (!desktop.SaveFile(Lang.T("组合试听"),"html",page.Render())) return;
                    SetUnsaved=false;
                    SetFeedback(Lang.T("已保存独立试听页"));
                }
                else
                {
                    desktop.Listen(page);
                    SetFeedback(Lang.T("已打开本机试听页"));
                }
            }
            catch (Exception)
            {
                SetFeedback(savePage ? Lang.T("保存失败，请换个位置重试。") :
                    Lang.T("无法打开试听页，请检查默认浏览器。"),true);
            }
        }

        FrameworkElement TrackRow(int index)
        {
            int slot=index+1;
            var item=tracks[index];
            var label=Ui.Input("set-title-"+slot,Lang.F("第 {0} 档显示名",slot),item.Label,96);
            label.Height=35;
            label.ToolTip=Lang.T("显示名会保存在试听页，最多 12 个字");
            label.GotKeyboardFocus+=(s,e)=>label.SelectAll();
            label.TextChanged+=(s,e)=>{
                item.Label=label.Text;
                SetUnsaved=true;
                SetFeedback();
            };
            var up=Ui.Icon("set-up-"+slot,Lang.F("上移第 {0} 档",slot),"M6 15L12 9 18 15",()=>ShiftTrack(index,-1),13);
            var down=Ui.Icon("set-down-"+slot,Lang.F("下移第 {0} 档",slot),Art.Down,()=>ShiftTrack(index,1),13);
            var remove=Ui.Icon("set-remove-"+slot,Lang.F("移除第 {0} 档",slot),Art.Close,()=>ShiftTrack(index,0),14);
            up.IsEnabled=index!=0;
            down.IsEnabled=slot<tracks.Count;
            var moves=Ui.Row(up,down,Ui.Space(remove,4));
            var source=Ui.Text(item.Source??Lang.T("草稿副本"),12,"Text2");
            source.ToolTip=source.Text;
            var level=Ui.Text(item.File.Count+Lang.T(" 段  ·  前级 ")+Poster.Signed(item.File.Preamp)+" dB",12,"Text2",true);
            var disc=Ui.Row(RecordArt.Disc(slot,Slim?30:42));
            var line=new DockPanel();
            line.Children.Add(Ui.Space(disc,0,0,Slim?9:13));
            if (!Narrow)
            {
                var summary=Ui.Stack(Ui.Center(level),Ui.Space(Shape("set-"+slot,item.File,true),0,4));
                summary.Width=172;
                DockPanel.SetDock(summary,Dock.Right);
                line.Children.Add(summary);
            }
            line.Children.Add(Ui.Stack(label,Ui.Space(source,2,4)));
            var body=Narrow ? (FrameworkElement)Ui.Stack(line,Ui.Space(Ui.Between(level,moves),0,3)) :
                Ui.Between(line,Ui.Space(moves,6));
            return Ui.Box(body,"BgRaised","Border","Card",Slim?8:12);
        }

        void DrawSet(bool preserve)
        {
            var field=preserve ? Keyboard.FocusedElement as TextBox : null;
            string focus=field==null ? "" : Ui.Id(field);
            int start=field==null ? 0 : field.SelectionStart;
            int length=field==null ? 0 : field.SelectionLength;
            double offset=preserve && scroller!=null ? scroller.VerticalOffset : 0;
            var back=Ui.Icon("set-back",Lang.T("返回预设库"),Art.Back,BackFromSet,16);
            var header=Ui.Row(back,Ui.Text(Lang.T("组合试听"),18,"Text",true),
                Ui.Space(Ui.Text(tracks.Count+" / 3",12,"Text2",true),11));
            var addFiles=Ui.Small("set-browse",Lang.T("添加文件…"),BrowseForSet);
            addFiles.ToolTip=Lang.T("打开 TXT 或分享卡片（Ctrl+O）");
            var addDraft=Ui.Small("set-draft",Lang.T("添加草稿"),AddDraftToSet);
            addFiles.IsEnabled=!Loading && tracks.Count<3;
            addDraft.IsEnabled=addFiles.IsEnabled && draft.CanExport;
            var top=Narrow ? (FrameworkElement)Ui.Stack(header,Ui.Space(Ui.Pair(addDraft,addFiles),0,6)) :
                Ui.Between(header,Ui.Row(addDraft,Ui.Space(addFiles,8)));
            var content=Ui.Stack();
            if (tracks.Count==0)
            {
                var vinyl=Ui.Row(RecordArt.Disc(1,43),Ui.Space(RecordArt.Disc(2,43),7),Ui.Space(RecordArt.Disc(3,43),7));
                vinyl.HorizontalAlignment=HorizontalAlignment.Center;
                var line=Ui.Center(Ui.Copy(Lang.T("拖入 1–3 份 TXT 或预设卡片"),14,"Text",true));
                var empty=Ui.Stack(vinyl,Ui.Space(line,0,14));
                content.Children.Add(Ui.Box(empty,"BgRaised","Border","Card",Tiny ? 12 : 35));
            }
            for(int i=0;i<tracks.Count;i++)
                content.Children.Add(Ui.Space(TrackRow(i),0,i==0?0:7));
            content.IsEnabled=!Loading;
            scroller=Ui.Scroll(content);
            previewSet=Ui.Button("set-preview",Lang.T("试听  ↗"),()=>RenderSet(false));
            previewSet.ToolTip=Lang.T("在浏览器打开本机试听页（Ctrl+Enter）");
            saveSet=Ui.Button("set-save",Lang.T("另存 HTML"),()=>RenderSet(true),"Primary");
            saveSet.ToolTip=Lang.T("保存独立试听页（Ctrl+S）");
            var actions=Ui.Pair(previewSet,saveSet);
            setStatus=Ui.Copy("",12,"Text2",true);
            Ui.Identify(setStatus,"set-status",Lang.T("状态"));
            AutomationProperties.SetLiveSetting(setStatus,AutomationLiveSetting.Polite);
            FrameworkElement bottom;
            if (Narrow) bottom=Ui.Stack(setStatus,Ui.Space(actions,0,4));
            else
            {
                actions.Width=279;
                bottom=Ui.Between(setStatus,Ui.Space(actions,12));
            }
            var layout=Ui.Column(Ui.Space(top,0,0,0,10),scroller,Ui.Space(bottom,0,10));
            string initial=Loading?"set-back":tracks.Count==0?"set-browse":"set-title-1";
            Workspace.Content(Ui.Space(layout,Slim?10:18,10,Slim?10:18,14),initial,preserve);
            SetFeedback(setMessage,setIssue);
            if (offset>0) scroller.ScrollToVerticalOffset(offset);
            if (field!=null && focus.StartsWith("set-title-"))
            {
                var box=Ui.Descendants(Workspace.Body).OfType<TextBox>().FirstOrDefault(f=>Ui.Id(f)==focus);
                if (box!=null) box.Select(start,length);
            }
        }
    }
}
