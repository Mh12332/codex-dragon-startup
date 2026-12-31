using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;

sealed partial class DragonStudio
{
    void OpenReadability(){
        if(libraryBusy)return;
        preview.StopMovie();UpdateMovieButton();
        var sheet=ReadingSheet();
        if(sheet.ShowDialog()==true){
            Build(page);
            LibraryStatus("阅读调整已保留到草稿，保存后生效。");
        }
    }
    internal Window ReadingSheet(){
        var start=comparing?initial:o;
        var key=LocalKey(start);
        var model=new ReadingReview(start,comparing?(baseline??colors.OriginalCopy()):colors,key,
            PreviewDark,showcase||comparing,Contrast);
        var label=start.NativeLaunch?"原生外观":key==null?(start.Enabled?"自选壁纸":"未启用聊天壁纸"):ThemeLabel(key)??"自选壁纸";
        var view=new ReadingPanel(this,model,label);
        return view.Window;
    }

    sealed class ReadingPanel
    {
        static readonly string[] names={"正文","代码","侧栏小字"};
        static readonly string[] icons={"\uE8D2","\uE943","\uE8FD"};
        readonly DragonStudio host;
        readonly ReadingReview review;
        readonly string theme;
        internal readonly Window Window;
        readonly TextBlock sub,legend,note;
        readonly Button[] regions=new Button[3],modes=new Button[2];
        readonly Button undo,keep,accept;
        readonly StackPanel samples;
        readonly StackPanel regionDetails;
        readonly UniformGrid comparison;
        readonly StackPanel method;
        readonly Border section;
        readonly DockPanel root;
        bool compact;
        readonly Brush warning;

        internal ReadingPanel(DragonStudio view,ReadingReview model,string name){
            host=view;review=model;theme=name;
            Window=host.Sheet("阅读建议",936,654);
            warning=Contrast?host.ink:B(host.o.DarkStudio?"#FFC489":"#994014");
            root=new DockPanel{Margin=new Thickness(25,18,25,17)};
            var top=new DockPanel();
            var switches=new StackPanel{Orientation=Orientation.Horizontal};
            for(int i=0;i<2;i++){
                bool dark=i==1;
                var button=modes[i]=host.CommandButton(dark?"\uE708":"\uE706",dark?"深色":"浅色",
                    ()=>{review.SetMode(dark);Refresh();});
                button.ToolTip="只切换检查样例，不改动 Codex 深浅模式";
                button.Padding=new Thickness(12,7,12,7);
                button.Margin=new Thickness(1);switches.Children.Add(button);
            }
            var pill=host.Card(switches,new Thickness(2));
            pill.CornerRadius=new CornerRadius(11);pill.VerticalAlignment=VerticalAlignment.Center;
            pill.Background=host.soft;
            Add(top,pill,Dock.Right);
            var heading=new StackPanel{Margin=new Thickness(0,0,10,0)};
            heading.Children.Add(Label("阅读建议",23,false));
            sub=Label("",12,true);
            sub.TextWrapping=TextWrapping.NoWrap;sub.TextTrimming=TextTrimming.CharacterEllipsis;
            sub.Margin=new Thickness(0,5,0,0);heading.Children.Add(sub);top.Children.Add(heading);
            Add(root,top,Dock.Top);

            var bottom=new DockPanel{Margin=new Thickness(0,14,0,0)};
            keep=host.Btn("保留到草稿",()=>{
                if(!review.Changed||review.ReadOnly)return;
                review.Keep(host.o);
                if(Window.IsVisible)Window.DialogResult=true;
            },true);
            keep.Margin=new Thickness(7,0,0,0);
            if(!review.ReadOnly)Add(bottom,keep,Dock.Right);
            var close=host.Btn(review.ReadOnly?"关闭":"取消",()=>Window.Close());
            close.IsCancel=true;close.Margin=new Thickness(0);Add(bottom,close,Dock.Right);
            undo=host.CommandButton("\uE7A7","撤回上一步",()=>{review.Undo();Refresh();});
            undo.ToolTip="仅撤回本次检查中最后采用的一项建议  (Ctrl+Z)";
            undo.Margin=new Thickness(0,0,8,0);
            if(!review.ReadOnly)Add(bottom,undo,Dock.Left);
            note=Label("",12,true);note.VerticalAlignment=VerticalAlignment.Center;
            note.Margin=new Thickness(0,0,5,0);bottom.Children.Add(note);
            Add(root,bottom,Dock.Bottom);

            var body=new StackPanel{Margin=new Thickness(0,0,5,0)};
            var scroll=new ScrollViewer{HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=body};
            var choices=new UniformGrid{Columns=3,Margin=new Thickness(-4,17,-4,13)};
            for(int i=0;i<regions.Length;i++){
                int zone=i;
                var button=regions[i]=host.Btn("",()=>{review.Select(zone);Refresh();});
                button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                button.Margin=new Thickness(4,0,4,0);button.BorderThickness=new Thickness(1);
                button.ToolTip="查看"+names[i]+"用色与建议  (Ctrl+"+(i+1)+")\n折线为从左至右 32 段各自的最低对比度，虚线为 4.5 ∶ 1。";
                choices.Children.Add(button);
            }
            body.Children.Add(choices);
            samples=new StackPanel();
            section=host.Card(samples,new Thickness(18,14,18,16));body.Children.Add(section);
            regionDetails=new StackPanel();samples.Children.Add(regionDetails);
            comparison=new UniformGrid{Columns=2,Margin=new Thickness(-5,11,-5,0)};
            samples.Children.Add(comparison);
            var action=new DockPanel{Margin=new Thickness(0,12,0,0)};
            accept=host.Btn("采用建议",()=>{review.Apply();Refresh();});
            accept.Margin=new Thickness(10,0,0,0);accept.VerticalAlignment=VerticalAlignment.Center;
            accept.Background=host.tint;accept.Foreground=host.link;
            Add(action,accept,Dock.Right);
            legend=Label("",12,true);legend.VerticalAlignment=VerticalAlignment.Center;
            action.Children.Add(legend);samples.Children.Add(action);
            method=new StackPanel{Margin=new Thickness(2,13,2,0)};
            body.Children.Add(method);
            root.Children.Add(scroll);
            var shell=new Border{Background=Window.Background,Child=root};
            Window.Content=shell;
            Window.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(Keyboard.Modifiers!=ModifierKeys.Control)return;
                if(e.Key>=Key.D1&&e.Key<=Key.D3){
                    e.Handled=true;
                    review.Select(e.Key-Key.D1);Refresh();regions[review.Selected].Focus();
                }else if(e.Key==Key.Z&&!e.IsRepeat&&review.CanUndo){
                    e.Handled=true;review.Undo();Refresh();
                }
            };
            shell.SizeChanged+=delegate{
                bool narrow=shell.ActualWidth<740;
                if(narrow!=compact){compact=narrow;Refresh();}
            };
            Refresh();
        }
        TextBlock Label(string text,double size,bool quiet=false){
            var label=host.Text(text,size,quiet);label.Margin=new Thickness();return label;
        }
        void Summary(int n){
            var sample=review.Regions[n];var card=regions[n];bool chosen=n==review.Selected;
            bool low=sample.Available&&sample.Minimum<Readability.Target;
            card.Background=chosen?host.tint:host.surface;
            card.Foreground=host.ink;
            card.BorderBrush=chosen?host.link:host.edge;
            card.Padding=compact?new Thickness(10,9,10,9):new Thickness(15,12,15,12);
            var panel=new StackPanel();
            var row=new DockPanel();
            if(!compact){
                var icon=Symbol(icons[n],15);icon.Foreground=chosen?host.link:host.muted;
                icon.Margin=new Thickness(0,0,7,0);Add(row,icon,Dock.Left);
            }
            string mark=!sample.Available?"未估算":low?"偏低":"充足";
            var status=Label(mark,12,true);status.Foreground=low?warning:host.muted;
            if(!compact)Add(row,status,Dock.Right);
            var title=Label(names[n],14);
            title.FontWeight=FontWeights.SemiBold;
            title.Foreground=chosen?host.link:host.ink;
            row.Children.Add(title);panel.Children.Add(row);
            var number=Label(sample.Number,compact?18:23);
            number.FontFamily=new FontFamily("Segoe UI Semibold, Microsoft YaHei UI");
            number.Foreground=low?warning:host.ink;
            number.Margin=new Thickness(0,5,0,4);
            panel.Children.Add(number);
            if(compact)panel.Children.Add(status);
            else if(sample.Available)
                panel.Children.Add(new ProfileLine(sample,low?warning:host.link,host.muted){Height=35});
            card.Content=panel;
            AutomationProperties.SetName(card,names[n]+"  "+sample.Number+"  "+mark+(chosen?"  已选中":""));
        }
        Border Swatch(string caption,Readability.Sample sample,Readability.Sample position){
            var panel=new StackPanel();
            var summary=new DockPanel();
            var ratio=Label(sample.Number,13);ratio.FontWeight=FontWeights.SemiBold;
            Add(summary,ratio,Dock.Right);summary.Children.Add(Label(caption,12,true));
            panel.Children.Add(summary);
            var content=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            string[] example=sample.Section==0?
                new[]{"夜色落在月亮的另一面。","日月之间，留出一行空白。"}:
                sample.Section==1?new[]{"const mode = \""+(review.Dark?"night":"day")+"\"","applyTheme(mode)"}:
                new[]{"最近打开的项目","观测手记     ·     12 分钟前"};
            foreach(string line in example){
                var label=Label(line,compact?14:sample.Section==1?16:15);
                label.TextWrapping=TextWrapping.NoWrap;
                label.FontWeight=FontWeights.Normal;
                label.Foreground=new SolidColorBrush(sample.Foreground){Opacity=sample.Opacity};
                label.Margin=new Thickness(0,3,0,3);
                if(sample.Section==1)label.FontFamily=new FontFamily("Consolas");
                content.Children.Add(label);
            }
            var frame=new Border{Background=sample.BackgroundAt(position),BorderBrush=host.edge,BorderThickness=new Thickness(1),
                Padding=compact?new Thickness(10):new Thickness(18,13,16,13),CornerRadius=new CornerRadius(9),
                Height=compact?83:117,Margin=new Thickness(0,6,0,0)};
            frame.Child=new Viewbox{Child=content,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,
                HorizontalAlignment=HorizontalAlignment.Left};
            panel.Children.Add(frame);
            return new Border{Child=panel,Margin=new Thickness(5,0,5,0)};
        }
        void Refresh(){
            var current=review.Current;
            var layer=current.Layer;
            bool low=current.Low>0;
            root.Margin=compact?new Thickness(16,13,16,15):new Thickness(25,18,25,17);
            section.Padding=compact?new Thickness(12):new Thickness(18,14,18,16);
            sub.Text=theme+(layer.Poster?"  ·  影片封面":layer.Chat?"  ·  壁纸取样":"  ·  纯色正文")+
                (review.Effective.LongRead?"  ·  长时间阅读":"")+"  ·  "+(review.Dark?"深色":"浅色");
            sub.ToolTip=sub.Text;
            for(int i=0;i<2;i++){
                bool selected=(i==1)==review.Dark;
                modes[i].Background=selected?host.surface:Brushes.Transparent;
                modes[i].Foreground=selected?host.link:host.muted;
                modes[i].FontWeight=selected?FontWeights.SemiBold:FontWeights.Normal;
                modes[i].BorderBrush=selected?host.edge:Brushes.Transparent;
                modes[i].BorderThickness=new Thickness(1);
            }
            for(int i=0;i<3;i++)Summary(i);
            regionDetails.Children.Clear();
            regionDetails.Children.Add(Label(review.Heading,17));
            var advice=Label(review.Advice,13,true);
            advice.Margin=new Thickness(0,5,0,0);regionDetails.Children.Add(advice);
            comparison.Children.Clear();
            var previous=review.Previous;
            comparison.Columns=review.Proposed==null&&previous==null?1:2;
            comparison.Visibility=current.Available?Visibility.Visible:Visibility.Collapsed;
            if(current.Available){
                string suffix=compact?"":" · "+names[review.Selected];
                if(previous!=null)comparison.Children.Add(Swatch("采用前"+suffix,previous,previous));
                comparison.Children.Add(Swatch((previous!=null?"已采用":"当前")+suffix,current,previous??current));
                if(review.Proposed!=null)comparison.Children.Add(Swatch("采用后"+suffix,review.Proposed,current));
            }
            bool restore=accept.IsKeyboardFocusWithin&&!review.CanApply || undo.IsKeyboardFocusWithin&&!review.CanUndo;
            accept.Visibility=review.CanApply?Visibility.Visible:Visibility.Collapsed;
            undo.IsEnabled=review.CanUndo;keep.IsEnabled=review.Changed&&!review.ReadOnly;
            if(restore)regions[review.Selected].Focus();
            note.Text=review.ReadOnly?(host.comparing?"查看原样 · 只读":"仅供预览，未修改设置"):
                compact?(review.Changed?"待保留":""):review.Changed?"已采用的调整仍在本窗口，保留后才会进入草稿。":"切换样例不会改变客户端的深浅模式。";
            method.Children.Clear();
            string measured=current.Available?current.Count.ToString("N0")+" 个取样点":"";
            if(low)measured+="  ·  "+current.Low.ToString("N0")+" 个低于参考线";
            legend.Text=review.Scope+(review.Scope!=""&&measured!=""?"    ·    ":"")+measured;
            if(review.Unavailable)return;
            string explain=review.Selected==0?"正文按普通前景色计算，未计入标题、链接和文字抗锯齿。":
                review.Selected==1?"代码使用普通字符，未开启保护时按透明底估算。实际语法色和原生底板可能不同。":
                (layer.Side?"侧栏按预览中的小字估算。":"原生侧栏按预览底色和小字估算。")+"实际主题、选中状态和时间标签可能不同。";
            var detail=Label("取样说明    以 1040 × 648 的本机预览估算各区最低对比度。4.5 ∶ 1 为普通文字参考线。",12,true);
            detail.LineHeight=20;method.Children.Add(detail);
            if(!compact){
                var guide=Label("折线从左到右标出每段的最低值，虚线为参考线。样例截取当前画面中对比度最低的位置附近。",12,true);
                guide.LineHeight=20;method.Children.Add(guide);
            }
            var caveat=Label(explain+(layer.Poster?" 动态画面仅取封面。":""),12,true);
            caveat.LineHeight=20;method.Children.Add(caveat);
        }
    }
    sealed class ProfileLine:FrameworkElement
    {
        readonly Readability.Sample sample;
        readonly Brush stroke,axis;
        internal ProfileLine(Readability.Sample data,Brush line,Brush rule){sample=data;stroke=line;axis=rule;}
        protected override void OnRender(DrawingContext d){
            var data=sample.Profile;
            Func<double,double> y=ratio=>ActualHeight-2-(ActualHeight-4)*(ratio-1)/20;
            double threshold=y(Readability.Target);
            d.PushOpacity(.55);
            d.DrawLine(new Pen(axis,1){DashStyle=DashStyles.Dash},new Point(0,threshold),new Point(ActualWidth,threshold));
            d.Pop();
            var path=new StreamGeometry();
            using(var c=path.Open()){
                c.BeginFigure(new Point(0,y(data[0])),false,false);
                for(int i=1;i<data.Length;i++)c.LineTo(new Point(i*ActualWidth/(data.Length-1),y(data[i])),true,true);
            }
            path.Freeze();
            d.DrawGeometry(null,new Pen(stroke,1.7){LineJoin=PenLineJoin.Round},path);
        }
    }
}
