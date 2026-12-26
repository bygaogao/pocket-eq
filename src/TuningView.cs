using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Collections.Generic;
using System.Linq;

namespace PocketEQ
{
    internal sealed partial class TuningCenter
    {
        TextBlock feedback;
        TextBlock saveError;
        FrameworkElement fileActions;
        Button save, copy, cardButton, listen;
        TextBlock peak, fileTitle, marginCaption;
        Button undo, redo, baseline, margin, reset;
        ResponsePlot plot;
        readonly List<ParameterField> fields=new List<ParameterField>();
        bool Invalid { get { return fields.Any(f=>f.Invalid); } }
        bool overlay=true;
        bool Narrow { get { return Workspace.WidthLimit<704; } }
        bool Slim { get { return Workspace.WidthLimit<450; } }
        bool Compact { get { return Workspace.HeightLimit<740; } }
        bool Tiny { get { return Workspace.HeightLimit<390; } }
        internal int Layout
        {
            get { return (Narrow?1:0)+(Slim?2:0)+(Compact?4:0)+(Tiny?8:0); }
        }
        ScrollViewer scroller;
        FrameworkElement toolbar;

        void Message(string value="",bool issue=false)
        {
            if (feedback==null) return;
            if (value=="") value=Loading ? Lang.T("正在读取…") : Lang.T("本地草稿 · ")+draft.Count+Lang.T(" 段已启用");
            feedback.Text=value;
            feedback.ToolTip=value;
            Ui.Colorize(feedback,TextBlock.ForegroundProperty,issue?"Danger":"Text2");
            AutomationProperties.SetName(feedback,value);
        }

        FrameworkElement Header()
        {
            fileTitle=Ui.Text(name,13,"Text2",true);
            fileTitle.ToolTip=name;
            var title=new DockPanel();
            title.Children.Add(Ui.Space(Ui.Mark(29),0,0,8));
            title.Children.Add(Ui.Space(Ui.Text(Lang.T("调音台"),18,"Text",true),0,0,14));
            title.Children.Add(fileTitle);
            var pick=Ui.Small("tune-open",Lang.T("打开…"),Pick);
            pick.ToolTip=Lang.T("打开 TXT 或分享卡片（Ctrl+O）");
            var paste=Ui.Small("tune-paste",Lang.T("粘贴"),Paste);
            paste.ToolTip=Lang.T("粘贴 TXT 或分享卡片（Ctrl+V）");
            var newFile=Ui.Small("tune-new",Lang.T("新建"),()=>Replace(Lang.T("未命名"),Blank()));
            var examples=Ui.Small("tune-examples",Lang.T("预设库"),OpenLibrary);
            examples.ToolTip=Lang.T("预设库（Ctrl+L）");
            undo=Ui.Icon("tune-undo",Lang.T("撤销（Ctrl+Z）"),Art.Undo,Undo,16);
            redo=Ui.Icon("tune-redo",Lang.T("重做（Ctrl+Y）"),Art.Redo,()=>{draft.Redo(); Refresh();},16);
            if (Slim)
            {
                foreach (var b in new[]{newFile,pick,paste,examples}) b.Padding=new Thickness(7,3,7,3);
                undo.Width=redo.Width=32;
            }
            fileActions=Ui.Row(newFile,Ui.Space(pick,6),Ui.Space(paste,6),Ui.Space(examples,6));
            toolbar=Ui.Row(fileActions,Ui.Space(undo,Slim ? 2 : 8),redo);
            toolbar.IsEnabled=!Loading;
            var close=Ui.Icon("tune-close",Lang.T("收起调音台"),Art.Close,dismiss,15);
            if (Tiny) return Ui.Between(title,close);
            if (Narrow) return Ui.Stack(Ui.Between(title,close),Ui.Space(toolbar,0,4));
            return Ui.Between(title,Ui.Row(toolbar,Ui.Space(close,12)));
        }

        FrameworkElement Curve()
        {
            plot=new ResponsePlot(theme,draft,SelectBand,Refresh,reference);
            if (Compact) plot.Height=118;
            peak=Ui.Text("",12,"Text",true);
            var header=Ui.Text(Lang.T("48 kHz 模拟响应"),13,"Text",true);
            header.ToolTip=ResponsePlot.Instructions;
            baseline=reference==null ? Ui.Small("tune-original",Lang.T("对照原稿"),()=>{
                overlay=!overlay;
                Refresh();
            },"Action") : ReferenceButton();
            var captions = Narrow ? (FrameworkElement)Ui.Stack(Ui.Between(header,baseline),peak) :
                Ui.Between(header,Ui.Row(peak,Ui.Space(baseline,12)));
            return Ui.Box(Ui.Stack(Ui.Space(captions,8,0,0,2),plot),"BgRaised","Border","Card",Compact ? 6 : 10);
        }

        ParameterField Field(ParameterSpec spec,string id)
        {
            var field=new ParameterField(draft,spec,id,(source,value)=>{
                if (value.HasValue) draft.SetValue(source.Spec.Id,value.Value);
                Refresh();
            });
            fields.Add(field);
            return field;
        }

        FrameworkElement Level()
        {
            marginCaption=Ui.Text(Lang.T("预留 1 dB"),12,null,true);
            margin=Ui.Button("tune-margin",Lang.T("预留 1 dB"),()=>{
                draft.SetValue(Parameter.Preamp,draft.Response.SuggestedPreamp);
                Refresh();
            },"Outline",marginCaption);
            margin.MinHeight=32;
            reset=Ui.Small("tune-reset",Lang.T("还原"),()=>{draft.Reset(); Refresh();});
            reset.ToolTip=Lang.T("还原为打开时的参数（可撤销）");
            reset.MinHeight=32;
            var preamp=Field(ParameterSpec.Preamp,"tune-preamp");
            var commands=Ui.Row(margin,Ui.Space(reset,6));
            return Ui.Space(Slim ? (FrameworkElement)Ui.Stack(preamp.Content,Ui.Space(commands,0,6)) :
                Ui.Between(preamp.Content,Ui.Space(commands,12)),3,Compact?7:10,0,Compact?7:10);
        }

        void Refresh()
        {
            fileTitle.Text=name+(draft.Dirty ? Lang.T("  ·  未保存") : "");
            fileTitle.ToolTip=fileTitle.Text;
            fields.First(f=>f.Spec==ParameterSpec.Preamp).Display(draft.Preamp);
            var error=fields.FirstOrDefault(f=>f.Invalid);
            bool valid=error==null;
            RefreshBands(!valid);
            bool show=reference!=null || (draft.Modified && overlay);
            plot.Editable=valid && !Loading && !Confirming;
            plot.Refresh(show);
            baseline.IsEnabled=reference!=null || draft.Modified;
            if (reference==null)
            {
                baseline.Background=show ? theme.Brush("SurfaceActive") : Brushes.Transparent;
                baseline.Foreground=theme.Brush(show ? "TextOnActive" : "Text2");
                AutomationProperties.SetItemStatus(baseline,show?Lang.T("已对照"):Lang.T("未对照"));
            }
            double db=draft.Response.FullPeak;
            peak.ToolTip=Lang.T("峰值包含前级和图外频段，按 0 到 24 kHz 估算。");
            peak.Text=Lang.T("峰值 ")+Poster.Signed(Math.Round(db,1))+" dB"+(db>.00001?Lang.T(" · 可能削波"):"");
            Ui.Colorize(peak,TextBlock.ForegroundProperty,db>.00001?"Warn":"Text2");
            double target=draft.Response.SuggestedPreamp;
            bool possible=draft.Response.CanReserveMargin;
            marginCaption.Text=possible ? Lang.T("预留 1 dB") : Lang.T("前级不足");
            AutomationProperties.SetName(margin,marginCaption.Text);
            margin.ToolTip=!possible ? Lang.T("即使前级降到最低也无法预留 1 dB，请降低频段增益。") :
                target<draft.Preamp ? Lang.T("将前级调至 ")+Poster.Signed(target)+" dB" : Lang.T("当前前级无需再降低");
            ToolTipService.SetShowOnDisabled(margin,true);
            margin.IsEnabled=!Loading && valid && possible && target<draft.Preamp;
            reset.IsEnabled=!Loading && valid && draft.Modified;
            fileActions.IsEnabled=valid && !Loading;
            undo.IsEnabled=(draft.CanUndo || !valid) && !Loading;
            redo.IsEnabled=draft.CanRedo && !Loading && valid;
            listen.IsEnabled=cardButton.IsEnabled=save.IsEnabled=copy.IsEnabled=draft.CanExport && !Loading && valid;
            if (!valid) Message(error.Spec.Hint,true);
            else if (!draft.CanExport) Message(Lang.T("请至少启用一个频段。"),true);
            else if (!possible) Message(Lang.T("请降低频段增益"),true);
            else Message();
        }

        FrameworkElement Footer()
        {
            feedback=Ui.Text("",12,"Text2",true);
            Ui.Identify(feedback,"tune-status",Lang.T("状态"));
            AutomationProperties.SetLiveSetting(feedback,AutomationLiveSetting.Polite);
            save=Ui.Button("tune-save",Lang.T("另存 TXT"),()=>Save(),"Primary");
            save.ToolTip=Lang.T("另存为参数文件（Ctrl+S）");
            copy=Ui.Button("tune-copy",Lang.T("复制参数"),Copy);
            listen=Ui.Button("tune-listen",Lang.T("试听  ↗"),Listen);
            listen.ToolTip=Lang.T("在浏览器打开本机试听页（Ctrl+Enter）");
            save.IsEnabled=copy.IsEnabled=draft.CanExport && !Loading;
            cardButton=Ui.Button("tune-card",Lang.T("制作卡片"),MakeCard);
            var buttons=Slim ? (FrameworkElement)Ui.Stack(Ui.Pair(listen,copy),Ui.Space(Ui.Pair(cardButton,save),0,6)) :
                Ui.Row(listen,Ui.Space(copy,8),Ui.Space(cardButton,8),Ui.Space(save,8));
            if (Tiny) return Ui.Stack(Ui.Divider(6,6),buttons);
            return Ui.Stack(Ui.Divider(Compact?6:8,Compact?6:10),Narrow ? (UIElement)Ui.Stack(feedback,Ui.Space(buttons,0,6)) :
                Ui.Between(feedback,buttons));
        }

        FrameworkElement ReplaceWarning()
        {
            var keep=Ui.Button("tune-keep",Lang.T("继续编辑"),Keep);
            keep.IsDefault=true;
            var discard=Ui.Button("tune-discard",Lang.T("放弃修改"),()=>LoadDocument(pendingName,pending,pendingNote),"Danger");
            var saveFirst=Ui.Button("tune-save-first",Lang.T("另存后打开"),()=>{
                if (Save()) LoadDocument(pendingName,pending,pendingNote);
            },"Primary");
            saveFirst.IsEnabled=draft.CanExport;
            saveError=Ui.Copy(Lang.T("保存失败，请换个位置重试。"),12,"Danger",true);
            saveError.Visibility=Visibility.Collapsed;
            var message=Ui.Stack(Ui.Text(Lang.T("草稿还没保存"),18,"Text",true),
                Ui.Space(Ui.Copy(Lang.F("要打开「{0}」吗？当前对「{1}」的修改将被替换。",pendingName,name),13),0,10,0,10),
                saveError,Ui.Space(Ui.Pair(discard,keep),0,6),Ui.Space(saveFirst,0,8));
            if (!draft.CanExport) message.Children.Add(Ui.Space(Ui.Copy(Lang.T("至少启用一段才能另存 TXT。"),12,"Warn"),0,8));
            var card=Ui.Box(Ui.Scroll(message),"BgRaised","BorderStrong","Card",18);
            card.MaxWidth=378;
            card.MaxHeight=Math.Max(132,Workspace.HeightLimit-48);
            card.VerticalAlignment=VerticalAlignment.Center;
            card.HorizontalAlignment=HorizontalAlignment.Stretch;
            return Ui.Box(card,"Scrim",null,"Panel",14);
        }

        internal void Draw(bool preserve=false)
        {
            if (!Open) return;
            if (inSet) { DrawSet(preserve); return; }
            if (inLibrary) { DrawLibrary(preserve); return; }
            if (plot!=null && plot.Adjusting) plot.FinishAdjustment(false);
            var editor=preserve && Workspace.FocusId.Length!=0 ?
                System.Windows.Input.Keyboard.FocusedElement as TextBox : null;
            int start=editor==null ? 0 : editor.SelectionStart;
            int length=editor==null ? 0 : editor.SelectionLength;
            double offset=preserve && scroller!=null ? scroller.VerticalOffset : 0;
            var entries=fields.Where(f=>preserve && (f.Invalid || f.Box==editor))
                .ToDictionary(f=>f.Spec.Id,f=>new { Raw=f.Box.Text, Error=f.Invalid });
            fields.Clear();
            var top=Ui.Space(Header(),0,0,0,Compact?8:12);
            var bottom=Footer();
            var center=Ui.Stack(Tiny ? Ui.Space(toolbar,0,0,0,6) : null,
                Curve(),Level(),BandSection(),Tiny ? bottom : null);
            center.IsEnabled=!Loading;
            scroller=Ui.Scroll(center);
            var contents=Ui.Column(top,scroller,Tiny ? (FrameworkElement)Ui.Space(feedback,0,5) : bottom);
            foreach(var f in fields.Where(f=>entries.ContainsKey(f.Spec.Id) && entries[f.Spec.Id].Error))
                f.Restore(entries[f.Spec.Id].Raw,true);
            Refresh();
            foreach(var f in fields.Where(f=>entries.ContainsKey(f.Spec.Id) && !entries[f.Spec.Id].Error))
                f.Restore(entries[f.Spec.Id].Raw,false);
            var grid=new Grid();
            grid.Children.Add(Ui.Space(contents,Slim?10:18,Compact?8:12,Slim?10:18,Compact?9:14));
            if (Confirming)
            {
                contents.IsEnabled=false;
                grid.Children.Add(ReplaceWarning());
            }
            Workspace.Content(grid,Confirming ? "tune-keep" : "tune-open",preserve);
            if (offset>0) scroller.ScrollToVerticalOffset(offset);
            if (editor!=null)
            {
                var target=fields.FirstOrDefault(f=>Ui.Id(f.Box)==Ui.Id(editor));
                if (target!=null) target.Box.Select(start,length);
            }
        }
    }
}
