using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace WolfBrowser;
internal sealed partial class Browser
{
    sealed class TabGesture
    {
        public Tab Tab;
        public Point Start;
        public Tab[] Order;
        public double[] Left,Width;
        public int Original,Target;
        public bool Dragging;
        public TabGesture(Tab tab,Point start,Tab[] order,double[] left,double[] width,int index)
        {Tab=tab;Start=start;Order=order;Left=left;Width=width;Original=Target=index;}
    }
    TabGesture? tabGesture;
    static TranslateTransform HeaderMotion(Tab t)
    {
        if(t.Header.RenderTransform is TranslateTransform transform)return transform;
        var motion=new TranslateTransform();
        t.Header.RenderTransform=motion;return motion;
    }
    static void SetHeaderOffset(Tab t,double target,bool animate)
    {
        var motion=HeaderMotion(t);
        double baseX=(double)motion.GetAnimationBaseValue(TranslateTransform.XProperty);
        if(animate&&Math.Abs(baseX-target)<0.05)return;
        double from=motion.X;
        motion.BeginAnimation(TranslateTransform.XProperty,null);motion.X=target;
        if(animate&&SystemParameters.MenuAnimation&&Math.Abs(from-target)>0.5)
            motion.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(from,target,TimeSpan.FromMilliseconds(145)){
                EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop
            });
    }
    void BeginTabGesture(Tab t,MouseButtonEventArgs e)
    {
        CancelTabGesture();Select(t);
        foreach(var item in tabs){SetHeaderOffset(item,0,false);Panel.SetZIndex(item.Header,0);}
        strip.UpdateLayout();
        var order=tabs.ToArray();int index=Array.IndexOf(order,t);if(index<0)return;
        var left=new double[order.Length];var width=new double[order.Length];double x=0;
        for(int j=0;j<order.Length;j++){
            var h=order[j].Header;left[j]=x+h.Margin.Left;
            width[j]=h.ActualWidth+h.Margin.Left+h.Margin.Right;
            x+=width[j];
        }
        tabGesture=new TabGesture(t,e.GetPosition(strip),order,left,width,index);
        if(!t.Header.CaptureMouse()){tabGesture=null;return;}
        e.Handled=true;
    }
    void MoveTabGesture(MouseEventArgs e)
    {
        var g=tabGesture;if(g==null)return;
        if(e.LeftButton!=MouseButtonState.Pressed){CompleteTabGesture(false);return;}
        if(g.Order.Length!=tabs.Count||!g.Order.SequenceEqual(tabs)){CancelTabGesture();return;}
        var pt=e.GetPosition(strip);var delta=pt-g.Start;
        if(!g.Dragging){
            if(Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance)return;
            g.Dragging=true;Panel.SetZIndex(g.Tab.Header,1000);
        }
        var windowPoint=e.GetPosition(this);
        if(pt.Y<-30||pt.Y>strip.ActualHeight+30||windowPoint.X<-20||windowPoint.X>ActualWidth+20){
            var tab=g.Tab;CompleteTabGesture(false,false);
            int index=tabs.IndexOf(tab);if(index>=0&&!tab.Closed&&!closing)DragOrDetach(tab,index);
            e.Handled=true;return;
        }
        int first=g.Original,last=g.Original;
        while(first>0&&g.Order[first-1].Pinned==g.Tab.Pinned)first--;
        while(last+1<g.Order.Length&&g.Order[last+1].Pinned==g.Tab.Pinned)last++;
        double ownWidth=g.Tab.Header.ActualWidth;
        double offset=Math.Clamp(delta.X,g.Left[first]-g.Left[g.Original],g.Left[last]+g.Order[last].Header.ActualWidth-ownWidth-g.Left[g.Original]);
        SetHeaderOffset(g.Tab,offset,false);
        double center=g.Left[g.Original]+offset+ownWidth/2;
        int target=g.Original;
        for(int j=g.Original+1;j<=last;j++){
            if(center>=g.Left[j]+g.Order[j].Header.ActualWidth/2)target=j;else break;
        }
        for(int j=g.Original-1;j>=first;j--){
            if(center<=g.Left[j]+g.Order[j].Header.ActualWidth/2)target=j;else break;
        }
        g.Target=target;
        for(int j=0;j<g.Order.Length;j++){
            if(j==g.Original)continue;
            double shift=target>g.Original&&j>g.Original&&j<=target?-g.Width[g.Original]:
                target<g.Original&&j>=target&&j<g.Original?g.Width[g.Original]:0;
            SetHeaderOffset(g.Order[j],shift,true);
        }
        e.Handled=true;
    }
    void CancelTabGesture()=>CompleteTabGesture(false);
    void CompleteTabGesture(bool commit,bool animate=true)
    {
        var g=tabGesture;if(g==null)return;
        tabGesture=null;
        if(g.Tab.Header.IsMouseCaptured)g.Tab.Header.ReleaseMouseCapture();
        bool valid=g.Order.Length==tabs.Count&&g.Order.SequenceEqual(tabs)&&!g.Tab.Closed;
        bool reorder=commit&&g.Dragging&&valid&&g.Original!=g.Target;
        if(!reorder){
            foreach(var item in g.Order){SetHeaderOffset(item,0,animate);Panel.SetZIndex(item.Header,0);}
            return;
        }
        // Keep live WebView2 controls in place: only the tab header is reordered.
        var positions=new Dictionary<Tab,double>();
        for(int j=0;j<g.Order.Length;j++)positions[g.Order[j]]=g.Left[j]+HeaderMotion(g.Order[j]).X;
        foreach(var item in g.Order)SetHeaderOffset(item,0,false);
        tabs.RemoveAt(g.Original);tabs.Insert(g.Target,g.Tab);
        strip.Children.Remove(g.Tab.Header);strip.Children.Insert(g.Target,g.Tab.Header);
        strip.UpdateLayout();
        double x=0;
        foreach(var item in tabs){
            double newLeft=x+item.Header.Margin.Left;
            double from=positions[item]-newLeft;
            SetHeaderOffset(item,from,false);SetHeaderOffset(item,0,animate);
            Panel.SetZIndex(item.Header,0);
            x+=item.Header.ActualWidth+item.Header.Margin.Left+item.Header.Margin.Right;
        }
    }
}
