using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PocketEQ
{
    internal sealed partial class ShareCenter
    {
        Image chatPreview;
        TextBlock chatCaption;
        internal int Layout { get { return Sheet.WidthLimit < 436 ? 2 : Sheet.WidthLimit < 574 ? 1 : 0; } }
        bool Narrow { get { return Layout!=0; } }
        bool Slim { get { return Layout==2; } }

        static FrameworkElement Actions(Button first,Button second,bool stacked)
        {
            return stacked ? (FrameworkElement)Ui.Stack(first,Ui.Space(second,0,6)) : Ui.Pair(first,second);
        }

        internal void Draw(bool restyle=false)
        {
            string old = Sheet.FocusId;
            var editor = restyle && old.Length>0 ? Keyboard.FocusedElement as TextBox : null;
            int start = editor==null ? 0 : editor.SelectionStart;
            int length = editor==null ? 0 : editor.SelectionLength;
            double offset = restyle && scroller!=null ? scroller.VerticalOffset : 0;
            preview = chatPreview = null;
            copy = save = chatButton = null;
            status = Ui.Copy("",11.5,"Ok",true);
            status.Visibility = Visibility.Collapsed;
            Ui.Identify(status,"feedback","");
            AutomationProperties.SetLiveSetting(status,AutomationLiveSetting.Polite);
            bool receiving = Page == SharePage.Receive;
            var title = Ui.Row(Ui.Mark(30),Ui.Space(Ui.Text(Lang.T("分享中心"),17,"Text",true),8,3));
            var exit = Ui.Icon("share-close",Lang.T("关闭分享中心"),Art.Close,dismiss,15);
            var tabs = Ui.Row(Tab("send-tab",Lang.T("制作卡片"),Art.Export,!receiving,() => Navigate(SharePage.File)),
                Ui.Space(Tab("receive-tab",Lang.T("接收卡片"),Art.Import,receiving,() => Navigate(SharePage.Receive)),4));
            FrameworkElement header = Narrow ? (FrameworkElement)Ui.Stack(Ui.Between(title,exit),Ui.Space(tabs,0,8))
                : Ui.Between(title,Ui.Row(tabs,Ui.Space(exit,18)));
            var head = Ui.Space(header,14,12,14,12);
            var center = Ui.Stack();
            if (!receiving)
            {
                var seg = Ui.Pair(Segment("send-txt",Lang.T("PEQ 文件"),Page == SharePage.File,SharePage.File),
                    Segment("send-official",Lang.T("官方分享码 / 链接"),Page == SharePage.Official,SharePage.Official),4);
                center.Children.Add(Ui.Space(Ui.Box(seg,"BgSunken","Border","Card",4),0,0,0,10));
                if (Page == SharePage.File) SendFile(center); else SendOfficial(center);
            }
            else if (received == null) ReceiveInput(center);
            else ReceiveResult(center);
            scroller = Ui.Scroll(Ui.Space(center,14,2,14,14));
            var bottom = Ui.Space(status,15,0,15,12);
            string focus = receiving ? received == null ? "receive-input" : "another" :
                Page == SharePage.Official ? "official-input" : outgoing == null ? "choose-txt" : "title";
            // Keep focus on the current tab for keyboard switching.
            Sheet.Content(Ui.Column(head,scroller,bottom),focus,restyle);
            if (editor != null)
            {
                var current = Ui.Descendants(Sheet.Body).OfType<TextBox>().FirstOrDefault(b=>Ui.Id(b)==old);
                if (current != null && current.Text == editor.Text) current.Select(start,length);
            }
            if (old.EndsWith("-tab",StringComparison.Ordinal) || old == "send-official" || old == "send-txt") Sheet.Focus(old);
            if (failure.Length != 0 && !receiving) Info(failure,true);
            if (Loading) Info(Lang.T("正在读取…"));
            if (!receiving)
            {
                if (Page == SharePage.Official && reference == null && officialInput.Trim() != "" && !Loading && failure.Length == 0) SchedulePreview();
                else RenderPreview();
            }
            if (restyle) scroller.ScrollToVerticalOffset(offset);
            else if (chat && !receiving) scroller.ScrollToEnd();
        }

        Button Tab(string id,string title,string glyph,bool active,Action action)
        {
            string ink = active ? "TextOnActive" : "Text2";
            var content = Ui.Row(Ui.Glyph(glyph,14,ink),Ui.Space(Ui.Text(title,13,ink,true),7));
            var tab = Ui.Button(id,title,action,"Action",content);
            tab.Tag = "Pill";
            tab.Padding = new Thickness(14,0,14,0);
            tab.Height = 36;
            if (active) tab.Background = theme.Brush("SurfaceActive");
            AutomationProperties.SetItemStatus(tab,active ? Lang.T("已选") : "");
            return tab;
        }

        Button Segment(string id,string title,bool active,SharePage next)
        {
            var label = Ui.Center(Ui.Text(title,12.5,active ? "ActionText" : "Text2",true));
            var b = Ui.Button(id,title,() => Navigate(next),"Action",label);
            b.Height = 35;
            if (active) b.Background = theme.Brush("ActionBg");
            AutomationProperties.SetItemStatus(b,active ? Lang.T("已选") : "");
            return b;
        }

        FrameworkElement FileChooser(bool accepting)
        {
            string label = accepting ? Lang.T("拖入 PNG、JPG 或 TXT") : outgoing == null ? Lang.T("拖入 PEQ 参数文件（TXT）") : outgoing.Name+".txt";
            var pick = Ui.Small(accepting ? "choose-received" : "choose-txt",accepting ? Lang.T("选择文件") : outgoing == null ? Lang.T("选择 TXT") : Lang.T("更换文件"),Pick,"Primary");
            pick.IsEnabled = !Loading;
            var entry = Ui.Stack(Ui.Text(label,13,"Text",true));
            entry.VerticalAlignment = VerticalAlignment.Center;
            entry.ToolTip = label;
            if (!accepting && outgoing != null)
                entry.Children.Add(Ui.Space(Ui.Text(outgoing.Peq.Count + Lang.T(" 段  ·  前级 ")+Poster.Signed(outgoing.Peq.Preamp)+" dB",11.5,"Text2"),0,2));
            var line = new DockPanel();
            var glyph = Ui.Box(Ui.Glyph(accepting ? Art.Image : Art.Import,17),"SurfaceHover");
            glyph.Height = glyph.Width = 36;
            line.Children.Add(Ui.Space(glyph,0,0,10));
            var paste = Ui.Small("paste-file",Lang.T("粘贴"),Paste);
            paste.IsEnabled = !Loading;
            if (Slim)
            {
                line.Children.Add(entry);
                FrameworkElement actions=accepting ? (FrameworkElement)pick : Ui.Pair(pick,paste);
                return Ui.Box(Ui.Stack(line,Ui.Space(actions,0,8)),"BgDesktopApp","BorderStrong","Card",12);
            }
            var buttons = Ui.Row(pick,accepting ? null : Ui.Space(paste,6));
            DockPanel.SetDock(buttons,Dock.Right);
            line.Children.Add(Ui.Space(buttons,8));
            line.Children.Add(entry);
            return Ui.Box(line,"BgDesktopApp","BorderStrong","Card",12);
        }

        static TextBlock Field(string label)
        {
            return Ui.Space(Ui.Text(label,11.5,"Text2",true),0,0,0,5);
        }

        static Image ImageOf(BitmapSource bitmap,double width)
        {
            var image = new Image { Source = bitmap, Width = width, Height = width*760/1200, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
            return image;
        }

        static FrameworkElement Split(FrameworkElement left, FrameworkElement right, bool narrow)
        {
            if (narrow) return Ui.Stack(left,Ui.Space(right,0,12));
            var content = new DockPanel();
            left.VerticalAlignment = VerticalAlignment.Top;
            content.Children.Add(Ui.Space(left,0,0,14));
            content.Children.Add(right);
            return content;
        }

        FrameworkElement Preview()
        {
            preview = ImageOf(null,256);
            Ui.Identify(preview,"preview",Lang.T("分享卡片预览"));
            var holder = new Grid();
            holder.Children.Add(Ui.Center(Ui.Copy(Lang.T("卡片预览"),12)));
            holder.Children.Add(preview);
            var frame = Ui.Box(holder,"BgSunken","Border","Control");
            frame.VerticalAlignment = VerticalAlignment.Top;
            frame.Width = 258;
            return frame;
        }

        FrameworkElement SendButtons(bool file)
        {
            save = Ui.Small("save-png",Lang.T("保存 PNG 卡片"),() => {
                string label = file ? (string.IsNullOrWhiteSpace(title) ? Lang.T("未命名预设") : title.Trim())+Lang.T("-卡片") :
                    reference.IsLink ? Lang.T("官方分享链接") : Lang.T("分享码-")+reference.Entry.DisplayCode;
                Save(label);
            },"Primary");
            copy = Ui.Small("copy-card",Lang.T("复制图片"),CopyImage);
            chatButton = Ui.Small(file ? "chat" : "copy-ref",file ? (chat ? Lang.T("收起预览") : Lang.T("群聊预览")) : Lang.T("复制分享码 / 链接"),() =>
            {
                if (file) {chat = !chat; Draw();}
                else if (reference != null) CopyText(reference.Raw);
            });
            save.MinHeight = copy.MinHeight = chatButton.MinHeight = 35;
            return Ui.Stack(Ui.Pair(save,copy),Ui.Space(chatButton,0,6));
        }

        void SendFile(StackPanel layer)
        {
            layer.Children.Add(FileChooser(false));
            if (outgoing == null)
            {
                var export = Ui.Small("home-export",Lang.T("从 TOPPING Home 导出  ↗"),() => Launch(Product.Home));
                export.HorizontalAlignment = HorizontalAlignment.Left;
                layer.Children.Add(Ui.Space(export,0,12));
                return;
            }
            var name = Ui.Input("title",Lang.T("卡片标题"),title,24);
            name.TextChanged += (s,e) => { title=name.Text; SchedulePreview(); };
            var memo = Ui.Input("note",Lang.T("一句话说明"),note,60);
            memo.TextChanged += (s,e) => { note=memo.Text; SchedulePreview(); };
            var form = Ui.Stack(Field(Lang.T("卡片标题")),name,Ui.Space(Field(Lang.T("备注（选填）")),0,8,0,4),memo,
                Ui.Space(SendButtons(true),0,12));
            layer.Children.Add(Ui.Space(Split(Preview(),form,Narrow),0,13));
            var tools = new UniformGrid { Columns=3,Rows=1 };
            tools.Children.Add(Ui.Space(Ui.Small("edit-outgoing",Lang.T("编辑副本"),()=>Edit(new ShareData(outgoing.Peq,title),note)),0,0,4));
            tools.Children.Add(Ui.Space(Ui.Small("send-copy-txt",Lang.T("复制参数"),() => CopyText(outgoing.Raw)),4,0,4));
            tools.Children.Add(Ui.Space(Ui.Small("send-save-txt",Lang.T("另存 TXT"),() => Save(string.IsNullOrWhiteSpace(title) ? Lang.T("我的预设") : title.Trim(),outgoing.Peq)),4));
            layer.Children.Add(Ui.Space(tools,0,9));
            if (new PeqResponse(outgoing.Peq).FullPeak > .00001)
                layer.Children.Add(Ui.Space(Ui.Copy(Lang.T("模拟响应超过 0 dB，导入前请检查前级增益。"),11.5,"Warn",true),0,9));
            if (chat) layer.Children.Add(Chat());
        }

        FrameworkElement Chat()
        {
            chatPreview = ImageOf(null,236);
            chatCaption = Ui.Copy("",12,"#161616",true);
            var bubble = Ui.Box(Ui.Stack(chatPreview,Ui.Space(chatCaption,0,6)),"#DFEFCC",null,"Card",7);
            bubble.Width = 250;
            bubble.HorizontalAlignment = HorizontalAlignment.Left;
            var panel = Ui.Stack(Ui.Text(Lang.T("群聊预览"),12,"Text",true),
                Ui.Space(bubble,0,9,0,10),Ui.Copy(Lang.T("模拟压缩至 720 px · JPEG 75"),11.5));
            var button = Ui.Small("simulate",Lang.T("用压缩图试读"),() => {
                BitmapSource sample = compressed;
                if (sample == null) return;
                Navigate(SharePage.Receive);
                Read(() => new PresetSource("",ShareImage.Read(sample)));
            });
            panel.Children.Add(Ui.Space(button,0,8));
            return Ui.Space(Ui.Box(panel,"BgSunken","Border","Card",12),0,12);
        }

        void SendOfficial(StackPanel layer)
        {
            var box = Ui.Input("official-input",Lang.T("8 位分享码或官方链接"),officialInput,PeqFile.MaxTextLength);
            box.IsReadOnly = Loading;
            box.TextChanged += (s,e) => {officialInput=box.Text; SchedulePreview();};
            var how = Ui.Stack(Field(Lang.T("8 位分享码或官方公开链接")),box,Ui.Space(SendButtons(false),0,14));
            layer.Children.Add(Split(Preview(),how,Narrow));
            layer.Children.Add(Ui.Space(Actions(Ui.Small("publish",Lang.T("在 TOPPING Home 生成  ↗"),() => Launch(Product.Home)),
                Ui.Small("my-shares",Lang.T("我的分享  ↗"),() => Launch(Product.Shares)),Slim),0,9));
        }

        static FrameworkElement Steps(bool txt)
        {
            var notes = txt ? new []{Lang.T("另存 TXT，在 TOPPING Home 连接耳放。"),Lang.T("选中目标档位，先导出原配置作为备份。"),Lang.T("打开「导入」→「导入滤波器配置」，选择 TXT。"),Lang.T("导入可能立即生效，请核对频段和前级。")} :
                new []{Lang.T("在 TOPPING Home 连接耳放，按需登录。"),Lang.T("选中目标档位，先导出原配置作为备份。"),Lang.T("打开公开链接，或选择「导入」→「分享码导入」。"),Lang.T("检查配置和目标档位，按页面提示应用。")};
            var steps = Ui.Stack(Ui.Space(Ui.Text(Lang.T("导入到 TOPPING Home"),12.5,"Text",true),0,0,0,4));
            for (int i=0; i<notes.Length; i++)
            {
                var line = new DockPanel();
                var index = Ui.Text("0"+(i+1),11.5,"AccentText",true);
                index.Width = 26;
                line.Children.Add(index);
                line.Children.Add(Ui.Copy(notes[i],11.5,i == 3 ? "Text" : "Text2",i == 3));
                steps.Children.Add(Ui.Space(line,0,1,0,1));
            }
            return Ui.Box(steps,"BgSunken","Border","Card",9);
        }

        void ReceiveInput(StackPanel layer)
        {
            if (failure.Length != 0)
            {
                var err = Ui.Stack(Ui.Text(Lang.T("没有识别出预设"),16,"Warn",true),
                    Ui.Space(Ui.Copy(failure,12,"Text"),0,4),
                    Ui.Space(Ui.Copy(Lang.T("请换用原图、TXT 或分享码。"),11.5),0,3));
                var row = new DockPanel();
                if (failureImage != null) row.Children.Add(Ui.Space(ImageOf(failureImage,100),0,0,12));
                row.Children.Add(err);
                layer.Children.Add(Ui.Space(Ui.Box(row,"WarnSoft","WarnLine","Card",12),0,0,0,11));
            }
            layer.Children.Add(FileChooser(true));
            var box = Ui.Input("receive-input",Lang.T("分享码、链接或 PEQ TXT"),receiveInput,PeqFile.MaxTextLength);
            box.IsReadOnly = Loading;
            box.AcceptsReturn = true;
            box.TextWrapping = TextWrapping.Wrap;
            box.VerticalContentAlignment = VerticalAlignment.Top;
            box.Height = 92;
            box.TextChanged += (s,e) => receiveInput = box.Text;
            box.PreviewKeyDown += (s,e) =>
            {
                if (e.Key == Key.Enter && (Keyboard.Modifiers == ModifierKeys.Control ||
                    (!PeqFile.LooksLike(box.Text) && Keyboard.Modifiers == ModifierKeys.None)))
                { e.Handled = true; ParseReceive(); }
            };
            layer.Children.Add(Ui.Space(Field(Lang.T("或粘贴分享码、官方链接、PEQ 参数文本")),0,16,0,6));
            layer.Children.Add(box);
            var submit = Ui.Button("decode",Lang.T("识别内容"),ParseReceive,"Primary");
            var paste = Ui.Button("paste",Lang.T("粘贴图片或文字"),Paste);
            submit.IsEnabled = paste.IsEnabled = !Loading;
            layer.Children.Add(Ui.Space(Actions(paste,submit,Slim),0,10));
            layer.Children.Add(Ui.Space(Ui.Small("community",Lang.T("浏览 TOPPING Home 社区  ↗"),() => Launch(Product.Community)),0,14));
        }

        void ReceiveResult(StackPanel layer)
        {
            var data = received;
            var name=Ui.Identify(Ui.Text(data.Name,18,"Text",true),"received-name",data.Name);
            name.ToolTip=data.Name;
            string message=Lang.T("未写入耳放");
            var state=Ui.Identify(Ui.Text(message,12,"Text2"),"received-state",message);
            var another=Ui.Small("another",Lang.T("换一份"),() => { ClearResult(); receiveInput = ""; Draw(); });
            layer.Children.Add(Narrow
                ? Ui.Between(Ui.Space(Ui.Stack(name,Ui.Space(state,0,3)),0,0,10),another)
                : Ui.Between(Ui.Space(name,0,0,12),Ui.Row(state,Ui.Space(another,12))));
            if (data.IsPreset)
            {
                var peq = data.Peq;
                var draft=new TuningDraft(peq);
                var response=new ResponsePlot(theme,draft,null) {Height=128};
                AutomationProperties.SetAutomationId(response,"received-plot");
                var count=Ui.Copy(Lang.T("前级 ")+Poster.Signed(peq.Preamp)+" dB  ·  "+peq.Count+Lang.T(" 段已启用"),12,"Text",true);
                var caption=Ui.Text(Lang.T("48 kHz 模拟响应"),11.5,"Text2");
                var plotHeader=Narrow ? (FrameworkElement)Ui.Stack(count,caption) : Ui.Between(count,caption);
                var plot=Ui.Stack(Ui.Space(plotHeader,8,2,8,6),response);
                if (draft.Response.FullPeak > .00001) plot.Children.Add(Ui.Space(Ui.Copy(Lang.T("模拟响应超过 0 dB，请检查前级增益。"),12,"Warn",true),8,4));
                layer.Children.Add(Ui.Space(Ui.Box(plot,"BgRaised","Border","Card",8),0,10,0,8));
                var table = Ui.Stack();
                table.Children.Add(FilterLine(new[]{Lang.T("段"),Lang.T("类型"),Lang.T("频率 Hz"),Lang.T("增益 dB"),"Q"},true,true));
                foreach (var f in draft.Export().Filters.Where(f=>f.On || allBands))
                    table.Children.Add(FilterLine(new[]{f.Index.ToString(),f.Kind+(f.On ? "" : Lang.T(" 关")),Num(f.Hz),Poster.Signed(f.Gain),Num(f.Q)},false,f.On));
                if (draft.Count<10)
                    table.Children.Add(Ui.Small("all-bands",allBands?Lang.T("仅看已启用"):Lang.T("查看全部 10 段"),()=>{
                        allBands=!allBands; Draw(); Sheet.Focus("all-bands");
                    },"Action"));
                layer.Children.Add(Ui.Box(table,"BgSunken","Border","Card",8));
                var edit=Ui.Button("edit-received",Lang.T("编辑副本"),()=>Edit(data,""));
                var copyText=Ui.Button("copy-txt",Lang.T("复制参数"),()=>CopyText(data.Raw));
                var export=Ui.Button("save-txt",Lang.T("另存为 TXT"),()=>Save(data.Name,peq),"Primary");
                if (Slim) layer.Children.Add(Ui.Space(Ui.Stack(Ui.Pair(edit,copyText),Ui.Space(export,0,6)),0,11));
                else
                {
                    var tools=new UniformGrid { Columns=3,Rows=1 };
                    tools.Children.Add(Ui.Space(edit,0,0,4));
                    tools.Children.Add(Ui.Space(copyText,4,0,4));
                    tools.Children.Add(Ui.Space(export,4));
                    layer.Children.Add(Ui.Space(tools,0,11));
                }
            }
            else
            {
                var code = Ui.Copy(data.IsLink ? data.Entry.Link : data.Entry.DisplayCode,data.IsLink ? 15 : 29,"Text",true);
                code.FontFamily = Theme.Mono;
                code.TextAlignment = TextAlignment.Center;
                layer.Children.Add(Ui.Space(Ui.Box(code,"BgSunken","Border","Row",16),0,17));
                string tip = data.IsLink ? Lang.T("请在 TOPPING Home 核对曲线。") : Lang.T("TOPPING Home → 导入 → 分享码导入");
                layer.Children.Add(Ui.Space(Ui.Copy(tip,12),0,10,0,12));
                layer.Children.Add(Actions(Ui.Button("copy-reference",data.IsLink ? Lang.T("复制链接") : Lang.T("复制分享码"),() => CopyText(data.Raw)),
                    Ui.Button("open-reference",data.IsLink ? Lang.T("打开官方分享  ↗") : Lang.T("复制分享码并打开官网  ↗"),() => OpenOfficial(data),"Primary"),Narrow));
            }
            var instructions=Ui.Small("instructions",showInstructions ? Lang.T("收起步骤") : Lang.T("导入步骤"),() => {
                showInstructions=!showInstructions; Draw(); Sheet.Focus("instructions");
                if (showInstructions) scroller.ScrollToEnd();
            },"Action");
            if (data.IsPreset)
                layer.Children.Add(Ui.Space(Ui.Between(Ui.Small("import",Lang.T("打开 TOPPING Home  ↗"),() => Launch(Product.Home),"Action"),instructions),0,8));
            else layer.Children.Add(Ui.Space(instructions,0,8));
            if (showInstructions) layer.Children.Add(Ui.Space(Steps(data.IsPreset),0,8));
        }

        static string Num(double n) { return n.ToString("0.########",CultureInfo.InvariantCulture); }

        static FrameworkElement FilterLine(string[] row,bool header,bool enabled)
        {
            var grid = new Grid { MinHeight = 25 };
            int i = 0;
            foreach (int width in new[]{30,50,74,73,67})
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width,GridUnitType.Star) });
                var cell = Ui.Text(row[i],12,header || !enabled ? "Text2" : "Text",header || enabled);
                cell.ToolTip = row[i];
                cell.TextAlignment = i>1 ? TextAlignment.Right : TextAlignment.Left;
                Grid.SetColumn(cell,i++);
                grid.Children.Add(cell);
            }
            var line = Ui.Box(grid,null,"Border",null);
            line.BorderThickness = new Thickness(0,0,0,header ? 1 : 0);
            return line;
        }
    }
}
