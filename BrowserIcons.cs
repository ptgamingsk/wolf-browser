using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace WolfBrowser;
internal sealed partial class Browser
{
    static FrameworkElement MenuIcon(string name,Brush? color=null,double size=18)
    {
        string path=name switch{
            "back"=>"M15,4 L7,12 L15,20 M7,12 H22",
            "forward"=>"M9,4 L17,12 L9,20 M2,12 H17",
            "reload"=>"M20,9 A8,8 0 1 0 20,16 M20,3 V9 H14",
            "home"=>"M2,11 L12,3 L22,11 M5,10 V21 H10 V15 H14 V21 H19 V10",
            "chevron"=>"M5,9 L12,16 L19,9",
            "plus"=>"M12,4 V20 M4,12 H20",
            "menu"=>"M12,4 H12.1 M12,12 H12.1 M12,20 H12.1",
            "tab"=>"M3,5 H21 V19 H3 Z M3,9 H21 M12,11 V17 M9,14 H15",
            "window"=>"M3,4 H21 V20 H3 Z M3,8 H21 M12,11 V17 M9,14 H15",
            "private"=>"M3,11 H21 M6,11 L8,4 H16 L18,11 M4,15 H10 V19 H4 Z M14,15 H20 V19 H14 Z M10,16 H14",
            "user"=>"M12,3 A4,4 0 1 0 12.01,3 M4,21 V18 Q4,13 12,13 Q20,13 20,18 V21 Z",
            "key"=>"M8,3 A5,5 0 1 0 8,13 A5,5 0 0 0 8,3 M12,12 L21,21 M17,17 L20,14",
            "history"=>"M4,9 A9,9 0 1 1 4,16 M4,3 V9 H10 M12,7 V12 L16,14",
            "download"=>"M12,3 V15 M7,10 L12,15 L17,10 M4,16 V21 H20 V16",
            "star"=>"M12,3 L15,9 L22,10 L17,15 L18,22 L12,18 L6,22 L7,15 L2,10 L9,9 Z",
            "shield"=>"M12,3 L20,6 V12 Q20,18 12,22 Q4,18 4,12 V6 Z M8,12 L11,15 L16,9",
            "speed"=>"M3,18 A9,9 0 1 1 21,18 Z M12,12 L17,7",
            "palette"=>"M12,3 A9,9 0 1 0 12,21 Q16,21 14,17 Q13,15 16,15 H19 Q22,15 21,10 A9,9 0 0 0 12,3 M7,8 H7.1 M12,6 H12.1 M17,9 H17.1",
            "search"=>"M10,3 A7,7 0 1 0 10.01,3 M15,15 L21,21",
            "globe"=>"M12,3 A9,9 0 1 0 12.01,3 M3,12 H21 M12,3 Q5,12 12,21 Q19,12 12,3",
            "power"=>"M12,2 V12 M6,5 A9,9 0 1 0 18,5",
            "language"=>"M3,5 H13 M8,2 V5 M5,8 Q8,14 13,16 M11,6 Q10,12 3,16 M13,21 L18,10 L23,21 M15,17 H21",
            "monitor"=>"M3,4 H21 V17 H3 Z M12,17 V21 M7,21 H17",
            "reset"=>"M4,10 A9,9 0 1 1 5,18 M4,3 V10 H11",
            "puzzle"=>"M3,4 H9 Q9,1 12,1 Q15,1 15,4 H21 V10 Q17,10 17,13 Q17,16 21,16 V21 H15 Q15,17 12,17 Q9,17 9,21 H3 V15 Q7,15 7,12 Q7,9 3,9 Z",
            "keyboard"=>"M2,5 H22 V19 H2 Z M5,9 H7 M9,9 H11 M13,9 H15 M17,9 H19 M5,13 H7 M9,13 H11 M13,13 H15 M17,13 H19 M7,16 H17",
            "info"=>"M12,3 A9,9 0 1 0 12.01,3 M12,10 V17 M12,7 H12.1",
            "trash"=>"M4,6 H20 M9,6 V3 H15 V6 M6,6 L7,21 H17 L18,6 M10,10 V17 M14,10 V17",
            "print"=>"M7,8 V3 H17 V8 M6,17 H3 V8 H21 V17 H18 M7,14 H17 V21 H7 Z M17,11 H18",
            "fullscreen"=>"M9,3 H3 V9 M15,3 H21 V9 M21,15 V21 H15 M3,15 V21 H9",
            "code"=>"M8,5 L2,12 L8,19 M16,5 L22,12 L16,19 M14,3 L10,21",
            "sound"=>"M3,9 H7 L12,4 V20 L7,15 H3 Z M16,8 Q22,12 16,16",
            "settings"=>"M12,8 A4,4 0 1 0 12.01,8 M9,3 H15 L16,6 L20,7 L22,12 L20,16 L16,17 L15,21 H9 L8,17 L4,16 L2,12 L4,7 L8,6 Z",
            "exit"=>"M12,4 H3 V20 H12 M11,12 H22 M18,8 L22,12 L18,16",
            "folder"=>"M3,5 H10 L12,8 H21 V20 H3 Z",
            "sync"=>"M3,10 A9,9 0 0 1 19,5 L21,8 M21,3 V8 H16 M21,14 A9,9 0 0 1 5,19 L3,16 M3,21 V16 H8",
            _=>"M12,3 A9,9 0 1 0 12.01,3"
        };
        var canvas=new Canvas{Width=24,Height=24};
        canvas.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(path),Stroke=color??Green,StrokeThickness=1.65,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round});
        return new Viewbox{Width=size,Height=size,Child=canvas,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
    }
    Button ToolbarIcon(string icon,string tooltip,Action action,double width=36){var b=Btn("",tooltip,action,width);b.Content=MenuIcon(icon,White,18);return b;}
    static string SettingsIcon(string section)=>section switch{
        "Ty a WOLF"=>"user","Heslá a automatické vypĺňanie"=>"key","Súkromie a zabezpečenie"=>"shield","Výkon"=>"speed","Vzhľad"=>"palette","Vyhľadávač"=>"search","Predvolený prehliadač"=>"globe","Pri spustení"=>"power","Jazyk"=>"language","Stiahnuté súbory"=>"download","Systém"=>"monitor","Obnoviť nastavenia"=>"reset","Rozšírenia"=>"puzzle","Klávesové skratky"=>"keyboard","O prehliadači"=>"info",_=>"settings"};
}
