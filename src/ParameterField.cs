using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Controls;

namespace PocketEQ
{
    // Keep the precise typed value until a slider actually moves. Frequency
    // and Q use logarithmic travel, while both gain controls use linear dB.
    internal sealed class ParameterField
    {
        internal readonly ParameterSpec Spec;
        internal readonly TextBox Box;
        internal readonly Slider Bar;
        internal readonly FrameworkElement Content;
        internal bool Invalid { get; private set; }
        readonly Action<ParameterField,double?> changed;
        readonly TuningDraft draft;
        bool updating, typing;
        double current;

        internal ParameterField(TuningDraft document,ParameterSpec spec,string id,Action<ParameterField,double?> notify)
        {
            Spec=spec;
            draft=document;
            changed=notify;
            string label=spec.Label+(spec.Unit.Length>0 ? "  "+spec.Unit : "");
            Box=Ui.Input(id,label,"",18);
            Box.ToolTip=spec.Hint;
            Box.Width=108;
            Box.MinHeight=30;
            Box.Height=32;
            Box.VerticalContentAlignment=VerticalAlignment.Center;
            Box.Padding=new Thickness(7,2,7,2);
            Box.TextAlignment=TextAlignment.Right;
            Box.IsUndoEnabled=false;
            Box.TextChanged+=(s,e)=>Typed();
            Box.LostKeyboardFocus+=(s,e)=>Finish();
            Box.PreviewKeyDown+=EditKey;
            Box.GotKeyboardFocus+=(s,e)=>Box.SelectAll();
            Bar=Ui.Identify(new Slider { Minimum=Position(spec.Min), Maximum=Position(spec.Max) },
                id+"-slider",label);
            Bar.SetResourceReference(FrameworkElement.StyleProperty,"TuneSlider");
            Bar.SmallChange=Log ? .01 : .1;
            Bar.LargeChange=Log ? .1 : 1;
            Bar.ValueChanged+=(s,e)=>Moved();
            Bar.PreviewMouseLeftButtonDown+=(s,e)=>draft.BeginGesture();
            Bar.AddHandler(UIElement.MouseLeftButtonUpEvent,new MouseButtonEventHandler((s,e)=>draft.EndGesture()),true);
            Bar.LostMouseCapture+=(s,e)=>draft.EndGesture();
            var text=Ui.Text(label,12.5,"Text",true);
            if (spec==ParameterSpec.Preamp)
            {
                var row=new DockPanel();
                row.Children.Add(Ui.Space(text,0,0,12));
                DockPanel.SetDock(Box,Dock.Right);
                row.Children.Add(Ui.Space(Box,12));
                Bar.VerticalAlignment=VerticalAlignment.Center;
                row.Children.Add(Bar);
                Content=row;
            }
            else Content=Ui.Stack(Ui.Between(text,Box),Ui.Space(Bar,0,2));
        }

        bool Log { get { return Spec==ParameterSpec.Frequency || Spec==ParameterSpec.Q; } }
        double Position(double value) { return Log ? Math.Log10(value) : value; }

        void Mark(bool error)
        {
            Invalid=error;
            Box.Tag=error?"Invalid":null;
            AutomationProperties.SetHelpText(Box,Spec.Hint);
            AutomationProperties.SetItemStatus(Box,error?Lang.T("请输入有效数值"):"");
        }

        internal void Display(double value,bool enabled=true)
        {
            updating=true;
            try
            {
                current=value;
                Bar.IsEnabled=Box.IsEnabled=enabled;
                Bar.Value=Position(value);
                string number=ParameterSpec.Format(value);
                Bar.ToolTip=number+" "+Spec.Unit;
                AutomationProperties.SetItemStatus(Bar,(string)Bar.ToolTip);
                if (!typing && !Invalid && Box.Text!=number) Box.Text=number;
            }
            finally { updating=false; }
        }

        void Typed()
        {
            if (updating) return;
            double next;
            Mark(!Spec.TryRead(Box.Text,out next));
            typing=true;
            try
            {
                if (Box.IsKeyboardFocused) draft.BeginGesture();
                changed(this,Invalid ? (double?)null : next);
            }
            finally { typing=false; }
        }

        internal void RevertInvalid()
        {
            Mark(false);
            Display(current,Box.IsEnabled);
        }

        internal void Restore(string input,bool invalid)
        {
            updating=true;
            try { Mark(invalid); Box.Text=input; }
            finally { updating=false; }
        }

        void Finish()
        {
            draft.EndGesture();
            if (!Invalid) Display(current,Box.IsEnabled);
        }

        void EditKey(object sender,KeyEventArgs e)
        {
            if (e.Key==Key.Enter)
            {
                Finish();
                Box.SelectAll();
                e.Handled=true;
            }
            if (e.Key!=Key.Up && e.Key!=Key.Down) return;
            double delta = Spec==ParameterSpec.Frequency ? 1 : Spec==ParameterSpec.Q ? .01 : .1;
            if (Keyboard.Modifiers==ModifierKeys.Shift) delta*=10;
            double next=Math.Round(current+(e.Key==Key.Up ? delta : -delta),8);
            Box.Text=ParameterSpec.Format(Math.Max(Spec.Min,Math.Min(next,Spec.Max)));
            Box.SelectAll();
            e.Handled=true;
        }

        void Moved()
        {
            if (updating || !Bar.IsEnabled) return;
            double value=Log?Math.Pow(10,Bar.Value):Bar.Value;
            value=Math.Round(value,Spec==ParameterSpec.Frequency?0:Spec==ParameterSpec.Q?2:1);
            Mark(false);
            changed(this,Math.Max(Spec.Min,Math.Min(value,Spec.Max)));
        }
    }
}
