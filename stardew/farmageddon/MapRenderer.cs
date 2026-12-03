using System.Collections;
using System.Reflection;
using StardewValley;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework;
using System.Security.Cryptography;
using System.Text;
namespace Farmageddon;
internal static class MapRenderer {
    private static object? Get(object? o,string n) { if(o==null)return null; var t=o.GetType(); return t.GetProperty(n)?.GetValue(o) ?? t.GetField(n)?.GetValue(o); }
    private static object? Value(object? o)=>Get(o,"Value")??o;
    private static int Int(object? o)=>Convert.ToInt32(Value(o)??0);
    private static IEnumerable Items(object? o)=>o as IEnumerable ?? Array.Empty<object>();
    private static object? Tile(object? layer,int x,int y) {var a=Get(layer,"Tiles");return a?.GetType().GetProperty("Item",new[]{typeof(int),typeof(int)})?.GetValue(a,new object[]{x,y});}
    private static bool Water(object tile) {var p=Get(tile,"Properties");return p!=null && (bool)(p.GetType().GetMethod("ContainsKey",new[]{typeof(string)})?.Invoke(p,new object[]{"Water"})??false);}
    public static readonly System.Collections.Concurrent.ConcurrentDictionary<string,byte[]> Textures = new();
    private static string? Atlas(object sheet) {
        string source=Get(sheet,"ImageSource")?.ToString()??"";
        if(string.IsNullOrEmpty(source))return null;
        string asset=source.Replace('\\','/');
        if(asset.EndsWith(".png",StringComparison.OrdinalIgnoreCase))asset=asset[..^4];
        string name=asset.Split('/').Last();
        foreach(string path in new[]{asset,"Maps/"+name,name}) {
            try {
                var texture=Game1.content.Load<Texture2D>(path);
                string key=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Game1.currentSeason+":"+path)));
                if(!Textures.ContainsKey(key)){using var stream=new MemoryStream();texture.SaveAsPng(stream,texture.Width,texture.Height);Textures[key]=stream.ToArray();}
                return key;
            } catch { }
        }
        return null;
    }
    // Optional sprite extraction: failures retain the existing feature overlay.
    private static object? Call(object? o,string name,params object[] args) {
        if(o==null)return null;
        foreach(var m in o.GetType().GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance)) {
            if(m.Name!=name)continue;
            var ps=m.GetParameters();
            if(ps.Length<args.Length || ps.Skip(args.Length).Any(p=>!p.IsOptional))continue;
            var actual=new object?[ps.Length];
            Array.Copy(args,actual,args.Length);
            for(int i=args.Length;i<ps.Length;i++)actual[i]=Type.Missing;
            try{return m.Invoke(o,actual);}catch{}
        }return null;
    }
    private static object? Member(object? o,string name) {
        if(o==null)return null;
        for(var t=o.GetType();t!=null;t=t.BaseType) {
            try {var flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.DeclaredOnly;
                var p=t.GetProperty(name,flags);if(p!=null)return p.GetValue(o);
                var f=t.GetField(name,flags);if(f!=null)return f.GetValue(o);
            }catch{}
        }return null;
    }
    private static Texture2D? Texture(object? o) => o as Texture2D ?? Member(o,"Value") as Texture2D;
    private static string Cache(Texture2D tex,string label) {
        string key=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Game1.currentSeason+":sprite:"+label+":"+tex.Width+":"+tex.Height)));
        if(!Textures.ContainsKey(key)){using var stream=new MemoryStream();tex.SaveAsPng(stream,tex.Width,tex.Height);Textures[key]=stream.ToArray();}return key;
    }
    private static object? Sprite(object entity,string type,int x,int y,int w,int h) {
        try {
            Texture2D? tex=null; Rectangle rect=default; float dw=w,dh=h;
            if(type=="object") {
                // Stardew 1.6 item registry handles vanilla and custom object sheets.
                var registry=typeof(Game1).Assembly.GetType("StardewValley.ItemRegistry");
                var id=Member(entity,"QualifiedItemId") as string;
                if(id==null||registry==null)return null;
                var method=registry.GetMethods().FirstOrDefault(m=>m.Name=="GetDataOrErrorItem"&&m.GetParameters().Length==1&&m.GetParameters()[0].ParameterType==typeof(string));
                var data=method?.Invoke(null,new object[]{id});
                tex=Texture(Call(data,"GetTexture"));
                var source=Call(data,"GetSourceRect")??Call(data,"GetSourceRect",0);
                if(source is Rectangle r)rect=r;
                dw=rect.Width/16f;dh=rect.Height/16f;
            } else if(type=="crop") {
                var crop=Value(Member(entity,"crop"));if(crop==null)return null;
                tex=Texture(Call(crop,"GetTexture"))??Texture(Member(crop,"texture"));
                if(tex==null)tex=Game1.content.Load<Texture2D>("TileSheets/crops");
                var source=Member(crop,"sourceRect")??Call(crop,"GetSourceRect");
                if(source is Rectangle r)rect=r;else return null;
                dw=rect.Width/16f;dh=rect.Height/16f;
            } else if(type=="tree") {
                tex=Texture(Member(entity,"texture"))??Texture(Call(entity,"GetTexture"));
                int stage=Int(Member(entity,"growthStage"));
                bool stump=Convert.ToBoolean(Value(Member(entity,"stump"))??false);
                if(tex==null)return null;
                rect=stage>=5?(stump?new Rectangle(32,96,16,32):new Rectangle(0,0,48,96)):new Rectangle(Math.Clamp(stage,0,4)*16,96,16,32);
                dw=rect.Width/16f;dh=rect.Height/16f;
            } else if(type=="clump") {
                tex=Game1.content.Load<Texture2D>("Maps/springobjects");
                int index=Int(Member(entity,"parentSheetIndex"));
                int cols=tex.Width/16;
                rect=new Rectangle(index%cols*16,index/cols*16,32,32);dw=w;dh=h;
            } else if(type=="grass" || type=="bush") {
                tex=Texture(Member(entity,"texture"))??Texture(Call(entity,"GetTexture"));
                var source=Value(Member(entity,"sourceRect"))??Call(entity,"getSourceRect");
                if(source is Rectangle r)rect=r;else return null;
                dw=rect.Width/16f;dh=rect.Height/16f;
            } else if(type=="building") {
                tex=Texture(Member(entity,"texture"))??Texture(Call(entity,"GetTexture"))??Texture(Call(entity,"getTexture"));
                var source=Call(entity,"getSourceRect")??Call(entity,"GetSourceRect");
                if(source is Rectangle r)rect=r;else return null;
                dw=rect.Width/16f;dh=rect.Height/16f;
            } else return null;
            if(tex==null||rect.Width<=0||rect.Height<=0||rect.X<0||rect.Y<0||rect.Right>tex.Width||rect.Bottom>tex.Height)return null;
            // Texture identity avoids mixing different unnamed sheets.
            var key=Cache(tex,(tex.Name??"")+":"+System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(tex));
            return new{key,sx=rect.X,sy=rect.Y,sw=rect.Width,sh=rect.Height,x=x+(w-dw)/2f,y=y+h-dh,w=dw,h=dh,depth=y+h};
        }catch{return null;}
    }
    public static object? Render(GameLocation loc) {
        var map=Get(loc,"Map"); var layers=Items(Get(map,"Layers")).Cast<object>().ToArray();
        var back=layers.FirstOrDefault(l=>Get(l,"Id")?.ToString()=="Back"); if(back==null)return null;
        int w=Int(Get(back,"LayerWidth")),h=Int(Get(back,"LayerHeight"));if(w<=0||h<=0||w*h>100000)return null;
        var buildings=layers.FirstOrDefault(l=>Get(l,"Id")?.ToString()=="Buildings");
        var front=layers.FirstOrDefault(l=>Get(l,"Id")?.ToString()=="Front");
        var rows=new string[h];for(int y=0;y<h;y++){var row=new char[w];for(int x=0;x<w;x++){var t=Tile(back,x,y);row[x]=t==null?'0':Water(t)?'2':Tile(buildings,x,y)!=null?'3':Tile(front,x,y)!=null?'4':'1';}rows[y]=new string(row);}
        var features=new List<object>();
        void Add(object entity,int x,int y,int fw,int fh,string type) {
            var sprite=Sprite(entity,type,x,y,fw,fh);
            features.Add(new{x,y,w=fw,h=fh,type,sprite,entityType=entity.GetType().Name, name=Value(Member(entity,"buildingType"))?.ToString()??Member(entity,"QualifiedItemId")?.ToString()});
        }
        foreach (var entry in loc.terrainFeatures.Pairs)
        {
            var tile = entry.Key;
            var feature = entry.Value;
            if (feature == null) continue;
            string type = feature.GetType().Name switch
            {
                "Tree" => "tree",
                "FruitTree" => "tree",
                "Grass" => "grass",
                "Bush" => "bush",
                "HoeDirt" => Value(Get(feature, "crop")) != null ? "crop" : "soil",
                _ => "terrain"
            };
            Add(feature, (int)tile.X, (int)tile.Y, 1, 1, type);
        }
        foreach (var entry in loc.Objects.Pairs)
        {
            var tile = entry.Key;
            var obj = entry.Value;
            if (obj == null) continue;
            Add(obj, (int)tile.X, (int)tile.Y, 1, 1, "object");
        }
        foreach(var f in Items(Get(loc,"largeTerrainFeatures"))) {
            if(f==null)continue;var pos=Value(Member(f,"Tile")??Member(f,"tilePosition")??Member(f,"TilePosition"));
            if(pos==null)continue;Add(f,Int(Get(pos,"X")),Int(Get(pos,"Y")),2,1,"bush");
        }
        foreach(var f in Items(Get(loc,"resourceClumps"))) {
            if(f==null)continue;var pos=Value(Member(f,"tile")??Member(f,"Tile"));if(pos==null)continue;
            Add(f,Int(Get(pos,"X")),Int(Get(pos,"Y")),Math.Max(2,Int(Member(f,"width"))),Math.Max(2,Int(Member(f,"height"))),"clump");
        }
        foreach(var b in loc.buildings) {if(b==null)continue;Add(b,Int(Get(b,"tileX")),Int(Get(b,"tileY")),Math.Max(1,Int(Get(b,"tilesWide"))),Math.Max(1,Int(Get(b,"tilesHigh"))),"building");}
        var actors=new List<object>();
        foreach(var npc in loc.characters) {
            if(npc==null)continue;
            actors.Add(new { name=npc.Name, x=npc.Position.X/64f, y=npc.Position.Y/64f, monster=npc.GetType().IsSubclassOf(typeof(StardewValley.Monsters.Monster)) || npc is StardewValley.Monsters.Monster });
        }
        var sheets=new List<object>(); var sheetIds=new Dictionary<object,int>();
        var tiles=new List<object>();
        foreach(string layerName in new[]{"Back","Buildings","Front","AlwaysFront"}) {
            var layer=layers.FirstOrDefault(l=>Get(l,"Id")?.ToString()==layerName);if(layer==null)continue;
            int lw=Math.Min(w,Int(Get(layer,"LayerWidth"))),lh=Math.Min(h,Int(Get(layer,"LayerHeight")));
            var cells=new List<int[]>();
            for(int y=0;y<lh;y++)for(int x=0;x<lw;x++) {
                var t=Tile(layer,x,y);var sheet=Get(t,"TileSheet");if(t==null||sheet==null)continue;
                if(!sheetIds.TryGetValue(sheet,out int id)) {
                    id=sheets.Count;sheetIds[sheet]=id;
                    var size=Get(sheet,"TileSize");var grid=Get(sheet,"SheetSize");var margin=Get(sheet,"Margin");var spacing=Get(sheet,"Spacing");
                    sheets.Add(new{key=Atlas(sheet),tw=Math.Max(1,Int(Get(size,"Width"))),th=Math.Max(1,Int(Get(size,"Height"))),cols=Math.Max(1,Int(Get(grid,"Width"))),mx=Int(Get(margin,"Width")),my=Int(Get(margin,"Height")),sx=Int(Get(spacing,"Width")),sy=Int(Get(spacing,"Height"))});
                }
                int index=Int(Get(t,"TileIndex"));if(index>=0)cells.Add(new[]{x,y,id,index});
            }
            tiles.Add(new{name=layerName,cells});
        }
        var warps = new List<object>();
        foreach (var warp in Items(Get(loc,"warps") ?? Get(loc,"Warps"))) {
            if (warp == null) continue;
            var target = Get(warp,"TargetName")?.ToString();
            if (string.IsNullOrEmpty(target)) continue;
            warps.Add(new { x=Int(Get(warp,"X")), y=Int(Get(warp,"Y")), target, targetX=Int(Get(warp,"TargetX")), targetY=Int(Get(warp,"TargetY")) });
        }
        return new{width=w,height=h,rows,features,sheets,tiles,warps,actors};
    }
}
