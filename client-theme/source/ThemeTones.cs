using System;
using System.IO;
using System.Collections.Generic;
using Opt=ChatWallpaper.Options;

// A matched day/night palette for each illustration. Only these six colours
// can travel to the renderer, never a user's config or local wallpaper path.
static class ThemeTones
{
    internal sealed class Scheme
    {
        public string surface {get;private set;}
        public string ink {get;private set;}
        public string accent {get;private set;}
        public string skill {get;private set;}
        public string diffAdded {get;private set;}
        public string diffRemoved {get;private set;}
        internal Scheme(string colors,string diff){
            var v=(colors+" "+diff).Split(' ');
            surface="#"+v[0];ink="#"+v[1];accent="#"+v[2];skill="#"+v[3];diffAdded="#"+v[4];diffRemoved="#"+v[5];
        }
        internal string[] Values(){return new[]{surface,accent,ink,skill,diffAdded,diffRemoved};}
    }
    internal sealed class Pair
    {
        internal readonly string Key;
        public Scheme light {get;private set;}
        public Scheme dark {get;private set;}
        internal Pair(string key,string day,string night,int diff){
            Key=key;
            light=new Scheme(day,diffs[2*diff]);
            dark=new Scheme(night,diffs[2*diff+1]);
        }
        internal Scheme Pick(bool night){return night?dark:light;}
    }
    static readonly string[] diffs={
        "13603D A02246","84DEAF FF9EB0",
        "126243 A52839","81DEB3 FF9686",
        "166049 9C2240","82E2BE FF9FA8",
        "075F4A AA283A","79E0BB FF9DAB",
        "236037 A02A36","9DDFAB FFA390"
    };
    static readonly Dictionary<string,Pair> pairs=new Dictionary<string,Pair>();
    static readonly Dictionary<string,string> files=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string,string> aliases=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    static void Add(string key,string day,string night,int diff){
        pairs.Add(key,new Pair(key,day,night,diff));
        if(key!="soft")files.Add(DragonStudio.BuiltInAsset(key),key);
    }
    static ThemeTones(){
        //                      paper  text   accent skill      night  text   accent skill
        Add("astra", "F5F2FF 232142 5C449A 775119", "141427 EFECFF C5ADFF F8D596", 0);
        Add("lunasol", "FFF8EA 251B40 943326 604498", "19142D FFF5DF FFE081 C4B1F4", 1);
        Add("invitation", "FFF4F9 371F38 943F6B 634393", "251729 FDE8F2 F7B5CE CAB3FF", 2);
        Add("eclipse", "EFF4FF 192745 264F94 5B4696", "0E162D E8F3FF 93CAFF BDB7FF", 3);
        Add("portrait", "F9F5FF 332440 7147A2 87522C", "1E1829 F6EEFF D8B9FF F2C48C", 0);
        Add("eye", "F3F0FF 251F41 5339A1 764073", "1B142D F0EAFF C3A3FF FFBCDE", 0);
        Add("soft", "F8F6F3 302D39 5B517F 74543B", "202027 F0EEF6 C7C1EF E3C5A8", 4);
        Add("desk", "F6F4FF 292449 5C489D 785229", "19192E F0EDFF C7B9FF F2CD9F", 0);
        Add("white", "F0FBF8 162F37 126869 375E96", "10232D E9FAF6 8CDFD8 A8C8FF", 3);
        Add("codex", "F0F6FF 142947 175797 35549B", "0C1C32 DDECFF 89CAFF A3BCFF", 3);
        Add("pair", "FFF4F7 372038 9B365D 654297", "29192D FFEEF4 FFACCE D4B4FF", 2);
        Add("manga", "FFF6EF 281F28 AC2D26 694475", "251B22 FFF1DD FF9584 ECC2FF", 1);
        Add("pencil", "FFF9ED 302C3E 86501E 346174", "24202B FBF1DC F6C081 9ED9E9", 4);
        Add("pixel", "F1EFFF 221C47 6345BB 176372", "14132C EEE8FF B89CFF 76E8F4", 0);
        Add("tide", "F1F8FF 142947 184B85 116370", "0B2138 E7F5FF 8EC8FF 83DCDF", 3);
        Add("bloom", "FFF3F7 3A2032 9F365E 6B4181", "2B1927 FFEDF5 FFABC7 DDB6ED", 2);
        Add("rain", "EEF9F7 153139 006968 395887", "0E252B E0F8FA 79DDCE 9ABDF1", 3);
        Add("maple", "FFF5E9 45271F 963D1D 785024", "2C1B1A FFEEDD FFA274 FFCE8C", 1);
        Add("snow", "F4F7FF 253052 4057A0 285C7F", "151D33 EDF4FF B5C7FF 98DBFF", 3);
        Add("coast", "EFF9FF 14304B 145985 146675", "102338 E2F5FF 86D5FF 8DE3DA", 3);
        Add("radio", "F3F1FF 282044 6744A6 9A3265", "19152C F6EBFF D4A6FF FF9FC7", 0);
        Add("mint", "EFFBF4 193631 166652 236076", "122923 E4FBF2 80E2BD 88DBE8", 3);
        Add("shuttle", "F3F4FC 242941 484F93 714976", "10162B E6EBFF A9BFFF E9B8EE", 0);
        Add("press", "FFF4E8 392025 9F321D 51466C", "291A1E FFEEE3 FF9A77 CBB9E5", 1);
        Add("kite", "FFF4F4 35223A A33656 185F82", "25192A FFEEF4 FFACB8 97D8FF", 2);
        Add("pudding", "FFF7E9 38283B 8B4917 673F91", "261C28 FFF1DF FFD085 D3AAF5", 4);
        Add("whale", "EFF7FF 142B4B 26548D 1C6476", "0E1B35 E7F2FF 8CCEFF 86DEEE", 3);
        Add("friday", "FFF3EB 402435 A43E27 7A3E77", "2B1925 FFF1EA FFAB83 FAB1DF", 1);
        Add("bug", "F2EFFF 271D45 5A39A8 186550", "19142C EEEAFF C8A0FF 82E4BD", 0);
        Add("soda", "EDFAF9 143540 006773 31529A", "0C242E DEFAFF 65E1DE 9BBDFF", 3);
        Add("cat", "FFF6ED 3D2923 8D4627 7B4360", "291F1E FFF0E4 FFBC89 F8BAD0", 4);
        Add("office", "F6F5FC 252B43 46518C 79502A", "1A1E2E F1F1FF B1C0FA F0C591", 4);
        Add("enter", "FFF2FA 362241 A32D71 5C42A3", "271630 FFEAFB FF9ED5 C7B3FF", 2);
        Add("quest", "F2F0FF 23203F 594194 7C511B", "18182D EEEAFF CFB1FF F3D489", 0);
        Add("roof", "FFF3F0 3D2536 9A3755 764485", "291A2E FFEDF3 FFAAC1 E4AFEF", 2);
        Add("bell", "F0FAF3 193633 10614F A13725", "122824 E9FBF2 8DE1BD FFA886", 1);
        Add("sumi", "F5F7F4 14242A 14576A 354F78", "111C21 EAF4F2 82D4E3 B6C9F1", 3);
        Add("pop", "FFF4F9 291D40 A41461 2844AE", "22162F FFF0FA FF91C4 FFDF73", 2);
        Add("wick", "FFF8E9 3A271E 874516 694435", "291E18 FFF1D7 FFCC75 EFB89A", 4);
        Add("relay", "F1FAFE 142B43 075B81 A43824", "102332 E2F6FF 84DBFF FFB291", 3);
        Add("seal", "FFF5E4 19233B A6301B 264F79", "141E33 FFF1D6 FF9676 A8CEFF", 1);
        Add("echo", "F3FBF9 243444 116662 694A8B", "122630 E1FAF5 84E5D4 D4B6FB", 3);
        Add("volt", "F5F9ED 1C2318 486311 3045A6", "161B19 F1F7E8 D4FA53 9CADEE", 4);
        Add("prism", "F2F8FF 1B2948 22558E 68409B", "151D32 EDF6FF 9CDFFF D2B9FF", 3);
        Add("folio", "F5FAFF 1B2E45 205786 81521C", "12243B EDF7FF A3D7FF FFDB94", 0);
        Add("orrery", "F2F8F3 17302F 075F58 924520", "102523 E7F6EE 7CDCC9 F5B581", 4);
        Add("rosette", "F7F3FF 261C40 5739A1 A3294D", "19132C F6EEFF BBB4FF FF91AE", 2);
        Add("arcade", "FFF4EB 3E2B28 9B4328 0B6271", "281E21 FFEEDD FFAD84 84DAD8", 1);
        Add("karst", "F4F8EF 1B3029 245E47 86501C", "14251F EDF5E8 97DCB4 F0C084", 4);
        Add("loom", "FFF1F6 382136 99325F 704783", "241528 FDECF5 FF9F99 D7ABED", 2);
        Add("orbit", "F3F5FB 1A2543 2D4C88 8D4C12", "0C1528 EBF0FF FFCA77 A3BCFC", 0);
    }
    internal static Pair ByKey(string key){
        Pair pair;
        return key!=null&&pairs.TryGetValue(key,out pair)?pair:null;
    }
    // Saved themes and imported archives use content-addressed copies.
    // Resolve aliases once per file version, keeping the hot path free of I/O.
    internal static string Identify(string image){
        if(String.IsNullOrEmpty(image))return "eye";
        string key;
        if(files.TryGetValue(image,out key))return key;
        try{
            var file=new FileInfo(image);
            if(!file.Exists||file.Length>12*1024*1024)return null;
            string token=file.FullName+"|"+file.Length+"|"+file.LastWriteTimeUtc.Ticks;
            lock(aliases){if(aliases.TryGetValue(token,out key))return key;}
            foreach(var asset in files){
                if(ThemeFile.SameAsset(image,asset.Key)){key=asset.Value;break;}
            }
            lock(aliases){
                if(aliases.Count>=64)aliases.Clear();
                aliases[token]=key;
            }
            return key;
        }catch(IOException){return null;}
        catch(UnauthorizedAccessException){return null;}
        catch(ArgumentException){return null;}
        catch(NotSupportedException){return null;}
        catch(System.Security.SecurityException){return null;}
    }
    internal static Pair Resolve(Opt look){
        string key=Identify(look.Image);
        // The reading preset shares its source with the eye close-up. An
        // independent sidebar should not recolour an unchanged conversation.
        if(key=="eye" && ((look.SidebarMode=="off" && (look.Reading>=78 || look.CrownHue=="dawn")) ||
            (look.Strength==24 && look.Reading>=78 && look.CrownHue=="dawn")))key="soft";
        if(key!=null)return pairs[key];
        // Original wallpapers have no catalogue entry. Honour the imported
        // hue, including the one chosen by the local colour sampler.
        switch(look.CrownHue){
            case "duet":return pairs["lunasol"];
            case "ember":return pairs["maple"];
            case "frost":return pairs["snow"];
            case "glacier":return pairs["coast"];
            case "lagoon":return pairs["mint"];
            case "petal":return pairs["bloom"];
            case "rose":return pairs["pair"];
            case "violet":return pairs["portrait"];
            default:return pairs["pudding"];
        }
    }
}

sealed partial class DragonStudio
{
    internal static string BuiltInAsset(string key){
        return GalleryAsset(thumbnailIndex[Array.IndexOf(galleryKeys,key)]);
    }
    internal static string BuiltInName(string key){return galleryNames[Array.IndexOf(galleryKeys,key)];}
}
