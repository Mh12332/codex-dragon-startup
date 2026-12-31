using System;
using Opt=ChatWallpaper.Options;

sealed partial class DragonStudio
{
    // Everything stays detached until the user explicitly keeps the draft.
    // A proposed per-mode correction must not overwrite its opposite side.
    internal sealed class ReadingReview
    {
        readonly StudioPreview sampler=new StudioPreview();
        readonly Opt original;
        readonly ClientColors palette;
        readonly string key;
        internal bool Dark,ReadOnly,HighContrast;
        internal int Selected;
        internal Opt Draft,Effective;
        Opt next,undo;
        Readability.Sample prior;
        bool undoDark;
        int undoSection;
        internal string Heading,Advice,Scope;
        internal Readability.Sample[] Regions=new Readability.Sample[3];
        internal Readability.Sample Proposed;
        internal bool CanApply {get{return next!=null&&!ReadOnly;}}
        internal bool Changed {get{return Draft.Reading!=original.Reading||Draft.ReadWidth!=original.ReadWidth||
            Draft.LocalProfiles!=original.LocalProfiles||Draft.CodeGuard!=original.CodeGuard||Draft.BoostMuted!=original.BoostMuted;}}
        internal bool CanUndo {get{return undo!=null;}}
        internal bool Unavailable {get{return HighContrast||palette.Error!=null||Current.Layer.InvalidSource!=null;}}
        internal Readability.Sample Current {get{return Regions[Selected];}}
        internal Readability.Sample Previous {get{return CanUndo&&Selected==undoSection&&Dark==undoDark?prior:null;}}
        internal ReadingReview(Opt input,ClientColors colors,string theme,bool dark,bool readOnly,bool highContrast)
        {
            original=input.Copy();Draft=original.Copy();palette=colors;key=theme;Dark=dark;
            ReadOnly=readOnly||highContrast||colors.Error!=null;HighContrast=highContrast;
            Measure(true);
        }
        internal void SetMode(bool dark){
            if(Dark!=dark){Dark=dark;Measure(false);}
        }
        internal void Select(int area){if(Selected!=area){Selected=area;Offer();}}
        Opt Profile(Opt value,bool night){return key==null?value:DayNight.Resolve(value,night,key);}
        void Measure(bool first){
            var active=Profile(Draft,Dark);
            Effective=ReadingPreview(active);
            var layer=sampler.ReadLayer(Effective,palette,Dark,HighContrast);
            for(int i=0;i<Regions.Length;i++)Regions[i]=Readability.Measure(layer,Effective,i);
            if(first){
                if(!layer.Chat&&layer.Side)Selected=2;
                for(int i=0;i<Regions.Length;i++)
                    if(Regions[i].Minimum<Readability.Target&&Regions[i].Minimum<Current.Minimum)Selected=i;
            }
            Offer();
        }
        void Offer(){
            next=null;Proposed=null;Scope="";
            var current=Current;
            var scene=current.Layer;
            if(scene.InvalidSource!=null){
                Heading=scene.InvalidSource+"无法用于当前客户端";
                Advice="这份素材可能损坏或格式不受支持，已暂停估算。请在主题体检中核对，或重新选择可用素材。";
                return;
            }
            if(!current.Available){
                Heading=HighContrast?"系统高对比度已开启":palette.Error!=null?"客户端配色暂不可用":"无法读取此处的壁纸";
                Advice=HighContrast?"装饰已暂停，以系统窗口配色为准。":palette.Error!=null?
                    "请在客户端配色中重新读取。":"请确认图片仍然可用，或重新选择带封面的影片。";
                return;
            }
            if(Selected==2?!Effective.NeedsSession:!scene.Chat){
                Heading=Selected==2?"原生侧栏 · 纯色参考":"未启用聊天壁纸 · 纯色参考";
                Advice="这里只估算所选配色。启用对应的聊天装饰后，才会模拟壁纸和阅读保护。";
                return;
            }
            if(Selected==0){Body();return;}
            bool code=Selected==1;
            bool enabled=code?Draft.CodeGuard:Draft.BoostMuted;
            Heading=(code?"代码阅读保护":"增强弱文字")+(enabled?"已开启":"");
            Scope=code?"所有主题 · 保留语法色":"所有主题 · 同时增强输入提示";
            if(enabled){
                Advice=current.Minimum<Readability.Target?(code?"可在客户端配色中拉开背景色与前景色的明暗差距。":
                    "建议降低侧栏插画可见度，或检查客户端的背景色和前景色。"):"当前区域已采用增强设置。";
                return;
            }
            var candidate=Draft.Copy();
            if(code)candidate.CodeGuard=true;else candidate.BoostMuted=true;
            Proposed=Readability.Measure(scene,candidate,Selected);
            Check(candidate,code?"为可保护的代码块补上纯色底板。":"加深浅色界面的小字，或提亮深色界面的小字。");
        }
        bool BodyApplied(){
            var previous=Profile(original,Dark);
            var current=Profile(Draft,Dark);
            return previous.Reading!=current.Reading||previous.ReadWidth!=current.ReadWidth;
        }
        double ProbeBody(Opt value){
            var result=Readability.Measure(sampler.ReadLayer(value,palette,Dark,false,true),value,0);
            return result.Available?result.Minimum:0;
        }
        // Probe the actual composed layer. Give the picture as much room as
        // possible, then find a useful protection level in five-point steps.
        // Never offer a gain computed only from interpolation.
        void FindProtection(Opt proposed){
            int start=proposed.Reading;
            if(Current.Minimum>=Readability.Target){
                proposed.Reading=Math.Min(100,start+10);
                if(start==100)proposed.ReadWidth=Math.Max(76,proposed.ReadWidth);
                return;
            }
            proposed.Reading=100;
            double best=start==100?Current.Minimum:ProbeBody(proposed);
            if(best<Readability.Target && proposed.ReadWidth<76){
                proposed.ReadWidth=76;
                double wider=ProbeBody(proposed);
                if(wider>best)best=wider;
                else proposed.ReadWidth=Effective.ReadWidth;
            }
            if(best<Readability.Target)return;
            int lo=start/5,hi=20;
            while(hi-lo>1){
                int mid=(lo+hi)/2;
                proposed.Reading=mid*5;
                if(ProbeBody(proposed)>=Readability.Target)hi=mid;
                else lo=mid;
            }
            proposed.Reading=hi*5;
        }
        void Body(){
            Scope=key==null?"通用底稿 · 深浅共用":"仅此主题 · "+(Dark?"深色方案":"浅色方案");
            bool weak=Current.Minimum<Readability.Target;
            bool applied=BodyApplied();
            if(applied || (Effective.Reading==100 && Effective.ReadWidth>=76)){
                Heading=applied?"已采用正文建议":"正文保护已调至上限";
                Advice=weak?"建议检查客户端的背景色和前景色。":"可在昼夜对照中继续调整画面。";
                return;
            }
            var proposed=Effective.Copy();
            FindProtection(proposed);
            Proposed=Readability.Measure(sampler.ReadLayer(proposed,palette,Dark,false),proposed,0);
            Heading=proposed.Reading==Effective.Reading?"":"正文保护  "+Effective.Reading+"% → "+proposed.Reading+"%";
            if(proposed.ReadWidth!=Effective.ReadWidth)
                Heading+=(Heading==""?"":"    ")+"保护宽度  "+Effective.ReadWidth+"% → "+proposed.ReadWidth+"%";
            var candidate=Draft.Copy();
            var side=Profile(candidate,Dark).Copy();
            if(proposed.Reading!=Effective.Reading)side.Reading=proposed.Reading;
            if(proposed.ReadWidth!=Effective.ReadWidth)side.ReadWidth=proposed.ReadWidth;
            if(key!=null){
                var other=Profile(candidate,!Dark);
                if(other==candidate)other=null;
                try{candidate.LocalProfiles=DayNight.Write(Draft.LocalProfiles,key,Dark?other:side,Dark?side:other);}
                catch(InvalidOperationException ex){Proposed=null;Heading="暂时无法写入昼夜方案";Advice=ex.Message;return;}
            }else{
                candidate.Reading=side.Reading;candidate.ReadWidth=side.ReadWidth;
            }
            Check(candidate,Effective.LongRead?"已计入长时间阅读的保护下限。只调整本区参数。":"减淡正文后面的画面，保留边缘插画。");
        }
        void Check(Opt candidate,string message){
            if(!Proposed.Available || Proposed.Minimum<Current.Minimum+.01){
                Proposed=null;Heading="当前参数下无需这项调整";
                Advice=Current.Minimum<Readability.Target?"调整后没有明显改善，建议检查前景色与背景色。":
                    "此项调整不会进一步提高最低对比度，可保留现状。";
                return;
            }
            next=candidate;
            Advice=Proposed.Minimum<Readability.Target?"调整后局部仍偏淡，建议再检查客户端配色。":
                (Current.Minimum>=Readability.Target?"本区已达到参考线，可按喜好进一步增强。":message);
        }
        internal void Apply(){
            if(!CanApply)return;
            undo=Draft;undoDark=Dark;undoSection=Selected;prior=Current;
            Draft=next;Measure(false);
        }
        internal void Undo(){
            if(!CanUndo)return;
            Draft=undo;undo=null;prior=null;Dark=undoDark;Selected=undoSection;Measure(false);
        }
        internal void Keep(Opt target){
            if(ReadOnly || !Changed)return;
            target.LocalProfiles=Draft.LocalProfiles;
            target.Reading=Draft.Reading;target.ReadWidth=Draft.ReadWidth;
            target.CodeGuard=Draft.CodeGuard;target.BoostMuted=Draft.BoostMuted;
        }
    }
}
