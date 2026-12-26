using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace PocketEQ
{
    // TXT and public references are distinct inputs. Mixing them could suggest a fabricated response.
    internal sealed class ShareData
    {
        internal readonly PeqFile Peq;
        internal readonly OfficialShare Entry;
        internal readonly string Name;
        internal readonly bool HasFileName;
        internal bool IsPreset { get { return Peq != null; } }
        internal bool IsLink { get { return Entry != null && Entry.Link.Length != 0; } }
        internal string Raw { get { return IsPreset ? Peq.ToText() : IsLink ? Entry.Link : Entry.Code; } }

        internal ShareData(OfficialShare reference)
        {
            if (!reference.Valid) throw new FormatException(reference.Error);
            Entry = reference;
            Name = IsLink ? Lang.T("官方分享链接") : Lang.T("官方分享码");
        }

        internal ShareData(PeqFile source,string title)
        {
            Peq = PeqFile.Parse(source.ToText());
            Name = string.IsNullOrWhiteSpace(title) ? Lang.T("未命名") : title.Trim();
        }

        internal ShareData(PresetSource input, bool txtOnly = false)
        {
            var value = (input.Text ?? "").Trim();
            if (value.Length == 0) throw new FormatException(Lang.T("请选取文件，或粘贴参数、分享码或链接。"));
            if (txtOnly || input.FileText || PeqFile.LooksLike(value))
            {
                Peq = PeqFile.Parse(value);
                string file = (input.Name ?? "").Trim();
                bool fromExport=false;
                foreach (var prefix in new[] { Product.ShortName+"-", Product.Brand+"-", "B面-", "Pocket EQ - " })
                {
                    if (!file.StartsWith(prefix,StringComparison.Ordinal)) continue;
                    fromExport=true;
                    file = file.Substring(prefix.Length).Trim();
                    break;
                }
                if (file.EndsWith("-卡片",StringComparison.Ordinal)) file = file.Substring(0,file.Length-3);
                else if (fromExport && file.EndsWith("-Card",StringComparison.Ordinal)) file=file.Substring(0,file.Length-5);
                if (Prefs.TextLength(file) > 24) file = new StringInfo(file).SubstringByTextElements(0,24);
                HasFileName=file.Length!=0;
                Name = HasFileName ? file : Lang.T("收到的预设");
                return;
            }
            Entry = OfficialShare.Parse(value);
            if (!Entry.Valid) throw new FormatException(Entry.Error);
            Name = IsLink ? Lang.T("官方分享链接") : Lang.T("官方分享码");
        }
    }

    internal enum SharePage { File, Official, Receive }

    // The share center has no device or session reference. Its only external operations are user-initiated.
    internal sealed partial class ShareCenter
    {
        readonly IDesktop desktop;
        readonly Theme theme;
        readonly Action dismiss;
        readonly DispatcherTimer previewDelay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(135) };
        readonly Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
        internal readonly Surface Sheet;
        internal event Action<ShareData,string> EditRequested;
        Action<string,string> returnCaption;
        internal SharePage Page { get; private set; }
        internal bool Open { get; private set; }
        internal bool Loading { get; private set; }
        int generation;
        bool chat, showInstructions, allBands;
        string title = "", note = "", officialInput = "", receiveInput = "";
        string failure = "";
        ShareData outgoing, reference, received;
        BitmapSource card, compressed, failureImage;
        TextBlock status;
        Image preview;
        ScrollViewer scroller;
        Button save, copy, chatButton;

        internal ShareCenter(Theme style, IDesktop system, Action close)
        {
            theme = style;
            desktop = system;
            dismiss = close;
            Sheet = new Surface(SurfaceKind.Share,theme,624,Product.Name + " · 分享中心");
            previewDelay.Tick += (s,e) => { previewDelay.Stop(); RenderPreview(); };
            Sheet.View.PreviewKeyDown += Keys;
            DropTarget(Sheet.View);
        }

        internal void Show()
        {
            Open = true;
            Draw();
        }

        internal void FromTuner(ShareData copy,string memo,Action<string,string> caption)
        {
            Interrupt();
            Open=true;
            Page=SharePage.File;
            ClearResult();
            outgoing=copy;
            title=copy.Name;
            note=memo;
            returnCaption=caption;
            Draw();
        }

        void FinishCard()
        {
            if (returnCaption==null) return;
            returnCaption(title,note);
            returnCaption=null;
        }

        void Edit(ShareData input,string memo)
        {
            if (Open && !Loading && input!=null && input.IsPreset && EditRequested!=null)
                EditRequested(input,memo);
        }

        internal void Close()
        {
            FinishCard();
            Open = false;
            Interrupt();
        }

        void Interrupt()
        {
            previewDelay.Stop();
            generation++;
            Loading = false;
        }

        internal void Navigate(SharePage page)
        {
            Interrupt();
            Page = page;
            showInstructions = false;
            chat = false;
            failure = "";
            failureImage = null;
            Draw();
        }

        void Keys(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                dismiss();
            }
            else if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control)
            {
                var focused = Keyboard.FocusedElement as TextBox;
                if (focused == null || Ui.Id(focused) == "receive-input")
                {
                    e.Handled = true;
                    Paste();
                }
            }
        }

        internal void DropTarget(Window view)
        {
            view.AllowDrop = true;
            view.PreviewDragOver += (s,e) =>
            {
                if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
                e.Effects = DragDropEffects.Copy;
                e.Handled = true;
            };
            view.PreviewDrop += (s,e) =>
            {
                if (!Open || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
                e.Handled = true;
                DropFiles(e.Data.GetData(DataFormats.FileDrop) as string[]);
            };
        }

        internal void DropFiles(string[] files)
        {
            if (!Open) return;
            if (files == null || files.Length != 1 || string.IsNullOrWhiteSpace(files[0]))
            {
                RejectReplacement(Lang.T("请一次放入一个文件。"));
                return;
            }
            FileInput(files[0]);
        }

        void Info(string message,bool warning=false)
        {
            if (status == null) return;
            status.Text = message;
            Ui.Colorize(status,TextBlock.ForegroundProperty,warning ? "Danger" : "Ok");
            status.Visibility = message == "" ? Visibility.Collapsed : Visibility.Visible;
            if (Open) Sheet.Fit();
            System.Windows.Automation.AutomationProperties.SetName(status,message);
            if (status.IsLoaded)
            {
                var peer = System.Windows.Automation.Peers.UIElementAutomationPeer.FromElement(status)
                    ?? System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(status);
                if (peer != null) peer.RaiseAutomationEvent(System.Windows.Automation.Peers.AutomationEvents.LiveRegionChanged);
            }
        }

        void Pick()
        {
            if (Loading) return;
            try
            {
                string file = desktop.Browse();
                if (file != null) FileInput(file);
            }
            catch (Exception) { RejectReplacement(Lang.T("无法打开文件选择器，请拖入文件。")); }
        }

        internal void FileInput(string file)
        {
            if (ShareImage.SupportedImage(file) && Page != SharePage.Receive) Navigate(SharePage.Receive);
            if (Page == SharePage.Official) Navigate(SharePage.File);
            bool isTxt = string.Equals(Path.GetExtension(file),".txt",StringComparison.OrdinalIgnoreCase);
            Read(() => PresetSource.Load(file),isTxt,file);
        }

        internal void Paste()
        {
            if (Loading) return;
            try { Read(desktop.Paste()); }
            catch (Exception) { RejectReplacement(Lang.T("剪贴板暂不可用。请直接选择文件或手动粘贴。")); }
        }

        void BeginReplacement(bool keepTyped)
        {
            Interrupt();
            if (Page == SharePage.Official) officialInput = "";
            if (Page == SharePage.Receive && !keepTyped) receiveInput = "";
            ClearResult();
        }

        // A failed replacement must retire both the visible draft and any in-flight read.
        // Cancelling the file picker never starts a replacement.
        void RejectReplacement(string message)
        {
            BeginReplacement(false);
            failure = message;
            Draw();
        }

        void Read(Func<PresetSource> fetch,bool txtOnly=false,string filename=null,bool keepTyped=false)
        {
            if (!Open) return;
            BeginReplacement(keepTyped);
            int id = generation;
            Loading = true;
            Draw();
            Task.Run(() =>
            {
                ShareData value = null;
                string message = null;
                BitmapSource thumbnail = null;
                try { value = new ShareData(fetch(),txtOnly); }
                catch (Exception ex)
                {
                    message = ex is FormatException ? ex.Message :
                        IsComponentFailure(ex) ? MissingComponent : Lang.T("无法读取这份内容，请改用原图或 TXT。");
                    if (filename != null && ShareImage.SupportedImage(filename))
                    {
                        try { thumbnail = ShareImage.Thumbnail(filename); } catch (Exception) { }
                    }
                }
                if (!dispatcher.HasShutdownStarted) dispatcher.BeginInvoke(new Action(() =>
                {
                    if (id != generation || !Open) return;
                    Loading = false;
                    if (value == null) { Fail(message,thumbnail); return; }
                    Accept(value);
                }));
            });
        }

        void ClearResult()
        {
            failure = "";
            failureImage = null;
            chat = showInstructions = allBands = false;
            if (Page == SharePage.Receive) received = null;
            else if (Page == SharePage.File) { FinishCard(); outgoing = null; }
            else reference = null;
            card = compressed = null;
        }

        void Fail(string message,BitmapSource image = null)
        {
            ClearResult();
            failure = message ?? Lang.T("请检查输入。");
            failureImage = image;
            Draw();
        }

        void Accept(ShareData input)
        {
            ClearResult();
            if (Page == SharePage.Receive)
            {
                received = input;
                receiveInput = "";
            }
            else if (input.IsPreset)
            {
                Page = SharePage.File;
                outgoing = input;
                title = input.HasFileName ? input.Name : Lang.T("我的预设");
                note = "";
            }
            else
            {
                Page = SharePage.Official;
                reference = input;
                officialInput = input.Raw;
            }
            Draw();
        }

        void ParseReceive()
        {
            string raw = receiveInput;
            Read(() => new PresetSource("",raw),keepTyped:true);
        }

        void CopyText(string value)
        {
            try { desktop.Copy(value); Info(Lang.T("已复制。")); }
            catch (Exception) { Info(Lang.T("剪贴板暂不可用，请重试。"),true); }
        }

        void CopyImage()
        {
            if (card == null) return;
            try { desktop.CopyPicture(card); Info(Lang.T("已复制图片")); }
            catch (Exception) { Info(Lang.T("复制失败。可以直接保存原图。"),true); }
        }

        void Save(string name, PeqFile data = null)
        {
            if (data == null && card == null) return;
            try
            {
                bool txt = data != null;
                byte[] bytes = txt ? Encoding.ASCII.GetBytes(data.ToText()) : Poster.Encode(card);
                if (desktop.SaveFile(name,txt ? "txt" : "png",bytes))
                    Info(txt ? Lang.T("已保存 TXT") : Lang.T("已保存 PNG"));
            }
            catch (Exception) { Info(Lang.T("保存失败，请检查文件名和目标文件夹。"),true); }
        }

        void Launch(string path)
        {
            try { desktop.Open(path); }
            catch (Exception) { Info(Lang.T("浏览器未能打开，请检查默认应用。"),true); }
        }

        void OpenOfficial(ShareData data)
        {
            if (data.IsPreset || data.IsLink) { Launch(data.IsPreset ? Product.Home : data.Entry.Link); return; }
            try { desktop.Copy(data.Entry.Code); }
            catch (Exception) { Info(Lang.T("复制失败。请手动复制分享码。"),true); return; }
            Info(Lang.T("已复制 8 位分享码，在 TOPPING Home 里选择「分享码导入」。"));
            Launch(Product.Home);
        }

        void SchedulePreview()
        {
            previewDelay.Stop();
            failure = "";
            SetCard(null);
            Info("");
            if (Page == SharePage.Official)
            {
                reference = null;
                if (officialInput.Trim().Length == 0) return;
                var share = OfficialShare.Parse(officialInput);
                if (!share.Valid) { Info(share.Error,true); return; }
                reference = new ShareData(share);
            }
            previewDelay.Start();
        }

        void SetCard(BitmapSource bitmap)
        {
            card = bitmap;
            compressed = null;
            if (preview != null) preview.Source = bitmap;
            foreach (var b in new[]{save,copy,chatButton}) if (b != null) b.IsEnabled = bitmap != null;
            if (chatPreview != null)
            {
                if (bitmap != null) compressed = ShareImage.ChatCopy(bitmap);
                chatPreview.Source = compressed;
                chatCaption.Text = string.IsNullOrWhiteSpace(title) ? Lang.T("未命名预设") : title.Trim();
                if (note.Trim().Length > 0) chatCaption.Text += " · " + note.Trim();
            }
        }

        static string MissingComponent { get { return Lang.T("二维码组件不可用，请完整解压程序包。"); } }

        static bool IsComponentFailure(Exception ex)
        {
            return ex is FileLoadException || ex is BadImageFormatException || ex is TypeLoadException ||
                (ex is FileNotFoundException && ex.Message.IndexOf("zxing",StringComparison.OrdinalIgnoreCase)>=0);
        }

        static string PreviewProblem(Exception ex)
        {
            return IsComponentFailure(ex) ? MissingComponent : Lang.T("无法生成卡片预览，请检查分享码或 TXT。");
        }

        void RenderPreview()
        {
            if (Page == SharePage.Receive || !Open) return;
            var input = Page == SharePage.File ? outgoing : reference;
            if (input == null) { SetCard(null); return; }
            try
            {
                SetCard(new Poster(theme.Common).Render(title,note,input.Entry,input.Peq));
            }
            catch (Exception ex) { SetCard(null); Info(PreviewProblem(ex),true); }
        }
    }
}
