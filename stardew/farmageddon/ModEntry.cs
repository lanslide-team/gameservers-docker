using System.Net;
using System.Text;
using System.Text.Json;
using System.Collections;
using System.Reflection;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace Farmageddon;
public sealed partial class ModEntry : Mod
{
    private HttpListener? listener;
    private volatile string snapshot = "{\"status\":\"waiting\",\"players\":[]}";
    private volatile string maps = "{}";
    private static object? Read(object? o, string name) {
        if(o==null)return null;
        try { var t=o.GetType(); var v=t.GetProperty(name)?.GetValue(o) ?? t.GetField(name)?.GetValue(o); return v?.GetType().GetProperty("Value")?.GetValue(v) ?? v; } catch { return null; }
    }
    private static double? Number(object? o,string name) { try { var v=Read(o,name); return v==null?null:Convert.ToDouble(v); } catch { return null; } }
    private static double? Stat(Farmer f,string name)=>Number(Read(f,"stats"),name);
    private string page = "";
    private string historyPath = "";
    private readonly List<JsonElement> history = new();
    private volatile string historyJson = "[]";
    private DateTimeOffset lastSample = DateTimeOffset.MinValue;
    private string? saveKey;
    private void Record(string key, string data) {
        if (saveKey != key) {
            saveKey = key; history.Clear(); lastSample = DateTimeOffset.MinValue;
            historyPath = Path.Combine(Helper.DirectoryPath, "history-" + key + ".json");
            try { if(File.Exists(historyPath)) history.AddRange(JsonSerializer.Deserialize<List<JsonElement>>(File.ReadAllText(historyPath)) ?? new()); } catch(Exception ex) { Monitor.Log(ex.Message, LogLevel.Warn); }
            historyJson = JsonSerializer.Serialize(history);
        }
        if(DateTimeOffset.UtcNow-lastSample < TimeSpan.FromSeconds(30)) return;
        lastSample=DateTimeOffset.UtcNow;
        history.Add(JsonSerializer.Deserialize<JsonElement>(data));
        if(history.Count>12000) history.RemoveRange(0,history.Count-12000);
        historyJson=JsonSerializer.Serialize(history);
        try { File.WriteAllText(historyPath+".tmp",historyJson); File.Move(historyPath+".tmp",historyPath,true); } catch(Exception ex) { Monitor.Log(ex.Message,LogLevel.Warn); }
    }
    public override void Entry(IModHelper helper)
    {
        InitAdmin(helper);
        page = File.ReadAllText(Path.Combine(helper.DirectoryPath, "index.html"));
        helper.Events.GameLoop.UpdateTicked += Update;
        helper.Events.GameLoop.ReturnedToTitle += (_, _) => { snapshot = "{\"status\":\"waiting\",\"players\":[]}"; maps = "{}"; historyJson="[]"; saveKey=null; MapRenderer.Textures.Clear(); };
        try {
            listener = new HttpListener(); listener.Prefixes.Add("http://*:8765/"); listener.Start();
            _ = Task.Run(Serve); Monitor.Log("Farmageddon leaderboard and map listening on port 8765.", LogLevel.Info);
        } catch(Exception ex) { Monitor.Log(ex.ToString(), LogLevel.Error); }
    }
    private static int GetLiveMoney(Farmer farmer)
    {
        var team = Game1.MasterPlayer.team;
        if (!team.useSeparateWallets.Value)
            return team.money.Value;

        return team.individualMoney.TryGetValue(farmer.UniqueMultiplayerID, out var wallet)
            ? wallet.Value
            : farmer.Money;
    }
    private void Update(object? sender, UpdateTickedEventArgs e)
    {
        DrainAdmin();
        if (!e.IsMultipleOf(60) || !Context.IsWorldReady || !Context.IsMainPlayer) return;
        try {
            var online = Game1.getOnlineFarmers().Select(f => f.UniqueMultiplayerID).ToHashSet();
            var farmers = Game1.getAllFarmers().Where(f => f.UniqueMultiplayerID != Game1.MasterPlayer.UniqueMultiplayerID && !string.IsNullOrWhiteSpace(f.Name)).ToArray();
            var players = farmers.Select(f => new { id=f.UniqueMultiplayerID.ToString(), name=f.Name, money=GetLiveMoney(f), online=online.Contains(f.UniqueMultiplayerID), location=f.currentLocation?.NameOrUniqueName ?? "Unknown", x=f.Position.X/64f, y=f.Position.Y/64f,
                health=Number(f,"health"), maxHealth=Number(f,"maxHealth"), energy=Number(f,"Stamina"), maxEnergy=Number(f,"MaxStamina"),
                mineLevel=Number(f.currentLocation,"mineLevel"), deepest=Number(f,"deepestMineLevel"),
                farming=Number(f,"FarmingLevel"), mining=Number(f,"MiningLevel"), fishing=Number(f,"FishingLevel"), foraging=Number(f,"ForagingLevel"), combat=Number(f,"CombatLevel"), luck=Number(f,"DailyLuck"), fish=Stat(f,"FishCaught"), crops=Stat(f,"CropsHarvested"), monsters=Stat(f,"MonstersKilled"), gifts=Stat(f,"GiftsGiven") }).OrderByDescending(f=>f.money).ToArray();
            snapshot = JsonSerializer.Serialize(new {status="running",season=Game1.currentSeason,day=Game1.dayOfMonth,year=Game1.year,time=Game1.timeOfDay,updated=DateTimeOffset.UtcNow,players});
            Record(Game1.uniqueIDForThisGame.ToString(),snapshot);
            if (maps == "{}" || e.IsMultipleOf(1800)) {
                var locations = Game1.locations.Concat(farmers.Where(f=>online.Contains(f.UniqueMultiplayerID)).Select(f=>f.currentLocation).OfType<GameLocation>()).GroupBy(l=>l.NameOrUniqueName).Select(g=>g.First());
                var result = new Dictionary<string,object>();
                foreach(var loc in locations) {
                    try { var map = MapRenderer.Render(loc); if(map != null) result[loc.NameOrUniqueName] = map; }
                    catch(Exception ex) { Monitor.Log($"Map {loc.NameOrUniqueName}: {ex.Message}",LogLevel.Trace); }
                }
                maps = JsonSerializer.Serialize(result);
            } else if(e.IsMultipleOf(300)) {
                // Refresh occupied locations, including transient mine floors.
                var result = JsonSerializer.Deserialize<Dictionary<string,JsonElement>>(maps) ?? new();
                foreach(var loc in farmers.Where(f=>online.Contains(f.UniqueMultiplayerID)).Select(f=>f.currentLocation).OfType<GameLocation>().GroupBy(l=>l.NameOrUniqueName).Select(g=>g.First())) {
                    try { var map=MapRenderer.Render(loc); if(map!=null)result[loc.NameOrUniqueName]=JsonSerializer.SerializeToElement(map); } catch(Exception ex) { Monitor.Log(ex.Message,LogLevel.Trace); }
                }
                maps=JsonSerializer.Serialize(result);
            }
        } catch(Exception ex) { Monitor.Log($"Update failed: {ex.Message}",LogLevel.Warn); }
    }
    private async Task Serve() {
        while(listener?.IsListening == true) {
            HttpListenerContext c; try { c=await listener.GetContextAsync(); } catch { break; }
            try {
                var r=c.Response; r.Headers["Cache-Control"]="no-store"; string body;
                if (await ServeAdmin(c)) continue;
                if(c.Request.HttpMethod!="GET") {r.StatusCode=405;body="Method not allowed";}
                else if(c.Request.Url?.AbsolutePath is string path && path.StartsWith("/atlas/",StringComparison.Ordinal)) {
                    if(MapRenderer.Textures.TryGetValue(path.Substring(7),out var png)) {r.ContentType="image/png";r.Headers["Cache-Control"]="public, max-age=3600";r.ContentLength64=png.Length;await r.OutputStream.WriteAsync(png,0,png.Length);continue;}
                    r.StatusCode=404;body="Texture not found";
                }
                else switch(c.Request.Url?.AbsolutePath) {
                    case "/map": case "/leaderboard": case "/stats": case "/history": case "/results": case "/overlay/leaderboard": case "/overlay/alerts": case "/overlay/countdown": case "/": r.ContentType="text/html; charset=utf-8";body=page;break;
                    case "/api/leaderboard": r.ContentType="application/json; charset=utf-8";body=snapshot;break;
                    case "/api/history": r.ContentType="application/json; charset=utf-8";body=historyJson;break;
                    case "/api/maps": r.ContentType="application/json; charset=utf-8";body=maps;break;
                    default:r.StatusCode=404;body="Not found";break;
                }
                var bytes=Encoding.UTF8.GetBytes(body);r.ContentLength64=bytes.Length;await r.OutputStream.WriteAsync(bytes,0,bytes.Length);
            } catch(Exception ex) {Monitor.Log(ex.Message,LogLevel.Trace);} finally {try{c.Response.Close();}catch{}}
        }
    }
}
