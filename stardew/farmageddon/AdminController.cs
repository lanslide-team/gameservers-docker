using System.Net;
using System.Text;
using System.Text.Json;
using System.Collections.Concurrent;
using System.Reflection;
using System.Security.Cryptography;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;

namespace Farmageddon;
public sealed partial class ModEntry
{
    private const string AdminPage = @"<!doctype html><html><head><meta charset=""utf-8""><meta name=""viewport"" content=""width=device-width,initial-scale=1""><title>Farmageddon Admin</title><style>body{background:#151c19;color:#e8eee9;font:16px system-ui;margin:32px auto;max-width:960px;padding:0 16px}section{background:#222e28;padding:20px;border-radius:12px;margin:16px 0}input,select,button{font:inherit;padding:10px;background:#34453b;color:white;border:1px solid #637568;border-radius:6px;margin:5px}button{cursor:pointer}label{display:block}canvas{max-width:100%;image-rendering:pixelated;cursor:crosshair;background:#111}pre{white-space:pre-wrap}small{color:#b9cbbd}</style></head><body><h1>Farmageddon Admin</h1><p><a href=""/"" style=""color:#a9dfb0"">Spectator dashboard</a> · Player administration</p><section><label>VNC password <input id=""token"" type=""password"" autocomplete=""off""></label><label>Player <select id=""player""></select></label><p>Teleportation disabled: remote positions were unsafe.</p><h2>Player management</h2><pre id=""live"">Enter password to view live stats.</pre><button onclick=""act('diagnostics')"">Network diagnostics</button><button onclick=""act('inspect')"">Inspect player</button><h3>Recovery</h3><button onclick=""act('life')"">Restore health (Life Elixir)</button><button onclick=""act('tonic')"">Restore stamina (Energy Tonic)</button><button onclick=""act('recover')"">Restore both</button><button onclick=""act('pack')"">Recovery pack (5 each)</button><p><small>Items spawn on the ground; players must pick them up and consume recovery items. Other nearby players may collect them.</small></p><h3>Money</h3><label>Amount <input id=""amount"" type=""number"" min=""0"" value=""100""></label><button onclick=""act('money')"">Set money</button><button onclick=""act('addmoney')"">Add money</button><h3>Inventory</h3><label>Search items <input id=""search"" placeholder=""Name or ID"" oninput=""filterItems()""></label><button onclick=""loadItems()"">Load / refresh catalogue</button><label>Category <select id=""category"" onchange=""filterItems()""><option value="""">All</option></select></label><label>Matching items <select id=""catalogue"" size=""8"" style=""width:95%"" onchange=""chooseItem()""></select></label><small id=""catalogueStatus"" style=""display:block"">Built-in item search ready. Enter password to load full catalogue.</small><small id=""itemInfo"">Search by name or ID.</small><label>Qualified item ID <input id=""item"" autocomplete=""off"" value="""" placeholder=""Type item name or ID"" oninput=""suggestItems()"" onfocus=""suggestItems()"" onkeydown=""itemKeys(event)""></label><div id=""itemSuggestions"" style=""max-height:240px;overflow:auto"" hidden></div><button onclick=""favourite()"">Toggle favourite</button><label><input type=""checkbox"" id=""favOnly"" onchange=""filterItems()""> Favourites only</label><label>Recent items <select id=""recent"" onchange=""if(this.value){$('item').value=this.value}""><option value="""">Select recent item</option></select></label><label>Quantity <input id=""count"" type=""number"" min=""1"" max=""999"" value=""1""></label><button onclick=""$('count').value=1"">1</button><button onclick=""$('count').value=5"">5</button><button onclick=""$('count').value=10"">10</button><button onclick=""$('count').value=50"">50</button><button onclick=""$('count').value=100"">100</button><button onclick=""$('count').value=999"">999</button><button onclick=""act('give')"">Drop item</button><button onclick=""act('inventory')"">View inventory</button><details><summary>Experimental direct stats (may not sync)</summary><button onclick=""act('heal')"">Restore health</button><button onclick=""act('energy')"">Restore stamina</button><button onclick=""act('both')"">Restore both</button><button onclick=""act('health')"">Set health to amount</button><button onclick=""act('stamina')"">Set stamina to amount</button></details></section><section><h2>SMAPI Command Console</h2><p>Commands run as the server host, not the selected remote player. Some commands change or erase saved data.</p><label>Command <select id=""command""><optgroup label=""SMAPI""><option>harmony_summary</option><option>help</option><option>reload_i18n</option></optgroup><optgroup label=""Automate""><option>automate</option></optgroup><optgroup label=""Console Commands""><option>apply_save_fix</option><option>debug</option><option>hurry_all</option><option>list_items</option><option>log_context</option><option>player_add</option><option>player_changecolor</option><option>player_changestyle</option><option>player_sethealth</option><option>player_setmaxhealth</option><option>player_setmaxstamina</option><option>player_setmoney</option><option>player_setname</option><option>player_setstamina</option><option>regenerate_bundles</option><option>set_farm_type</option><option>set_verbose</option><option>show_data_files</option><option>show_game_files</option><option>world_clear</option><option>world_downminelevel</option><option>world_freezetime</option><option>world_setday</option><option>world_setminelevel</option><option>world_setseason</option><option>world_settime</option><option>world_setyear</option></optgroup><optgroup label=""Farmageddon""><option>farmageddon</option></optgroup><optgroup label=""JunimoServer""><option>cabins</option><option>farmhand</option><option>host-auto</option><option>host-visibility</option><option>info</option><option>invitecode</option><option>rendering</option><option>saves</option><option>settings</option></optgroup></select></label><label>Arguments <input id=""args"" style=""width:85%"" placeholder=""Optional arguments; quoted names supported""></label><button onclick=""runCommand(true)"">Command help</button><button onclick=""runCommand(false)"">Execute command</button><pre id=""commandResult"">Ready</pre><small>Command output is written to the SMAPI console/log. Help shows registered documentation here.</small></section><section><h2>Action result</h2><pre id=""result"">Ready</pre><h3>Delivery history (this session)</h3><pre id=""history""></pre></section><script>const $=id=>document.getElementById(id);async function refresh(){try{let a=await fetch('/api/leaderboard').then(r=>r.json()),el=$('player'),old=el.value;el.replaceChildren(...(a.players||[]).filter(p=>p.online).map(p=>new Option(p.name+' — '+p.location,p.id)),new Option('All online players','all'));if([...el.options].some(o=>o.value===old))el.value=old}catch(e){$('result').textContent=e.message}}async function act(action){if(action==='give')resolveItem();let player=$('player').value,token=$('token').value;if(!player||!token)return alert('Select player and enter VNC password');if(!['inspect','inventory'].includes(action)&&!confirm('Request '+action+' for '+player+'?'))return;try{let r=await fetch('/api/admin/action',{method:'POST',headers:{'Content-Type':'application/json','X-Admin-Token':token},body:JSON.stringify({action,player,amount:+$('amount').value,item:$('item').value,count:+$('count').value})});let d=await r.json();$('result').textContent=JSON.stringify(d,null,2);recordDrops(d)}catch(e){$('result').textContent=e.message}}async function runCommand(help){let name=$('command').value,args=$('args').value,token=$('token').value;if(!token)return alert('Enter VNC password');if(!help&&!confirm('Execute on server host: '+name+' '+args+'?'))return;let out=$('commandResult');out.textContent='Requesting…';try{let r=await fetch('/api/admin/action',{method:'POST',headers:{'Content-Type':'application/json','X-Admin-Token':token},body:JSON.stringify({action:help?'command-help':'command',command:name,args})});let d=await r.json();out.textContent=d.documentation||JSON.stringify(d,null,2)}catch(e){out.textContent=e.message}}async function live(){if(!$('token').value||!$('player').value||$('player').value==='all')return;try{let r=await fetch('/api/admin/action',{method:'POST',headers:{'Content-Type':'application/json','X-Admin-Token':$('token').value},body:JSON.stringify({action:'inspect',player:$('player').value})});let d=await r.json(),v=d.results?.[0]?.after;$('live').textContent=v?`Health: ${v.health}/${v.maxHealth} | Stamina: ${Math.round(v.stamina)}/${v.maxStamina} | Wallet: ${v.money}g | ${v.location}`:JSON.stringify(d)}catch(e){$('live').textContent=e.message}}let loadingItems=false,loadedToken='',catalogue=[{""id"":""(O)388"",""name"":""Wood"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)390"",""name"":""Stone"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)709"",""name"":""Hardwood"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)382"",""name"":""Coal"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)378"",""name"":""Copper Ore"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)380"",""name"":""Iron Ore"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)384"",""name"":""Gold Ore"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)386"",""name"":""Iridium Ore"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)334"",""name"":""Copper Bar"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)335"",""name"":""Iron Bar"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)336"",""name"":""Gold Bar"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)337"",""name"":""Iridium Bar"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)72"",""name"":""Diamond"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)74"",""name"":""Prismatic Shard"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)773"",""name"":""Life Elixir"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)349"",""name"":""Energy Tonic"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)194"",""name"":""Fried Egg"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)216"",""name"":""Bread"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)395"",""name"":""Coffee"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)286"",""name"":""Cherry Bomb"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)287"",""name"":""Bomb"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)288"",""name"":""Mega Bomb"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)770"",""name"":""Mixed Seeds"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)472"",""name"":""Parsnip Seeds"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)24"",""name"":""Parsnip"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)368"",""name"":""Basic Fertilizer"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)369"",""name"":""Quality Fertilizer"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)685"",""name"":""Bait"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)771"",""name"":""Fiber"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)330"",""name"":""Clay"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)338"",""name"":""Refined Quartz"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)80"",""name"":""Quartz"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)787"",""name"":""Battery Pack"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)434"",""name"":""Stardrop"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)446"",""name"":""Rabbit’s Foot"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)645"",""name"":""Iridium Sprinkler"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)621"",""name"":""Quality Sprinkler"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)599"",""name"":""Sprinkler"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)92"",""name"":""Sap"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)766"",""name"":""Slime"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)767"",""name"":""Bat Wing"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)768"",""name"":""Solar Essence"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)769"",""name"":""Void Essence"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)428"",""name"":""Cloth"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)340"",""name"":""Honey"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)424"",""name"":""Cheese"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)426"",""name"":""Goat Cheese"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)348"",""name"":""Wine"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)350"",""name"":""Juice"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)346"",""name"":""Beer"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)303"",""name"":""Pale Ale"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)251"",""name"":""Tea Sapling"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)499"",""name"":""Ancient Seeds"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)347"",""name"":""Rare Seed"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)114"",""name"":""Ancient Seed"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)454"",""name"":""Ancient Fruit"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)268"",""name"":""Starfruit"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)486"",""name"":""Starfruit Seeds"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)745"",""name"":""Strawberry Seeds"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)400"",""name"":""Strawberry"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)258"",""name"":""Blueberry"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)481"",""name"":""Blueberry Seeds"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)270"",""name"":""Corn"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)487"",""name"":""Corn Seeds"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)274"",""name"":""Artichoke"",""category"":""(O)"",""description"":""Built-in item reference""},{""id"":""(O)489"",""name"":""Artichoke Seeds"",""category"":""(O)"",""description"":""Built-in item reference""}],favs=new Set(),recent=[];try{favs=new Set(JSON.parse(localStorage.getItem('farmageddon-favs')||'[]'))}catch{}async function loadItems(){if(loadingItems)return;let token=$('token').value;if(!token){$('itemInfo').textContent='Enter VNC password to load items.';return}loadingItems=true;$('catalogueStatus').textContent='Loading full catalogue…';try{let r=await fetch('/api/admin/action',{method:'POST',headers:{'Content-Type':'application/json','X-Admin-Token':$('token').value},body:JSON.stringify({action:'catalogue'})});let d=await r.json();if(!d.items)throw Error(d.error||'Catalogue unavailable');if(!Array.isArray(d.items)||!d.items.length)throw Error('Server returned an empty catalogue');catalogue=[...new Map([...catalogue,...d.items].map(i=>[i.id,i])).values()];loadedToken=token;$('category').replaceChildren(new Option('All',''),...[...new Set(catalogue.map(i=>i.category))].sort().map(c=>new Option(c,c)));filterItems();$('catalogueStatus').textContent=catalogue.length+' items available (server catalogue loaded).';if(document.activeElement===$('item'))suggestItems()}catch(e){$('catalogueStatus').textContent='Full catalogue unavailable: '+e.message+' — built-in items still searchable.';suggestItems()}finally{loadingItems=false}}function suggestItems(){let box=$('itemSuggestions'),q=$('item').value.trim().toLowerCase();box.hidden=false;let rows=catalogue.filter(i=>(i.name+' '+i.id).toLowerCase().includes(q)).sort((a,b)=>Number(!a.name.toLowerCase().startsWith(q))-Number(!b.name.toLowerCase().startsWith(q))||a.name.localeCompare(b.name)).slice(0,50);box.replaceChildren();if(!rows.length){box.textContent='No matching items';return}for(let i of rows){let btn=document.createElement('button');btn.type='button';btn.style.display='block';btn.style.width='95%';btn.style.textAlign='left';btn.textContent=i.name+' — '+i.id;btn.onclick=()=>{ $('item').value=i.id;$('itemInfo').textContent=i.name+' | '+i.id+' | '+i.description;box.hidden=true };box.append(btn)}}function itemKeys(e){let box=$('itemSuggestions');if(e.key==='Escape'){box.hidden=true;return}if(e.key==='ArrowDown'&&!box.hidden){e.preventDefault();box.querySelector('button')?.focus()}if(e.key==='Enter'&&!box.hidden&&box.querySelector('button')){e.preventDefault();box.querySelector('button').click()}}document.addEventListener('click',e=>{if(e.target!==$('item')&&!$('itemSuggestions').contains(e.target))$('itemSuggestions').hidden=true});$('token').addEventListener('change',()=>{if($('token').value!==loadedToken)loadItems()});function resolveItem(){let q=$('item').value.trim().toLowerCase(),matches=catalogue.filter(i=>i.id.toLowerCase()===q||i.name.toLowerCase()===q||i.id.toLowerCase()==='(o)'+q);if(matches.length===1){let i=matches[0];$('item').value=i.id;$('itemInfo').textContent=i.name+' | '+i.id+' | '+i.description}}function filterItems(){let q=$('search').value.toLowerCase(),c=$('category').value,rows=catalogue.filter(i=>(!c||i.category===c)&&(!$('favOnly').checked||favs.has(i.id))&&(i.name+' '+i.id).toLowerCase().includes(q));$('catalogue').replaceChildren(...rows.slice(0,500).map(i=>new Option(i.name+' — '+i.id,i.id)));$('itemInfo').textContent=rows.length+' matches (up to 500 shown)'}function chooseItem(){let i=catalogue.find(i=>i.id===$('catalogue').value);if(i){$('item').value=i.id;$('itemInfo').textContent=i.name+' | '+i.id+' | '+i.description}}function favourite(){let id=$('item').value;if(favs.has(id))favs.delete(id);else favs.add(id);try{localStorage.setItem('farmageddon-favs',JSON.stringify([...favs]))}catch{}filterItems()}function recordDrops(d){for(let r of d.results||[])for(let i of r.drops||[]){recent=[i.id,...recent.filter(v=>v!==i.id)].slice(0,15);$('history').textContent=(new Date().toLocaleTimeString()+' '+r.player+': '+i.quantity+' × '+i.name+' ('+i.id+')\n'+$('history').textContent).slice(0,12000)}$('recent').replaceChildren(new Option('Select recent item',''),...recent.map(id=>new Option((catalogue.find(i=>i.id===id)?.name||id)+' — '+id,id)))}filterItems();refresh();setInterval(refresh,5000);setInterval(live,2000)</script></body></html>
";
    private string adminToken = "";
    private readonly ConcurrentQueue<AdminJob> adminJobs = new();
    private sealed record AdminJob(JsonElement Data, TaskCompletionSource<string> Result, DateTimeOffset Expires);
    private void InitAdmin(IModHelper helper)
    {
        adminToken = Environment.GetEnvironmentVariable("VNC_PASSWORD") ?? "";
        if (string.IsNullOrWhiteSpace(adminToken)) {
            adminToken = "";
            Monitor.Log("Admin disabled: VNC_PASSWORD is not set.", LogLevel.Warn);
        } else {
            Monitor.Log("Admin enabled using VNC_PASSWORD.", LogLevel.Info);
        }
    }
    private async Task<bool> ServeAdmin(HttpListenerContext c)
    {
        var path=c.Request.Url?.AbsolutePath;
        if(path!="/admin" && path!="/api/admin/action") return false;
        var r=c.Response;
        string body;
        if(path=="/admin" && c.Request.HttpMethod=="GET") {
            r.ContentType="text/html; charset=utf-8";
            r.Headers["Cache-Control"]="no-store";
            body=AdminPage;
        } else {
            r.ContentType="application/json; charset=utf-8";
            var supplied=c.Request.Headers["X-Admin-Token"] ?? "";
            if(adminToken.Length==0 || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(supplied),Encoding.UTF8.GetBytes(adminToken))) {r.StatusCode=401;body="{\"error\":\"Invalid VNC password\"}";}
            else if(c.Request.HttpMethod!="POST") {r.StatusCode=405;body="{\"error\":\"POST required\"}";}
            else if(c.Request.ContentLength64<0 || c.Request.ContentLength64>8192) {r.StatusCode=413;body="{\"error\":\"Invalid request size\"}";}
            else {
                try {
                    using var reader=new StreamReader(c.Request.InputStream,Encoding.UTF8);
                    var raw=await reader.ReadToEndAsync();
                    var data=JsonSerializer.Deserialize<JsonElement>(raw);
                    var result=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                    adminJobs.Enqueue(new AdminJob(data,result,DateTimeOffset.UtcNow.AddSeconds(5)));
                    body=await result.Task.WaitAsync(TimeSpan.FromSeconds(30));
                } catch(Exception ex) {r.StatusCode=400;body=JsonSerializer.Serialize(new {error=ex.Message});}
            }
        }
        var bytes=Encoding.UTF8.GetBytes(body);r.ContentLength64=bytes.Length;await r.OutputStream.WriteAsync(bytes,0,bytes.Length);return true;
    }
    private readonly List<(long Id, int Expected, DateTimeOffset Due, int Seconds)> walletChecks = new();
    private void DrainAdmin()
    {
        if (Context.IsWorldReady && Context.IsMainPlayer) {
            foreach (var check in walletChecks.Where(v=>v.Due<=DateTimeOffset.UtcNow).ToArray()) {
                walletChecks.Remove(check);
                var team=Game1.MasterPlayer.team;
                if(team.useSeparateWallets.Value && team.individualMoney.TryGetValue(check.Id,out var wallet))
                    Monitor.Log($"Wallet check +{check.Seconds}s for {check.Id}: expected {check.Expected}, actual {wallet.Value}, match={wallet.Value==check.Expected}",LogLevel.Info);
                else Monitor.Log($"Wallet check unavailable for {check.Id}",LogLevel.Warn);
            }
        } else walletChecks.Clear();
        while(adminJobs.TryDequeue(out var job)) {
            try {
                if(DateTimeOffset.UtcNow>job.Expires) throw new Exception("Request expired");
                var actionType=job.Data.GetProperty("action").GetString();
                if(actionType=="command" || actionType=="command-help") {
                    job.Result.TrySetResult(RunAdminCommand(job.Data,actionType=="command-help"));
                    continue;
                }
                if(!Context.IsWorldReady || !Context.IsMainPlayer) throw new Exception("World unavailable");
                if(actionType=="catalogue") {
                    var items=new List<object>(); int skipped=0;
                    foreach(var definition in ItemRegistry.ItemTypes) {
                        foreach(string itemId in definition.GetAllIds()) {
                            try {
                                var obj=ItemRegistry.Create(definition.Identifier+itemId,1,0,true);
                                if(obj!=null) { string description=""; try { description=obj.getDescription(); } catch { } items.Add(new {id=obj.QualifiedItemId,name=obj.DisplayName,category=definition.Identifier,description}); } else skipped++;
                            } catch { skipped++; }
                        }
                    }
                    Monitor.Log($"Admin catalogue: {items.Count} items, {skipped} skipped",LogLevel.Info);
                    job.Result.TrySetResult(JsonSerializer.Serialize(new {items,skipped}));
                    continue;
                }
                var d=job.Data; string id=d.GetProperty("player").GetString() ?? "";
                string action=d.GetProperty("action").GetString() ?? "";
                var online=Game1.getOnlineFarmers().Where(f=>f.UniqueMultiplayerID!=Game1.MasterPlayer.UniqueMultiplayerID).ToArray();
                var targets=online.Where(f=>id=="all" || f.UniqueMultiplayerID.ToString()==id).ToArray();
                if(targets.Length==0) throw new Exception("No matching online players");
                var results=new List<object>();
                foreach(var f in targets) {
                    try {
                        int amount=d.TryGetProperty("amount",out var a) && a.TryGetInt32(out int n) ? n : -1;
                        int count=d.TryGetProperty("count",out var c) && c.TryGetInt32(out int q) ? q : 0;
                        string item=d.TryGetProperty("item",out var i) ? i.GetString() ?? "" : "";
                        results.Add(ApplyPlayerAdmin(f,action,amount,item,count));
                    } catch(Exception ex) {Monitor.Log($"Admin action failed for {f.Name}: {ex.GetBaseException().Message}",LogLevel.Warn);results.Add(new {player=f.Name,error=ex.GetBaseException().Message});}
                }
                job.Result.TrySetResult(JsonSerializer.Serialize(new {results,warning="Server state only; verify changes on the remote client. Wallet checks appear in SMAPI logs."}));
            } catch(Exception ex) {job.Result.TrySetResult(JsonSerializer.Serialize(new {error=ex.Message}));}
        }
    }
    private object ApplyPlayerAdmin(Farmer f, string action, int amount, string item, int count)
    {
        var team=Game1.MasterPlayer.team;
        int Balance() => team.useSeparateWallets.Value && team.individualMoney.TryGetValue(f.UniqueMultiplayerID,out var w) ? w.Value : team.useSeparateWallets.Value ? f.Money : team.money.Value;
        object Snapshot() => new {health=f.health,maxHealth=f.maxHealth,stamina=f.Stamina,maxStamina=f.MaxStamina,money=Balance(),location=f.currentLocation?.NameOrUniqueName};
        var before=Snapshot();
        var drops=new List<object>();
        void Give(string id,int quantity) {
            if(quantity<1 || quantity>999 || string.IsNullOrWhiteSpace(id)) throw new Exception("Invalid item or quantity");
            var obj=ItemRegistry.Create(id,quantity,0,true) ?? throw new Exception("Unknown item");
            if(quantity>obj.maximumStackSize()) throw new Exception("Quantity exceeds stack limit");
            var loc=f.currentLocation ?? throw new Exception("Player location unavailable");
            var tile=f.TilePoint;
            if(loc.Map==null || tile.X<0 || tile.Y<0 || tile.X>=loc.Map.Layers[0].LayerWidth || tile.Y>=loc.Map.Layers[0].LayerHeight) throw new Exception("Player outside map; no item dropped");
            int previous=loc.debris.Count;
            Game1.createItemDebris(obj,f.Position, -1,loc);
            drops.Add(new {id=obj.QualifiedItemId,name=obj.DisplayName,quantity,location=loc.NameOrUniqueName,x=tile.X,y=tile.Y,debrisBefore=previous,debrisAfter=loc.debris.Count});
        }
        switch(action) {
            case "inspect": break;
            case "inventory": return new {player=f.Name,items=f.Items.Select((v,index)=>new {slot=index,id=v?.QualifiedItemId,name=v?.DisplayName,count=v?.Stack ?? 0}).Where(v=>v.count>0).ToArray()};
            case "give": Give(item,count); break;
            case "life": Give("(O)773",1); break;
            case "tonic": Give("(O)349",1); break;
            case "recover":
                Give("(O)773",1); Give("(O)349",1); break;
            case "pack": Give("(O)773",5); Give("(O)349",5); break;
            case "diagnostics": return new {player=f.Name,id=f.UniqueMultiplayerID,location=f.currentLocation?.NameOrUniqueName,position=new {x=f.Position.X,y=f.Position.Y},networkFarmer=Game1.otherFarmers.TryGetValue(f.UniqueMultiplayerID,out var remote),sameInstance=ReferenceEquals(f,remote),inventorySlots=f.Items.Count,separateWallets=team.useSeparateWallets.Value,walletExists=team.individualMoney.TryGetValue(f.UniqueMultiplayerID,out _),snapshot=Snapshot()};
            case "money": case "addmoney":
                if(amount<0) throw new Exception("Nonnegative amount required");
                if(!team.useSeparateWallets.Value) throw new Exception("Separate wallets required");
                if(!team.individualMoney.TryGetValue(f.UniqueMultiplayerID,out var wallet)) throw new Exception("Individual wallet unavailable; no change made");
                wallet.Value=action=="money"?amount:checked(wallet.Value+amount);
                walletChecks.RemoveAll(v=>v.Id==f.UniqueMultiplayerID);
                foreach(int seconds in new[]{1,3,5}) walletChecks.Add((f.UniqueMultiplayerID,wallet.Value,DateTimeOffset.UtcNow.AddSeconds(seconds),seconds));
                break;
            case "heal": f.health=f.maxHealth; break;
            case "energy": f.Stamina=f.MaxStamina; break;
            case "both": f.health=f.maxHealth; f.Stamina=f.MaxStamina; break;
            case "health": if(amount<1) throw new Exception("Positive health required"); f.health=Math.Clamp(amount,1,f.maxHealth); break;
            case "stamina": if(amount<0) throw new Exception("Nonnegative stamina required"); f.Stamina=Math.Clamp(amount,0,f.MaxStamina); break;
            default: throw new Exception("Unknown or disabled action (teleportation disabled)");
        }
        var after=Snapshot();
        if(action!="inspect") Monitor.Log($"Admin {action} for {f.Name}: {JsonSerializer.Serialize(before)} -> {JsonSerializer.Serialize(after)}",LogLevel.Info);
        return new {player=f.Name,action,before,after,drops,walletVerificationScheduled=action is "money" or "addmoney",clientConfirmed=false,experimental=action is "heal" or "energy" or "both" or "health" or "stamina"};
    }
}
