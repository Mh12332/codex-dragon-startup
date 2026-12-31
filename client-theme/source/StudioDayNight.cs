using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Opt=ChatWallpaper.Options;

// Work on detached drafts. Switching sides never calls ChooseMode or touches
// the connected client. The main editor owns the only commit operation.
sealed partial class DragonStudio
{
    void OpenPair(){
        if(libraryBusy||comparing)return;
        if(o.NativeLaunch||!o.Enabled||o.Strength<=0){LibraryStatus("请先选择并启用一套聊天壁纸。");return;}
        preview.StopMovie();UpdateMovieButton();
        var key=LocalKey(o);
        var sheet=PairSheet(key,value=>o.LocalProfiles=value);
        if(sheet.ShowDialog()==true){
            Build(page);
            LibraryStatus("已更新昼夜草稿，保存后随客户端深浅模式切换。");
        }
    }

    internal Window PairSheet(string key,Action<string> accept){
        var win=Sheet("昼夜对照",1160,754);
        var draft=new Opt[2];var enabled=new bool[2];
        var cells=new Border[2];var samples=new StudioPreview[2];
        var tags=new TextBlock[2];var selectors=new Button[2];
        var body=new DockPanel{Margin=new Thickness(24,16,24,16)};
        var head=new DockPanel();
        var badge=Text("仅在本机  ·  不切换客户端",12);badge.Foreground=link;
        badge.VerticalAlignment=VerticalAlignment.Center;
        Add(head,new Border{Background=tint,CornerRadius=new CornerRadius(9),Padding=new Thickness(11,1,11,0),
            VerticalAlignment=VerticalAlignment.Center,Child=badge},Dock.Right);
        var title=Text("昼夜对照   /   "+(key==null?"当前壁纸":ThemeLabel(key)??"自选壁纸"),21);
        title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;
        head.Children.Add(title);Add(body,head,Dock.Top);
        var footer=new DockPanel{Margin=new Thickness(0,12,0,0)};
        TextBlock note=null;
        var confirm=Btn("保留到草稿",()=>{
            string next;
            try{next=DayNight.Write(o.LocalProfiles,key,enabled[0]?draft[0]:null,enabled[1]?draft[1]:null);}
            catch(InvalidOperationException ex){note.Text=ex.Message;note.Foreground=NoticeBrush;return;}
            accept(next);if(win.IsVisible)win.DialogResult=true;
        },true);
        confirm.IsEnabled=key!=null&&!showcase;
        confirm.Margin=new Thickness(6,2,0,2);confirm.Padding=new Thickness(17,10,17,10);
        Add(footer,confirm,Dock.Right);
        var cancel=Btn("关闭",()=>win.DialogResult=false);cancel.IsCancel=true;
        Add(footer,cancel,Dock.Right);
        note=Text(showcase?"体验模式 · 本次调整不会保存":key==null?"请先将此壁纸存入「我的主题」。":
            o.LongRead?"长读已开，预览叠加阅读保护。关闭长读后还原此处参数。":
            o.DuoFrame||o.PortraitFrame?"构图优先保护人物。位置和缩放在全景下完整生效。":"选择一侧调整。保留到草稿后，在主窗口保存生效。",12,true);
        note.VerticalAlignment=VerticalAlignment.Center;footer.Children.Add(note);Add(body,footer,Dock.Bottom);
        var stack=new DockPanel();
        var content=new ScrollViewer{Content=stack,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        body.Children.Add(content);
        int active=PreviewDark?1:0;bool narrow=false,peeking=false;
        var grid=new UniformGrid{Columns=2,Rows=1,Margin=new Thickness(0,12,0,12)};
        Add(stack,grid,Dock.Top);
        var editor=new StackPanel();
        var tools=new WrapPanel{Margin=new Thickness(0,0,0,5)};
        editor.Children.Add(tools);
        var controls=new UniformGrid{Columns=4};
        editor.Children.Add(controls);
        var controlsPanel=Card(editor,new Thickness(16,10,13,10));stack.Children.Add(controlsPanel);
        Action<int> paintSide=i=>{
                samples[i].Value=ReadingPreview(draft[i]);samples[i].InvalidateVisual();
                cells[i].Visibility=narrow&&i!=(peeking?1-active:active)?Visibility.Collapsed:Visibility.Visible;
                cells[i].BorderBrush=i==active?link:edge;
                tags[i].Text=enabled[i]?"独立方案":"随通用设置";
                tags[i].Foreground=i==active?link:muted;
                selectors[i].Background=i==active?tint:Brushes.Transparent;
                selectors[i].Foreground=i==active?link:muted;
                selectors[i].FontWeight=i==active?FontWeights.SemiBold:FontWeights.Normal;
        };
        Action paint=()=>{paintSide(0);paintSide(1);};
        Action rebuild=null;
        for(int i=0;i<2;i++){
            int index=i;bool dark=i==1;
            var resolved=DayNight.Resolve(o,dark,key);
            enabled[i]=resolved!=o;draft[i]=resolved.Copy();draft[i].DarkStudio=dark;
            var panel=new DockPanel();
            var cap=new DockPanel{Margin=new Thickness(3,2,3,10)};
            var marker=Symbol(dark?"\uE708":"\uE706",17);
            marker.Foreground=Contrast?link:B(dark?(o.DarkStudio?"#CEB6FF":"#6A4CB0"):(o.DarkStudio?"#FFD28A":"#9B520E"));
            marker.Margin=new Thickness(0,0,8,0);Add(cap,marker,Dock.Left);
            var name=Text(dark?"夜间  ·  深色":"日间  ·  浅色",15);
            name.FontWeight=FontWeights.SemiBold;name.Margin=new Thickness();Add(cap,name,Dock.Left);
            tags[i]=Text("",12);tags[i].HorizontalAlignment=HorizontalAlignment.Right;
            tags[i].Margin=new Thickness();tags[i].VerticalAlignment=VerticalAlignment.Center;
            cap.Children.Add(tags[i]);Add(panel,cap,Dock.Top);
            var sample=samples[i]=new StudioPreview{Width=830,Height=540,LayoutScale=.56,SideFraction=.23,
                Conversation=true,Dark=dark,Value=draft[i],Palette=colors,IsHitTestVisible=false};
            panel.Children.Add(new Viewbox{Child=sample,Stretch=Stretch.Uniform});
            var cell=cells[i]=Card(panel,new Thickness(12,10,12,12));
            cell.BorderThickness=new Thickness(1.5);cell.Cursor=Cursors.Hand;
            cell.Margin=new Thickness(i==1?6:0,0,i==0?6:0,0);
            cell.MouseLeftButtonDown+=delegate{active=index;rebuild();};
            grid.Children.Add(cell);
            var select=selectors[i]=Btn(dark?"调整夜间":"调整日间",()=>{active=index;rebuild();});
            select.Padding=new Thickness(12,7,12,7);tools.Children.Add(select);
        }
        var reset=Btn("还原此侧",()=>{
            enabled[active]=false;draft[active]=o.Copy();draft[active].DarkStudio=active==1;rebuild();
        });
        var copy=Btn("复制到另一侧",()=>{
            var dest=1-active;draft[dest]=draft[active].Copy();draft[dest].DarkStudio=dest==1;enabled[dest]=true;paint();
        });
        var hold=Btn("按住对照",()=>{});
        foreach(var b in new[]{hold,copy,reset}){
            b.Padding=new Thickness(10,7,10,7);tools.Children.Add(b);
        }
        hold.PreviewMouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){peeking=true;hold.CaptureMouse();paint();e.Handled=true;};
        hold.PreviewMouseLeftButtonUp+=delegate{hold.ReleaseMouseCapture();peeking=false;paint();};
        hold.LostMouseCapture+=delegate{peeking=false;paint();};
        hold.PreviewKeyDown+=delegate(object s,KeyEventArgs e){if(e.Key==Key.Space){peeking=true;paint();e.Handled=true;}};
        hold.PreviewKeyUp+=delegate{peeking=false;paint();};
        hold.LostKeyboardFocus+=delegate{peeking=false;paint();};
        rebuild=()=>{
            controls.Children.Clear();var side=draft[active];
            Action<string,int,int,int,Action<int>,string> add=(label,value,lo,hi,set,unit)=>{
                var pair=new StackPanel{Margin=new Thickness(3,5,12,4)};
                var row=new DockPanel();var number=Text(value+unit,12);number.Foreground=link;
                number.FontWeight=FontWeights.SemiBold;Add(row,number,Dock.Right);
                row.Children.Add(Text(label,13));pair.Children.Add(row);
                var slider=new Slider{Minimum=lo,Maximum=hi,Value=value,SmallChange=1,LargeChange=5,
                    IsMoveToPointEnabled=true,IsSnapToTickEnabled=true,TickFrequency=1};
                AutomationProperties.SetName(slider,(active==1?"夜间":"日间")+label);
                slider.ValueChanged+=delegate{
                    set((int)slider.Value);number.Text=(int)slider.Value+unit;
                    enabled[active]=true;paintSide(active);
                };
                pair.Children.Add(slider);controls.Children.Add(pair);
            };
            add("壁纸可见度",side.Strength,1,100,v=>side.Strength=v,"%");
            add("正文保护",side.Reading,0,100,v=>side.Reading=v,"%");
            add("保护宽度",side.ReadWidth,30,90,v=>side.ReadWidth=v,"%");
            add("装饰浓度",side.DecorIntensity,0,100,v=>side.DecorIntensity=v,"%");
            add("模糊",side.Blur,0,16,v=>side.Blur=v," px");
            if(side.PortraitFrame)add("人物大小",side.PortraitScale,75,125,v=>side.PortraitScale=v,"%");
            else add("缩放",side.Zoom,100,250,v=>side.Zoom=v,"%");
            add("横向位置",side.CropX,0,100,v=>side.CropX=v,"%");
            add("纵向位置",side.CropY,0,100,v=>side.CropY=v,"%");
            paint();
        };
        Action layout=()=>{
            double width=body.ActualWidth+48,height=body.ActualHeight+32;
            narrow=width<875;grid.Columns=narrow?1:2;
            grid.Height=Math.Max(215,Math.Min(narrow?400:446,Math.Min((width-60)/(narrow?1:2)*.65+51,height-340)));
            controls.Columns=width<745?2:4;
            hold.Visibility=narrow?Visibility.Visible:Visibility.Collapsed;paint();
        };
        body.SizeChanged+=delegate{layout();};win.Loaded+=delegate{layout();};
        win.Content=new Border{Background=surface,Child=body};rebuild();return win;
    }
}
