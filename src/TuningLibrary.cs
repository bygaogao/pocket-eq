using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace PocketEQ
{
    internal sealed partial class TuningCenter
    {
        readonly PresetLibrary library;
        readonly List<PresetLibrary.Item> items=new List<PresetLibrary.Item>();
        bool inLibrary;
        int libraryPage;
        const int PageSize=5;
        string search="", proposed="", libraryInfo="", referenceName="";
        bool libraryIssue;
        TextBlock libraryFeedback;
        TextBox searchBox, titleBox;
        StackPanel matches;
        Button add;
        PeqFile reference;

        void CompareTo(string title,PeqFile file)
        {
            if (!Open || Loading || Confirming || Invalid) return;
            inLibrary=false;
            reference=file;
            referenceName=title;
            Draw();
            Workspace.Focus("tune-reference-clear");
        }

        Button ReferenceButton()
        {
            var label=Ui.Text("┄  "+referenceName,12,"AccentText",true);
            label.MaxWidth=Slim ? 90 : 142;
            var clear=Ui.Button("tune-reference-clear",Lang.F("结束与「{0}」的对照",referenceName),()=>{
                reference=null;
                referenceName="";
                Draw();
                Workspace.Focus("tune-examples");
            },"Action",Ui.Between(label,Ui.Space(Ui.Glyph(Art.Close,12,"Text2"),6)));
            clear.ToolTip=AutomationProperties.GetName(clear);
            return clear;
        }

        void OpenLibrary()
        {
            if (!Open || Loading || Confirming || Invalid || inLibrary) return;
            draft.EndGesture();
            inLibrary=true;
            libraryPage=0;
            proposed=PresetLibrary.NextName(name,Enumerable.Empty<string>());
            search=libraryInfo="";
            items.Clear();
            if (!Directory.Exists(library.Folder)) DrawLibrary(false);
            else LoadLibrary(null,true);
        }

        void BackFromLibrary()
        {
            if (Loading || !inLibrary) return;
            inLibrary=false;
            Draw();
            Workspace.Focus("tune-examples");
        }

        void LibraryMessage(string value,bool issue=false)
        {
            libraryInfo=value;
            libraryIssue=issue;
            if (libraryFeedback==null) return;
            libraryFeedback.Text=value;
            Ui.Colorize(libraryFeedback,TextBlock.ForegroundProperty,issue?"Danger":"Text2");
            AutomationProperties.SetName(libraryFeedback,value);
        }

        void LoadLibrary(string saveName=null,bool suggest=false)
        {
            if (!Open || Loading || !inLibrary) return;
            var copy=saveName==null ? null : draft.Export();
            int ticket=++generation;
            Loading=true;
            libraryInfo=Lang.T("正在读取…");
            libraryIssue=false;
            DrawLibrary(false);
            Task.Run(()=>{
                List<PresetLibrary.Item> found=null;
                string error="";
                bool saved=false;
                try
                {
                    if (copy!=null)
                    {
                        library.Add(saveName,copy);
                        saved=true;
                    }
                    found=library.Items();
                }
                catch (FormatException ex) { error=ex.Message; }
                catch (Exception)
                {
                    error=copy!=null && !saved ? Lang.T("无法收藏，请检查文件夹权限。") :
                        Lang.T("无法读取预设库，请检查文件夹。");
                }
                if (dispatcher.HasShutdownStarted) return;
                dispatcher.BeginInvoke(new Action(()=>{
                    if (!Open || !inLibrary || ticket!=generation) return;
                    Loading=false;
                    if (saved)
                    {
                        name=saveName.Trim();
                        proposed=name;
                        search="";
                        draft.MarkSaved();
                    }
                    if (found!=null) { items.Clear(); items.AddRange(found); }
                    if (found!=null && (suggest || saved))
                        proposed=PresetLibrary.NextName(name,items.Select(x=>x.Name));
                    libraryPage=0;
                    libraryIssue=error!="";
                    libraryInfo=libraryIssue ? error : saved ? Lang.F("已收藏「{0}」",name) : "";
                    DrawLibrary(false);
                    Workspace.Focus(libraryIssue && copy!=null ? "library-title" : "library-back");
                }));
            });
        }

        void SaveBookmark()
        {
            if (!Loading && draft.CanExport && PresetLibrary.CanName(proposed)) LoadLibrary(proposed);
        }

        void OpenFolder()
        {
            try { desktop.Open(library.Folder); }
            catch (Exception) { LibraryMessage(Lang.T("无法打开预设文件夹。"),true); }
        }

        static FrameworkElement Shape(string id,PeqFile sample,bool fitCurve=false)
        {
            // The three headline curves share a scale from +1 to -13 dB.
            var values=sample.Curve(81);
            var trace=new Polyline { StrokeThickness=1.7,StrokeLineJoin=PenLineJoin.Round,
                StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
                Width=82,Height=28,IsHitTestVisible=false };
            Ui.Colorize(trace,Polyline.StrokeProperty,"AccentText");
            double high=fitCurve ? Math.Max(1,values.Max()+1) : 1;
            double low=fitCurve ? Math.Min(-13,values.Min()-1) : -13;
            for(int i=0;i<values.Length;i++) trace.Points.Add(new Point(1+i,(high-values[i])*28/(high-low)));
            var fit=new Viewbox { Child=trace,MaxWidth=82,Height=28,Stretch=Stretch.Uniform };
            return Ui.Identify(fit,"shape-"+id,"");
        }

        FrameworkElement ExampleTile(int slot,string id,string title)
        {
            var sample=PeqFile.Parse(Asset.Text("Example."+id+".txt"));
            var label=new DockPanel();
            label.Children.Add(RecordArt.Disc(slot,Narrow?26:34));
            label.Children.Add(Ui.Space(Ui.Text(title,14,"Text",true),8,0,6));
            label.Children.Add(Ui.Space(Shape(id,sample),1,0,6));
            var open=Ui.Button("example-"+id,Lang.F("打开「{0}」",title),
                ()=>Replace(title,sample),"Action",label);
            open.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            open.ToolTip=AutomationProperties.GetName(open);
            open.Padding=new Thickness(3);
            var against=CompareButton("compare-"+id,title,()=>CompareTo(title,sample));
            return Ui.Box(Ui.Between(open,against),"BgRaised","Border","Card",6);
        }

        static Button CompareButton(string id,string title,Action choose)
        {
            var b=Ui.Small(id,Lang.T("对照"),choose);
            var name=Lang.F("与「{0}」对照",title);
            AutomationProperties.SetName(b,name);
            b.ToolTip=name;
            b.VerticalAlignment=VerticalAlignment.Center;
            return b;
        }

        void ListenToExamples()
        {
            if (!Open || Loading || !inLibrary) return;
            try
            {
                desktop.Listen(new ListeningPage(Lang.English));
                LibraryMessage(Lang.T("已打开本机试听页"));
            }
            catch (Exception) { LibraryMessage(Lang.T("无法打开试听页，请检查默认浏览器。"),true); }
        }

        FrameworkElement Samples()
        {
            bool column=Narrow;
            var tiles=new UniformGrid { Columns=column?1:3,Rows=column?3:1 };
            tiles.Children.Add(Ui.Space(ExampleTile(1,"Vocal",Lang.T("人声")),0,0,column?0:5,column?4:0));
            tiles.Children.Add(Ui.Space(ExampleTile(2,"Live",Lang.T("现场")),column?0:4,0,column?0:4,column?4:0));
            tiles.Children.Add(Ui.Space(ExampleTile(3,"Warm",Lang.T("暖厚")),column?0:5));
            var listenAll=Ui.Small("library-listen",Lang.T("试听三档  ↗"),ListenToExamples,"Action");
            var label=Ui.Between(Ui.Text(Lang.T("示例"),15,"Text",true),listenAll);
            return Ui.Stack(Ui.Space(label,0,0,0,6),tiles);
        }

        FrameworkElement LibraryCommands()
        {
            var label=Ui.Text(Lang.T("本机收藏"),15,"Text",true);
            var folder=Ui.Small("library-folder",Lang.T("打开文件夹"),OpenFolder);
            folder.ToolTip=library.Folder;
            var refresh=Ui.Icon("library-refresh",Lang.T("刷新列表"),Art.Refresh,()=>LoadLibrary(),15);
            var file=Ui.Small("library-compare-file",Lang.T("对照文件…"),()=>ChooseFile(true));
            file.ToolTip=Lang.T("选一份 TXT 或卡片对照（Ctrl+B）");
            var actions=Ui.Row(file,Ui.Space(folder,6),Ui.Space(refresh,2));
            return Slim ? (FrameworkElement)Ui.Stack(label,Ui.Space(actions,0,4)) : Ui.Between(label,actions);
        }

        void ShowMatches()
        {
            matches.Children.Clear();
            string query=search.Trim();
            var results=items.Where(i=>i.Name.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).ToList();
            int total=(results.Count+PageSize-1)/PageSize;
            libraryPage=Math.Max(0,Math.Min(libraryPage,total-1));
            if (!Loading && items.Count!=0 && results.Count==0)
            {
                var note=Ui.Text(Lang.T("没有匹配的预设"),13,"Text2");
                matches.Children.Add(Ui.Space(Ui.Center(note),0,16,0,16));
            }
            int index=0;
            foreach(var result in results.Skip(libraryPage*PageSize).Take(PageSize))
            {
                var item=result;
                var label=Ui.Text(item.Name,13,"Text",true);
                var open=Ui.Button("favorite-"+index,Lang.F("打开「{0}」",item.Name),
                    ()=>Read(()=>PresetSource.Load(item.FilePath),false,item.Name),"Action",label);
                open.ToolTip=item.FilePath;
                open.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                var compare=CompareButton("favorite-compare-"+index,item.Name,
                    ()=>Read(()=>PresetSource.Load(item.FilePath),true,item.Name));
                var action=Ui.Row(Slim ? null : Ui.Space(Ui.Text(item.Modified.ToLocalTime().ToString("yyyy-MM-dd"),11,"Text2"),6,0,16),compare);
                matches.Children.Add(Ui.Space(Ui.Between(open,action),0,2,4,2));
                matches.Children.Add(Ui.Divider(0,0));
                index++;
            }
            if (total<=1) return;
            var prev=Ui.Small("library-prev",Lang.T("上一页"),()=>ChangePage(-1));
            var next=Ui.Small("library-next",Lang.T("下一页"),()=>ChangePage(1));
            prev.IsEnabled=libraryPage>0;
            next.IsEnabled=libraryPage+1<total;
            var count=Ui.Text((libraryPage+1)+" / "+total,12,"Text2",true);
            matches.Children.Add(Ui.Space(Ui.Between(count,Ui.Row(prev,Ui.Space(next,6))),0,6));
        }

        void ChangePage(int offset)
        {
            libraryPage+=offset;
            ShowMatches();
            Workspace.Fit();
            Workspace.Focus("favorite-0");
        }

        FrameworkElement SaveRow()
        {
            titleBox=Ui.Input("library-title",Lang.T("收藏名称"),proposed,96);
            titleBox.ToolTip=Lang.T("收藏名称，最多 24 个字");
            titleBox.GotKeyboardFocus+=(s,e)=>titleBox.SelectAll();
            add=Ui.Button("library-add",Lang.T("收藏当前预设"),SaveBookmark,"Primary");
            add.IsEnabled=draft.CanExport && PresetLibrary.CanName(proposed);
            titleBox.TextChanged+=(s,e)=>{
                proposed=titleBox.Text;
                add.IsEnabled=draft.CanExport && PresetLibrary.CanName(proposed);
                LibraryMessage(!draft.CanExport ? Lang.T("请至少启用一个频段。") :
                    add.IsEnabled ? "" : Lang.T("请使用 1–24 个合法文件名字符。"),!add.IsEnabled);
            };
            titleBox.KeyDown+=(s,e)=>{
                if (e.Key==Key.Enter && !e.IsRepeat) { e.Handled=true; SaveBookmark(); }
            };
            var label=Ui.Text(Lang.T("收藏名称"),12,"Text2",true);
            var input=Ui.Between(titleBox,Ui.Space(add,8));
            var line=new DockPanel();
            if (Slim) DockPanel.SetDock(label,Dock.Top);
            line.Children.Add(Ui.Space(label,0,0,Slim?0:10,Slim?4:0));
            line.Children.Add(input);
            return Ui.Box(line,"BgSunken","Border","Card",10);
        }

        void DrawLibrary(bool preserve)
        {
            double offset=preserve && scroller!=null ? scroller.VerticalOffset : 0;
            string id=preserve ? Workspace.FocusId : "library-back";
            var field=id=="library-title" ? titleBox : id=="library-search" ? searchBox : null;
            int start=field==null ? 0 : field.SelectionStart;
            int length=field==null ? 0 : field.SelectionLength;
            var back=Ui.Icon("library-back",Lang.T("返回调音台"),Art.Back,BackFromLibrary,16);
            var head=Ui.Row(back,Ui.Text(Lang.T("预设库"),18,"Text",true));
            var header=new DockPanel();
            header.Children.Add(head);
            if (!Slim) header.Children.Add(Ui.Space(Ui.Text(name,12,"Text2",true),10));
            var compose=Ui.Small("library-set",Lang.T("组合试听…"),OpenSet);
            searchBox=Ui.Input("library-search",Lang.T("搜索收藏"),search,96);
            searchBox.Height=34;
            var searchRow=new DockPanel();
            searchRow.Children.Add(Ui.Space(Ui.Text(Lang.T("搜索"),12,"Text2",true),0,0,10));
            searchRow.Children.Add(searchBox);
            matches=Ui.Stack();
            searchBox.TextChanged+=(s,e)=>{
                search=searchBox.Text;
                libraryPage=0;
                ShowMatches();
                Workspace.Fit();
            };
            var center=Ui.Stack(Samples(),Ui.Divider(12,10),LibraryCommands(),Ui.Space(SaveRow(),0,6,0,items.Count==0?0:10),
                items.Count==0?null:Ui.Space(searchRow,0,0,0,4),matches);
            scroller=Ui.Scroll(center);
            libraryFeedback=Ui.Text("",12,"Text2",true);
            Ui.Identify(libraryFeedback,"library-status",Lang.T("状态"));
            AutomationProperties.SetLiveSetting(libraryFeedback,AutomationLiveSetting.Polite);
            ShowMatches();
            if (!draft.CanExport && libraryInfo.Length==0) LibraryMessage(Lang.T("请至少启用一个频段。"),true);
            else LibraryMessage(libraryInfo,libraryIssue);
            var layout=Ui.Column(Ui.Space(Ui.Between(header,compose),0,0,0,8),scroller,Ui.Space(libraryFeedback,0,8));
            layout.IsEnabled=!Loading;
            Workspace.Content(Ui.Space(layout,Slim?10:18,10,Slim?10:18,12),"library-back",preserve);
            if (offset>0) scroller.ScrollToVerticalOffset(offset);
            if (!preserve || !Loading) Workspace.Focus(id);
            if (field!=null) (id=="library-title" ? titleBox : searchBox).Select(start,length);
        }
    }
}
