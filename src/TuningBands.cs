using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace PocketEQ
{
    internal sealed partial class TuningCenter
    {
        sealed class Row
        {
            internal Button Button;
            internal TextBlock Number, Type, Hz, Gain, Q;
            internal Ellipse Light;
            // A drag can deliver many updates per frame. Keep the values that
            // are already represented in this row, not a reference into the draft.
            internal Filter Painted;
            internal bool Selected;

            internal bool Matches(Filter band)
            {
                return Painted!=null && Painted.On==band.On && Painted.Kind==band.Kind &&
                    Painted.Hz==band.Hz && Painted.Gain==band.Gain && Painted.Q==band.Q;
            }
        }

        readonly Row[] bands = new Row[10];
        readonly Dictionary<string,Button> kinds = new Dictionary<string,Button>();
        TextBlock bandTitle;
        ReadbackSwitch bandSwitch;
        ParameterField frequency, gain, quality;

        static TextBlock Cell(string text,bool end=false)
        {
            var field=Ui.Text(text,12,"Text2");
            field.TextAlignment=end ? TextAlignment.Right : TextAlignment.Left;
            return field;
        }

        static Grid TableRow(params FrameworkElement[] cells)
        {
            int[] widths={50,56,84,85,63};
            var grid=new Grid();
            for(int i=0;i<cells.Length;i++)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(widths[i],GridUnitType.Star) });
                Grid.SetColumn(cells[i],i);
                grid.Children.Add(cells[i]);
            }
            return grid;
        }

        FrameworkElement BandList()
        {
            var labels=TableRow(Cell(Lang.T("频段")),Cell(Lang.T("类型")),Cell(Lang.T("频率 Hz"),true),Cell(Lang.T("增益 dB"),true),Cell("Q",true));
            Panel rows=Narrow ? (Panel)new System.Windows.Controls.Primitives.UniformGrid { Rows=2,Columns=5 } :
                Ui.Stack(Ui.Space(labels,9,3,9,4),Ui.Divider(2,4));
            for(int i=0; i<10; i++)
            {
                int slot=i+1;
                var row=new Row();
                row.Number=Cell(slot.ToString("00"));
                row.Number.FontFamily=Theme.Mono;
                row.Light=Ui.Dot("Text3",6);
                var index=Ui.Row(Ui.Space(row.Light,1,0,6),row.Number);
                row.Type=Cell(""); row.Hz=Cell("",true); row.Gain=Cell("",true); row.Q=Cell("",true);
                var line=Narrow ? (FrameworkElement)index : TableRow(index,row.Type,row.Hz,row.Gain,row.Q);
                row.Button=Ui.Button("tune-band-"+slot,Lang.T("频段 ")+slot,()=>SelectBand(slot),"Action",line);
                row.Button.Height=Narrow ? 34 : Compact?25:28;
                row.Button.HorizontalContentAlignment=Narrow ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
                row.Button.Padding=new Thickness(Narrow?0:9,0,Narrow?0:9,0);
                row.Button.PreviewKeyDown+=(s,e)=>{
                    if (Keyboard.Modifiers!=ModifierKeys.None || Invalid) return;
                    int target=0;
                    switch(e.Key)
                    {
                        case Key.Home: target=1; break;
                        case Key.End: target=10; break;
                        case Key.Up: target=Math.Max(slot-1,1); break;
                        case Key.Down: target=Math.Min(slot+1,10); break;
                        default: return;
                    }
                    e.Handled=true;
                    SelectBand(target);
                    bands[target-1].Button.Focus();
                };
                bands[i]=row;
                rows.Children.Add(row.Button);
            }
            return Ui.Box(rows,"BgRaised","Border","Card",8);
        }

        void SelectBand(int n)
        {
            if (Loading || Invalid) return;
            draft.Select(n);
            Refresh();
        }

        static string KindName(string id)
        {
            return id=="PK" ? Lang.T("峰值") : id=="LSC" ? Lang.T("低架") : Lang.T("高架");
        }

        FrameworkElement BandEditor()
        {
            bandTitle=Ui.Text("",16,"Text",true);
            bandSwitch=Ui.Switch("band-enabled",Lang.T("启用频段"),null,()=>{
                if (Invalid || Loading) return;
                draft.Toggle(draft.Selected);
                Refresh();
            });
            var header=Ui.Between(bandTitle,bandSwitch);
            var group=new System.Windows.Controls.Primitives.UniformGrid { Columns=3, Rows=1 };
            kinds.Clear();
            foreach(string id in new[]{"PK","LSC","HSC"})
            {
                var kind=id;
                string label=KindName(kind)+" "+kind;
                var b=Ui.Button("kind-"+kind,label,()=>{
                    if (Invalid || Loading) return;
                    draft.SetKind(kind); Refresh();
                },"Action",Ui.Center(Ui.Text(label,12,"Text",true)));
                b.Height=32;
                kinds.Add(id,b);
                group.Children.Add(b);
            }
            frequency=Field(ParameterSpec.Frequency,"tune-hz");
            gain=Field(ParameterSpec.Gain,"tune-gain");
            quality=Field(ParameterSpec.Q,"tune-q");
            var body=Ui.Stack(header,Ui.Space(Ui.Box(group,"BgSunken","Border","Control",3),0,4,0,6),
                Ui.Space(frequency.Content,0,Compact?4:9),Ui.Space(gain.Content,0,Compact?4:9),Ui.Space(quality.Content,0,Compact?4:9));
            var frame=Ui.Box(body,"BgRaised","Border","Card");
            frame.Padding=new Thickness(15,7,15,10);
            return frame;
        }

        FrameworkElement BandSection()
        {
            var table=BandList();
            var editor=BandEditor();
            if (Narrow) return Ui.Stack(table,Ui.Space(editor,0,10));
            var g=new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1.16,GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) });
            g.Children.Add(Ui.Space(table,0,0,6));
            Grid.SetColumn(editor,1);
            g.Children.Add(Ui.Space(editor,6));
            return g;
        }

        static string ShortValue(double value)
        {
            return value.ToString("0.####",CultureInfo.InvariantCulture);
        }

        void StyleRow(Row row,bool enabled,bool selected)
        {
            string color=selected ? "TextOnActive" : enabled ? "Text" : "Text2";
            foreach(var cell in new[]{row.Number,row.Type,row.Hz,row.Gain,row.Q})
            {
                Ui.Colorize(cell,TextBlock.ForegroundProperty,color);
                cell.FontWeight=selected || enabled ? FontWeights.Bold : FontWeights.Normal;
            }
            var brush=theme.Brush(selected?"TextOnActive":enabled?"Ok":"Text3");
            row.Light.Fill=enabled ? brush : Brushes.Transparent;
            row.Light.Stroke=brush;
            row.Button.Background=selected ? theme.Brush("SurfaceActive") : Brushes.Transparent;
            row.Button.IsTabStop=selected;
            row.Selected=selected;
            AutomationProperties.SetItemStatus(row.Button,selected?Lang.T("当前编辑"):"");
        }

        void RefreshBands(bool invalid)
        {
            for(int n=1;n<=10;n++)
            {
                var row=bands[n-1];
                var band=draft.Band(n);
                bool selected=n==draft.Selected;
                row.Button.IsEnabled=!invalid;
                if (row.Painted==null || row.Selected!=selected || row.Painted.On!=band.On)
                    StyleRow(row,band.On,selected);
                if (row.Matches(band)) continue;
                row.Painted=band;
                bool empty=!band.On && band.Kind=="PK" && band.Hz==632 && band.Gain==0 && band.Q==.707;
                row.Type.Text=empty ? Lang.T("关") : band.Kind;
                row.Hz.Text=empty ? "—" : ShortValue(band.Hz);
                row.Gain.Text=empty ? "—" : Poster.Signed(Math.Round(band.Gain,4));
                row.Q.Text=empty ? "—" : ShortValue(band.Q);
                string title=Lang.T("频段 ")+n+" · "+(band.On?Lang.T("开"):Lang.T("关"))+" · "+KindName(band.Kind)+" "+ParameterSpec.Format(band.Hz)+
                    " Hz · "+Poster.Signed(band.Gain)+" dB · Q "+ParameterSpec.Format(band.Q);
                row.Button.ToolTip=title;
                AutomationProperties.SetName(row.Button,title);
            }
            var current=draft.Band(draft.Selected);
            bandTitle.Text=Lang.T("频段 ")+current.Index.ToString("00")+(current.On?"":Lang.T("  ·  已关闭"));
            bandSwitch.IsChecked=current.On;
            bandSwitch.IsEnabled=!invalid && !Loading;
            AutomationProperties.SetName(bandSwitch,Lang.T("启用频段 ")+current.Index);
            AutomationProperties.SetItemStatus(bandSwitch,current.On?Lang.T("已启用"):Lang.T("已关闭"));
            foreach(var pair in kinds)
            {
                bool active=pair.Key==current.Kind;
                var b=pair.Value;
                b.Background=active ? theme.Brush("SurfaceActive") : Brushes.Transparent;
                Ui.Colorize((TextBlock)b.Content,TextBlock.ForegroundProperty,active?"TextOnActive":"Text2");
                AutomationProperties.SetItemStatus(b,active?Lang.T("已选"):"");
                b.IsEnabled=current.On && !invalid;
            }
            frequency.Display(current.Hz,current.On);
            gain.Display(current.Gain,current.On);
            quality.Display(current.Q,current.On);
        }
    }
}
