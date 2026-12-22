using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PocketEQ
{
    internal sealed class ShareDraft
    {
        internal string Title = "", Raw = "";
        internal PeqFile Peq;
        internal OfficialShare Entry
        {
            get
            {
                return OfficialShare.Parse(Raw);
            }
        }

        internal string Name
        {
            get
            {
                return string.IsNullOrWhiteSpace(Title) ? "DX1 II" : Title.Trim();
            }
        }

        internal bool Ready
        {
            get
            {
                return Raw.Trim().Length == 0 ? Peq != null : Entry.Valid;
            }
        }

        internal string CopyText()
        {
            var entry = Entry;
            if (entry.Valid)
                return entry.Message(Name);
            if (Peq == null)
                throw new InvalidOperationException();
            return Peq.ToText();
        }

        internal void Set(PresetSource input)
        {
            string text = (input.Text ?? "").Trim();
            if (text == "")
                throw new FormatException("请先复制分享码、链接或卡片");
            if (PeqFile.LooksLike(text))
            {
                var preset = PeqFile.Parse(text);
                Peq = preset;
                if (!string.IsNullOrWhiteSpace(input.Name))
                {
                    string clean = input.Name.Replace("Pocket EQ - ", "").Trim();
                    Title = clean.Length > 30 ? clean.Substring(0, 30) : clean;
                }

                if (!Entry.Valid)
                    Raw = "";
            }
            else
            {
                var decoded = OfficialShare.Parse(text);
                if (!decoded.Valid)
                    throw new FormatException(decoded.Error);
                Raw = text;
            }
        }
    }

    internal sealed partial class Presenter
    {
        readonly ShareDraft outgoing = new ShareDraft(), incoming = new ShareDraft();
        ShareDraft Editor
        {
            get
            {
                return (page == Page.Receive || page == Page.Card && backPage == Page.Receive) ? incoming : outgoing;
            }
        }

        BitmapSource card;
        TextBox rawBox;
        Button submit;
        TextBlock details;
        bool loading;
        int importGeneration;
        string note = "", draftKey = "";
        bool noteWarning;
        void Message(string text, bool warning = false)
        {
            note = text;
            noteWarning = warning;
            Render();
        }

        void HookDrop()
        {
            W.AllowDrop = true;
            W.PreviewDragOver += (s, e) =>
            {
                bool files = e.Data.GetDataPresent(DataFormats.FileDrop);
                if (!files)
                    return;
                e.Effects = DragDropEffects.Copy;
                e.Handled = true;
            };
            W.PreviewDrop += (s, e) =>
            {
                if (!e.Data.GetDataPresent(DataFormats.FileDrop))
                    return;
                e.Handled = true;
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (page != Page.Share && page != Page.Receive)
                    Go(Page.Receive);
                if (files == null || files.Length != 1)
                {
                    Message("请一次放入一个文件", true);
                    return;
                }

                LoadFile(files[0]);
            };
        }

        void ShowEditor(bool receive)
        {
            var data = Editor;
            if (!receive && state.Connected && state.Active >= 1 && state.Active <= 3 && (data.Title == "" || (!data.Ready && draftKey != state.Key + "." + state.Active)))
            {
                draftKey = state.Key + "." + state.Active;
                string alias = settings.Name(state.Key, state.Active);
                data.Title = string.IsNullOrEmpty(alias) ? "DX1 II · EQ" + state.Active : alias;
            }

            ui.ShortLink(receive ? "浏览社区" : "我的分享");
            if (!receive)
            {
                var publish = Components.ActionButton("在 TOPPING Home 发布", OpenPublish, "DataButton", Components.LinkIcon);
                publish.SetResourceReference(Button.ForegroundProperty, "Accent");
                publish.Margin = new Thickness(0, 3, 0, 0);
                ui.Rows.Children.Add(publish);
                ui.Note("在官网点击「分享到社区」，再粘贴分享码。");
                ui.Caption("卡片标题");
                var title = ui.Input("卡片标题", data.Title, 30);
                title.TextChanged += (s, e) => data.Title = title.Text;
                ui.Rows.Children.Add(title);
            }

            ui.Caption("分享码或官方链接");
            var entry = new DockPanel();
            var paste = Components.ActionButton("粘贴", PasteShare, "DataButton");
            paste.Margin = new Thickness(7, 0, 0, 0);
            paste.Width = 58;
            DockPanel.SetDock(paste, Dock.Right);
            entry.Children.Add(paste);
            rawBox = ui.Input("分享码或官方链接", data.Raw.Replace("\r", " ").Replace("\n", " "), 4096);
            rawBox.TextChanged += (s, e) =>
            {
                data.Raw = rawBox.Text;
                note = "";
                if (receive && data.Raw.Length > 0)
                {
                    data.Peq = null;
                    data.Title = "";
                }

                UpdateDraft();
                Render();
            };
            rawBox.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter && submit != null && submit.IsEnabled)
                {
                    e.Handled = true;
                    ContinueDraft();
                }

                if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control)
                {
                    e.Handled = true;
                    PasteShare();
                }
            };
            entry.Children.Add(rawBox);
            ui.Rows.Children.Add(entry);
            details = Components.Line("", "Muted", 12);
            details.Margin = new Thickness(3, 6, 3, 3);
            details.TextWrapping = TextWrapping.Wrap;
            details.LineHeight = 18;
            ui.Rows.Children.Add(details);
            var file = Components.ActionButton("选取图片或 TXT", BrowseShare, "DataButton", Components.FolderIcon);
            var clear = Components.ActionButton("清空", ClearDraft, "Base");
            clear.HorizontalContentAlignment = HorizontalAlignment.Center;
            clear.Width = 58;
            clear.Margin = new Thickness(7, 0, 0, 0);
            var files = new DockPanel
            {
                Margin = new Thickness(0, 4, 0, 0)
            };
            DockPanel.SetDock(clear, Dock.Right);
            files.Children.Add(clear);
            files.Children.Add(file);
            ui.Rows.Children.Add(files);
            submit = ui.Primary(receive ? "在官方页面导入" : "生成分享卡片", ContinueDraft);
            UpdateDraft();
        }

        void ClearDraft()
        {
            var draft = Editor;
            draft.Raw = "";
            draft.Peq = null;
            draft.Title = "";
            Go(page, backPage);
        }

        void UpdateDraft()
        {
            if (submit == null || details == null)
                return;
            var draft = Editor;
            var entry = draft.Entry;
            bool receiving = page == Page.Receive;
            var file = draft.Peq;
            bool mismatch = draft.Raw.Trim() != "" && !entry.Valid;
            string label = !receiving ? "生成分享卡片" : file != null ? "预览 EQ 参数" : entry.Link != "" ? "打开官方分享" : "复制分享码并打开官网";
            submit.Content = Components.WithGlyph(label, receiving && file == null ? Components.LinkIcon : Components.PhotoIcon);
            AutomationProperties.SetName(submit, label);
            submit.IsEnabled = !loading && draft.Ready;
            string summary = "可拖入分享卡片或 PEQ 文本文件。";
            if (mismatch)
                summary = entry.Error;
            else if (entry.Valid)
            {
                summary = entry.Code != "" ? "已识别分享码  " + entry.Code : "已识别 TOPPING Home 链接";
                if (receiving && entry.Link == "")
                    summary += "\n在官网选择「导入 → 分享码导入」。";
            }

            if (file != null && !mismatch)
            {
                string f = file.Count + " 段  ·  前级 " + file.Preamp.ToString("0.##", CultureInfo.InvariantCulture) + " dB";
                summary = entry.Valid ? summary + "\n附加曲线  ·  " + f : "已读取 PEQ  ·  " + f;
            }

            details.Text = loading ? "正在读取…" : summary;
            details.SetResourceReference(TextBlock.ForegroundProperty, mismatch ? "Warn" : entry.Valid || file != null ? "Secondary" : "Muted");
        }

        void OpenPublish()
        {
            Launch(Product.Home);
        }

        void ContinueDraft()
        {
            if (!Editor.Ready || loading)
                return;
            if (page == Page.Share || Editor.Peq != null)
            {
                try
                {
                    card = new Poster(skin).Render(Editor.Name, Editor.Entry, Editor.Peq);
                    Go(Page.Card, page);
                }
                catch (Exception)
                {
                    Message("无法生成卡片，请检查分享内容", true);
                }
            }
            else
                OpenOfficial(Editor.Entry);
        }

        void OpenOfficial(OfficialShare entry)
        {
            if (!entry.Valid)
                return;
            if (entry.Link == "")
            {
                try
                {
                    desktop.Copy(entry.Code);
                }
                catch
                {
                    Message("复制失败，请重新尝试", true);
                    return;
                }

                Message("分享码已复制");
            }

            Launch(entry.Target);
        }

        void BrowseShare()
        {
            if (loading)
                return;
            try
            {
                string file = desktop.Browse();
                if (file != null)
                    LoadFile(file);
            }
            catch (Exception)
            {
                Message("无法打开文件选择器", true);
            }
        }

        void LoadFile(string file)
        {
            ReadShare(() => PresetSource.Load(file));
        }

        void PasteShare()
        {
            if (loading)
                return;
            try
            {
                ReadShare(desktop.Paste());
            }
            catch (Exception)
            {
                Message("无法读取剪贴板，请重试", true);
            }
        }

        async void ReadShare(Func<PresetSource> action)
        {
            if (loading)
                return;
            int id = ++importGeneration;
            loading = true;
            UpdateDraft();
            try
            {
                var input = await Task.Run(action);
                if (id != importGeneration || closed)
                    return;
                ApplyInput(input);
            }
            catch (Exception ex)
            {
                if (id != importGeneration || closed)
                    return;
                string error = ex.GetType() == typeof(FormatException) ? ex.Message : "无法读取，请使用原图或导出的 TXT 文件";
                // A failed import must not leave the previous incoming draft active.
                if (page == Page.Receive)
                    ClearDraft();
                Message(error, true);
            }
            finally
            {
                if (id == importGeneration && !closed)
                {
                    loading = false;
                    UpdateDraft();
                    Render();
                }
            }
        }

        internal void ApplyInput(PresetSource input)
        {
            if (page != Page.Receive && page != Page.Share)
                Go(Page.Receive);
            var data = Editor;
            if (page == Page.Receive)
            {
                var fresh = new ShareDraft();
                fresh.Set(input);
                data.Raw = fresh.Raw;
                data.Title = fresh.Title;
                data.Peq = fresh.Peq;
            }
            else
                data.Set(input);
            Go(page, backPage);
        }

        void ShowCard()
        {
            var draft = Editor;
            if (card == null || !draft.Ready)
            {
                Go(Page.Share);
                return;
            }

            var image = new Image
            {
                Source = card,
                Stretch = Stretch.Uniform,
                Width = 300,
                Height = card.PixelHeight * 300.0 / card.PixelWidth,
                Margin = new Thickness(0, 3, 0, 4)
            };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            AutomationProperties.SetName(image, "EQ 分享卡片 " + draft.Name);
            ui.Rows.Children.Add(image);
            var copy = Components.ActionButton("复制图片", () => CopyShare(true), "Primary", Components.CopyIcon);
            var save = Components.ActionButton("保存图片", () => SaveShare(false), "DataButton", Components.ImportIcon);
            ui.Rows.Children.Add(Components.Pair(copy, save, 5));
            if (draft.Peq != null)
            {
                ui.Rows.Children.Add(Components.Pair(Components.ActionButton(draft.Entry.Valid ? "复制文案" : "复制参数", () => CopyShare(false)), Components.ActionButton("另存 TXT", () => SaveShare(true)), 6));
                ui.ShortLink("官方导入");
                if (draft.Entry.Valid)
                    ui.Note("二维码指向官方分享，曲线来自所选 TXT。");
                if (draft.Peq.Curve(800).Max() > 0.05)
                {
                    note = "曲线高于 0 dB，导入前请检查前级增益。";
                    noteWarning = true;
                }
            }
            else
            {
                ui.Choice("复制分享文案", () => CopyShare(false), "含官方入口");
            }
        }

        void CopyShare(bool asImage)
        {
            try
            {
                if (asImage)
                    desktop.CopyPicture(card);
                else
                    desktop.Copy(Editor.CopyText());
                Message(asImage ? "已复制卡片，可直接粘贴发送" : "已复制");
            }
            catch (Exception)
            {
                Message("剪贴板暂不可用，请重试", true);
            }
        }

        void SaveShare(bool asText)
        {
            try
            {
                var draft = Editor;
                byte[] bytes = asText ? Encoding.ASCII.GetBytes(draft.Peq.ToText()) : Poster.Encode(card);
                if (desktop.SaveFile(draft.Name, asText ? "txt" : "png", bytes))
                    Message(asText ? "已保存 TXT，可在官网导入" : "已保存图片");
            }
            catch (Exception)
            {
                Message("保存失败，请更换目录或检查文件名", true);
            }
        }
    }
}
