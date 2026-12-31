using System;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Opt=ChatWallpaper.Options;

// Isolated WPF layout only. No live settings, shell, tray or visible windows.
sealed partial class DragonStudio
{
    internal void CheckGalleryFilters(Action<bool,string> check,ThemeLibrary.Entry saved){
        var original=o.Copy();
        int start=collection,oldPage=seriesPage;
        OpenSearch();
        Action<int> count=n=>{
            check(matchesLabel.Text==n+" 项"&&galleryGrid.Children.Count==Math.Min(n,PerPage),
                "result count for "+searchFilter.Text+" / "+searchBox.Text+" expected "+n+" got "+matchesLabel.Text);
        };
        Action<SearchScope> choose=scope=>searchFilter.SelectedIndex=(int)scope;
        Func<int,Button> tile=i=>(Button)((Grid)galleryGrid.Children[i]).Children[0];
        Func<string> first=()=>AutomationProperties.GetName(tile(0));
        check(searchFilter.Items.Count==(showcase?6:7),"personal filter visibility");
        count(galleryKeys.Length+(showcase?0:1));
        searchBox.Text="新作";count(8);
        searchBox.Text="角色新作";count(4);
        searchBox.Clear();
        choose(SearchScope.New);count(8);
        string[] arrivals={"bell","sumi","pop","wick","prism","folio","orrery","rosette"};
        for(int i=0;i<PerPage;i++)
            check(AutomationProperties.GetName(tile(i))==BuiltInName(arrivals[i]),"new portrait "+i);
        TurnPage(1);check(visiblePage==1,"new arrivals page two");
        for(int i=0;i<PerPage;i++)
            check(AutomationProperties.GetName(tile(i))==BuiltInName(arrivals[PerPage+i]),"new landscape "+i);
        searchBox.Text="烟雾不存在的主题";
        count(0);check(pageBar.Visibility==Visibility.Collapsed,"no stale pager");
        var empty=(StackPanel)((Border)inspector.Content).Child;
        ((Button)empty.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        check(searchBox.Text==""&&searchFilter.SelectedIndex==0,"one-click reset");
        choose(SearchScope.Character);count(43);
        searchBox.Text="iRiS　朱红  复古";count(1);
        check(first()==BuiltInName("relay"),"case insensitive multiword match");
        choose(SearchScope.Landscape);count(0);
        check(((ComboBoxItem)searchFilter.Items[(int)SearchScope.New]).Tag.Equals("0 项"),"previous release excluded");
        searchBox.Clear();count(8);
        searchBox.Text="机械 孔雀绿";count(1);
        check(first()==BuiltInName("orrery")&&((ComboBoxItem)searchFilter.Items[(int)SearchScope.New]).Tag.Equals("1 项"),
            "new landscape and live option count");
        searchBox.Text="纸雕 绿色";count(1);
        check(first()==BuiltInName("karst"),"landscape keywords");
        searchBox.Text="黑龙娘";count(0);
        choose(SearchScope.All);count(1);
        check(first()==BuiltInName("press"),"black dragon alias is specific");
        searchBox.Clear();choose(SearchScope.Motion);count(2);
        searchBox.Text="Luna 动态";count(1);
        foreach(var size in new[]{new Size(858,512),new Size(1165,712)}){
            var root=(FrameworkElement)Content;
            root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
            check(searchBox.ActualWidth>=125&&searchFilter.ActualWidth>=120&&matchesLabel.ActualWidth>20,
                "search row fits at "+size.Width);
        }
        searchBox.Clear();choose(SearchScope.Starred);count(showcase?0:1);
        ToggleFavorite();count(showcase?1:2);
        check(Searching&&Plan.Stars.Contains("lunasol"),"live star refresh");
        ToggleFavorite();count(showcase?0:1);
        CloseSearch(-1);
        check(!Searching&&collection==start&&seriesPage==oldPage&&original.SameAs(o)&&!Dirty,
            "cancel restores shelf and leaves draft unchanged");
        OpenSearch();
        check(searchFilter.SelectedIndex==0&&searchBox.Text=="","fresh search");
        if(showcase){
            choose(SearchScope.New);
            searchBox.Text="飞白 墨燕";count(1);
            tile(0).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check(!Searching&&collection==DispatchStart&&seriesPage==0&&SelectedTheme()=="sumi","current portrait shelf");
            OpenSearch();choose(SearchScope.New);
            searchBox.Text="volt";count(0);
            choose(SearchScope.Character);count(1);
            tile(0).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check(!Searching&&collection==DispatchStart&&seriesPage==1&&SelectedTheme()=="volt","previous portrait shelf");
            OpenSearch();choose(SearchScope.Landscape);
            searchBox.Text="纸雕 山水";count(1);
            tile(0).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check(!Searching&&collection==LandscapeStart&&seriesPage==1&&SelectedTheme()=="karst","previous landscape shelf");
        }else{
            choose(SearchScope.Saved);count(1);
            check(first()==saved.Name&&((Grid)galleryGrid.Children[0]).Children.Count==2,"saved actions retained");
            saved=store.Library.Rename(saved,"改名副本");
            RefreshShelf("测试改名");OpenSearch();
            choose(SearchScope.Starred);searchBox.Text="改名 星标";count(1);
            check(first()==saved.Name,"star follows stable saved ID");
            store.Library.Delete(saved);
            RefreshShelf("测试移除");OpenSearch();
            choose(SearchScope.Starred);count(0);
            choose(SearchScope.Saved);count(0);
            CloseSearch(-1);
            check(showLibrary&&entries.Length==0&&!Dirty,"no stale entries");

            // Keep a filtered result page open through both save operations.
            // Rebuilding the editor must preserve both the text and the scope.
            OpenSearch();choose(SearchScope.New);
            searchBox.Text="静态";count(8);TurnPage(1);
            foreach(bool favorite in new[]{true,false}){
                ToggleFavorite();
                check(save.IsEnabled&&visiblePage==1,"favorite changed without losing page two");
                save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                check(Result!=null&&!Dirty&&!save.IsEnabled&&ThemeAutomation.Unpack(Result.LocalPlan).Stars.Contains("lunasol")==favorite,
                    "save favorite and clear dirty state");
                check(Searching&&searchFilter.SelectedIndex==(int)SearchScope.New&&searchBox.Text=="静态"&&
                    visiblePage==1&&first()==BuiltInName("prism"),"save preserves search, scope, and result page two");
                count(8);
            }
            TurnPage(-1);
            check(visiblePage==0&&first()==BuiltInName("bell"),"search pagination still works after saving");
            CloseSearch(-1);
            check(showLibrary&&entries.Length==0&&!Dirty,"closing saved search returns to original shelf");
        }
    }
}

static class GalleryFilterTests
{
    [STAThread] static int Main(){
        var folder=Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"filters-"+Guid.NewGuid().ToString("N"))).FullName;
        try{
            var store=new ChatWallpaper(folder,DragonContext.StillPath);
            store.Read(new DragonContext.Preferences());
            var sample=new Opt{AppearanceVersion=2,IntroMode="off",AudioMode="mute"};
            DragonStudio.ApplyPreset(sample,"eye","off");
            var saved=store.Library.Save("本地副本",sample);
            foreach(bool demo in new[]{true,false}){
                var value=new Opt{DarkStudio=demo,AppearanceVersion=2,IntroMode="off",AudioMode="mute"};
                DragonStudio.ApplyPreset(value,"lunasol","off");
                if(!demo){
                    var plan=new ThemeAutomation();
                    plan.Stars.Add("#"+saved.Id);
                    value.LocalPlan=plan.Pack();
                }
                var window=new DragonStudio(store,value,()=>"测试",(h,v)=>{},new ClientColors(Path.Combine(folder,"test.toml")),demo);
                window.CheckGalleryFilters((ok,message)=>{if(!ok)throw new Exception(message);},saved);
                window.Close();
            }
            Console.WriteLine("PASS scoped search, repeated saves on page two, live stars, keyboard paging, personal copies and compact layout");
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        finally{Directory.Delete(folder,true);}
    }
}
