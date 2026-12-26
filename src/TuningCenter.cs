using System;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using System.Threading.Tasks;

namespace PocketEQ
{
    // This workspace deliberately has no device adapter, USB request or startup store.
    internal sealed partial class TuningCenter
    {
        readonly Theme theme;
        readonly IDesktop desktop;
        readonly Action dismiss;
        readonly Dispatcher dispatcher=Dispatcher.CurrentDispatcher;
        internal readonly Surface Workspace;
        internal event Action<ShareData,string> CardRequested;
        internal bool Open { get; private set; }
        internal bool Loading { get; private set; }
        TuningDraft draft;
        string name;
        string pendingName;
        string note="", pendingNote="";
        PeqFile pending;
        internal bool Unsaved { get { return draft!=null && draft.Dirty; } }
        internal bool Confirming { get { return pending!=null; } }
        int generation;

        internal TuningCenter(Theme style,IDesktop system,Action close,PresetLibrary presets)
        {
            theme=style;
            desktop=system;
            library=presets;
            dismiss=close;
            Workspace=new Surface(SurfaceKind.Tuning,theme,816,Product.Name+" · 调音台");
            Workspace.View.PreviewKeyDown+=Keys;
            Workspace.View.AllowDrop=true;
            Workspace.View.PreviewDragOver+=(s,e)=>{
                if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
                e.Handled=true;
                e.Effects=Loading || Confirming || Invalid || (inLibrary && !inSet) ? DragDropEffects.None : DragDropEffects.Copy;
            };
            Workspace.View.PreviewDrop+=(s,e)=>{
                if (!Open || Loading || Confirming || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
                e.Handled=true;
                DropFiles(e.Data.GetData(DataFormats.FileDrop) as string[]);
            };
        }

        static PeqFile Blank()
        {
            return PeqFile.Parse("Preamp: 0 dB\nFilter 1: ON PK Fc 1000 Hz Gain 0 dB Q 1");
        }

        internal void Show()
        {
            Open=true;
            if (draft==null) { name=Lang.T("未命名"); draft=new TuningDraft(Blank()); }
            Draw();
        }

        internal void Close()
        {
            if (plot!=null && plot.Adjusting) plot.FinishAdjustment(false);
            Open=false;
            inSet=inLibrary=false;
            pending=null;
            if (draft!=null) draft.EndGesture();
            generation++;
            Loading=false;
        }

        internal void FromShare(ShareData source,string memo)
        {
            Open=true;
            fields.Clear();
            if (draft!=null && draft.CanExport && source.Raw==draft.Export().ToText())
            {
                name=source.Name;
                note=memo;
                Draw();
            }
            else Replace(source.Name,source.Peq,memo);
        }

        internal void UpdateCaption(string title,string memo)
        {
            name=string.IsNullOrWhiteSpace(title) ? Lang.T("未命名") : title.Trim();
            note=memo;
        }

        void MakeCard()
        {
            if (!Open || Invalid || Loading || Confirming || !draft.CanExport || CardRequested==null) return;
            CardRequested(new ShareData(draft.Export(),name),note);
        }

        void Listen()
        {
            if (!Open || Invalid || Loading || Confirming || inLibrary || !draft.CanExport) return;
            try
            {
                desktop.Listen(new ListeningPage(draft.Export(),draft.Original,reference,Lang.English));
                Message(Lang.T("已打开本机试听页"));
            }
            catch (Exception) { Message(Lang.T("无法打开试听页，请检查默认浏览器。"),true); }
        }

        void Replace(string title,PeqFile peq,string memo="")
        {
            if (!Open || Confirming || Invalid) return;
            inLibrary=false;
            generation++;
            Loading=false;
            if (Unsaved)
            {
                pendingName=title;
                pendingNote=memo;
                pending=peq;
                Draw();
                return;
            }
            LoadDocument(title,peq,memo);
        }

        void LoadDocument(string title,PeqFile peq,string memo)
        {
            pending=null;
            name=title;
            note=memo;
            overlay=true;
            reference=null;
            referenceName="";
            draft=new TuningDraft(peq);
            Draw();
        }

        internal void Keep()
        {
            if (!Confirming) return;
            pending=null;
            Draw();
        }

        void Pick() { ChooseFile(false); }

        void ChooseFile(bool compare)
        {
            if (!Open || Loading || Confirming || Invalid) return;
            try
            {
                string path=desktop.Browse();
                if (path!=null) Read(()=>PresetSource.Load(path),compare);
            }
            catch (Exception)
            {
                string error=Lang.T("无法打开文件，请拖入 TXT。");
                if (inLibrary) LibraryMessage(error,true); else Message(error,true);
            }
        }

        internal void DropFiles(string[] paths)
        {
            if (inSet) { AddFilesToSet(paths); return; }
            if (!Open || Loading || Confirming || Invalid || inLibrary) return;
            if (paths==null || paths.Length!=1) { Message(Lang.T("请一次放入一个文件。"),true); return; }
            Read(()=>PresetSource.Load(paths[0]));
        }

        void Paste()
        {
            if (!Open || Loading || Confirming || Invalid) return;
            try { Read(desktop.Paste()); }
            catch (Exception) { Message(Lang.T("剪贴板暂不可用。"),true); }
        }

        void Read(Func<PresetSource> fetch,bool compare=false,string caption=null)
        {
            int ticket=++generation;
            inLibrary=false;
            draft.EndGesture();
            Loading=true;
            Draw();
            Task.Run(() => {
                ShareData data=null;
                string error="";
                try
                {
                    data=new ShareData(fetch(),caption!=null);
                    if (!data.IsPreset) error=Lang.T("分享码与链接请在分享中心打开。");
                }
                catch (FormatException ex) { error=ex.Message; }
                catch (Exception) { error=Lang.T("无法读取文件，请使用原图或 TXT。"); }
                if (dispatcher.HasShutdownStarted) return;
                dispatcher.BeginInvoke(new Action(()=>{
                    if (ticket!=generation || !Open) return;
                    Loading=false;
                    if (error.Length!=0 || data==null)
                    {
                        Draw();
                        Message(Lang.T("未替换。")+error,true);
                        return;
                    }
                    if (compare) CompareTo(caption??data.Name,data.Peq);
                    else Replace(caption??data.Name,data.Peq);
                }));
            });
        }

        bool Save()
        {
            if (!Open || Loading || Invalid || !draft.CanExport) return false;
            try
            {
                var txt=Encoding.ASCII.GetBytes(draft.Export().ToText());
                if (!desktop.SaveFile(name,"txt",txt)) return false;
                draft.MarkSaved();
                Refresh();
                Message(Lang.T("已另存 TXT"));
                return true;
            }
            catch (Exception)
            {
                if (Confirming) saveError.Visibility=Visibility.Visible;
                else Message(Lang.T("保存失败，请换个位置重试。"),true);
                return false;
            }
        }

        void Undo()
        {
            if (Invalid)
            {
                foreach (var field in fields) if (field.Invalid) field.RevertInvalid();
            }
            else draft.Undo();
            Refresh();
        }

        void Copy()
        {
            if (!Open || Loading || Invalid || !draft.CanExport) return;
            try { desktop.Copy(draft.Export().ToText()); Message(Lang.T("已复制参数")); }
            catch (Exception) { Message(Lang.T("复制失败，请另存 TXT。"),true); }
        }

        void Keys(object sender,KeyEventArgs e)
        {
            if (inSet) { SetKeys(e); return; }
            if (inLibrary)
            {
                if (e.Key==Key.Escape || (e.Key==Key.L && Keyboard.Modifiers==ModifierKeys.Control))
                {
                    e.Handled=true;
                    if (!Loading) BackFromLibrary();
                }
                else if (e.Key==Key.F && Keyboard.Modifiers==ModifierKeys.Control)
                {
                    e.Handled=true;
                    Workspace.Focus("library-search");
                }
                return;
            }
            if (plot!=null && plot.Adjusting)
            {
                if (e.Key==Key.Escape) plot.FinishAdjustment(true);
                e.Handled=true;
                return;
            }
            if (e.Key==Key.Escape)
            {
                e.Handled=true;
                if (Confirming) Keep();
                else if (Invalid) Undo();
                else dismiss();
                return;
            }
            if (Loading || Confirming || Keyboard.Modifiers!=ModifierKeys.Control || e.IsRepeat) return;
            switch (e.Key)
            {
                case Key.O: Pick(); break;
                case Key.L: OpenLibrary(); break;
                case Key.B: ChooseFile(true); break;
                case Key.Enter: Listen(); break;
                case Key.S: Save(); break;
                case Key.Z: Undo(); break;
                case Key.Y: if (!Invalid) { draft.Redo(); Refresh(); } break;
                case Key.V:
                    if (Keyboard.FocusedElement is System.Windows.Controls.TextBox) return;
                    Paste(); break;
                default: return;
            }
            e.Handled=true;
        }
    }
}
