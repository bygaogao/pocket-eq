using System.Windows;
using System.Windows.Media;

namespace PocketEQ
{
    // Respect Windows contrast colors even when a different skin is selected.
    // Keep the user's preference intact so switching back restores it.
    internal sealed class ContrastColors
    {
        internal readonly SolidColorBrush Canvas,Ink,Selection,SelectedText;

        internal ContrastColors(SolidColorBrush canvas,SolidColorBrush ink,
            SolidColorBrush selection,SolidColorBrush selectedText)
        {
            Canvas=canvas;
            Ink=ink;
            Selection=selection;
            SelectedText=selectedText;
        }

        internal static ContrastColors Current()
        {
#if TESTS
            return null; // Tests inject light and dark color pairs directly.
#else
            return SystemParameters.HighContrast ? new ContrastColors(
                SystemColors.WindowBrush,SystemColors.WindowTextBrush,
                SystemColors.HighlightBrush,SystemColors.HighlightTextBrush) : null;
#endif
        }

        static void Assign(ResourceDictionary map,Brush brush,string names)
        {
            foreach (string name in names.Split(' ')) map["Brush."+name]=brush;
        }

        internal ResourceDictionary Map(ResourceDictionary basis)
        {
            var map=new ResourceDictionary();
            map.MergedDictionaries.Add(basis);
            Assign(map,Canvas,"BgDesktopApp BgRaised BgSunken SurfaceHover SurfacePress BtnBg BtnHover "+
                "AccentInk AccentSoft OkSoft WarnSoft UnknownSoft DangerSoft FocusHalo BrandPaper BrandPaper2 BrandAccentSoft");
            Assign(map,Ink,"Text Text2 Text3 Border BorderStrong PanelBorder Accent AccentText Mark Focus Ok "+
                "Warn WarnLine Unknown UnknownLine Danger DangerLine BtnText BtnBorder Slot1 Slot2 Slot3 "+
                "BrandInk BrandAccent BrandAccentDeep BrandRule BrandTileStroke");
            Assign(map,Selection,"SurfaceActive ActionBg ActionHover");
            Assign(map,SelectedText,"TextOnActive TextOnActive2 ActionText");
            map["Brush.WarnHatch"]=Brushes.Transparent;
            return map;
        }
    }
}
