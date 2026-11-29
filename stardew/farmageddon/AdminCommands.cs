using System.Reflection;
using System.Text.Json;
using StardewModdingAPI;

namespace Farmageddon;
public sealed partial class ModEntry
{
    private static readonly HashSet<string> AllowedCommands = new(StringComparer.OrdinalIgnoreCase) { "harmony_summary", "help", "reload_i18n", "automate", "apply_save_fix", "debug", "hurry_all", "list_items", "log_context", "player_add", "player_changecolor", "player_changestyle", "player_sethealth", "player_setmaxhealth", "player_setmaxstamina", "player_setmoney", "player_setname", "player_setstamina", "regenerate_bundles", "set_farm_type", "set_verbose", "show_data_files", "show_game_files", "world_clear", "world_downminelevel", "world_freezetime", "world_setday", "world_setminelevel", "world_setseason", "world_settime", "world_setyear", "farmageddon", "cabins", "farmhand", "host-auto", "host-visibility", "info", "invitecode", "rendering", "saves", "settings" };
    private string RunAdminCommand(JsonElement data, bool help)
    {
        string name = data.GetProperty("command").GetString() ?? "";
        string args = data.GetProperty("args").GetString() ?? "";
        if (!AllowedCommands.Contains(name)) throw new Exception("Command not allowed");
        if (args.Length > 2048 || args.Any(char.IsControl)) throw new Exception("Invalid arguments");
        var helper = Helper.ConsoleCommands;
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var manager = helper.GetType().GetField("CommandManager", flags)?.GetValue(helper)
            ?? throw new Exception("SMAPI command manager unavailable");
        var get = manager.GetType().GetMethod("Get", flags, null, new[] { typeof(string) }, null)
            ?? throw new Exception("SMAPI command lookup unavailable");
        var command = get.Invoke(manager, new object[] { name }) ?? throw new Exception("Command not registered: " + name);
        object? Member(object obj, string key) => obj.GetType().GetProperty(key, flags)?.GetValue(obj) ?? obj.GetType().GetField(key, flags)?.GetValue(obj);
        if (help) return JsonSerializer.Serialize(new { command=name, documentation=Member(command,"Documentation")?.ToString() ?? Member(command,"Description")?.ToString() ?? "No documentation available. Run help with this command name as its argument." });
        var parse = manager.GetType().GetMethods(flags).SingleOrDefault(m => m.Name == "TryParse" && m.GetParameters().Length == 5)
            ?? throw new Exception("SMAPI command parser unavailable");
        object?[] values = { name + " " + args, null, null, null, 0 };
        if (parse.Invoke(manager, values) is not true || values[1] is not string parsedName || !string.Equals(name,parsedName,StringComparison.OrdinalIgnoreCase) || values[2] is not string[] parsedArgs || values[3] == null || values[4] is not int screen || screen != 0)
            throw new Exception("Command parsing failed or non-host screen requested");
        var callback = Member(values[3]!, "Callback") as Action<string,string[]> ?? throw new Exception("SMAPI command callback unavailable");
        Monitor.Log("Admin console requested: " + name, LogLevel.Info);
        callback(parsedName, parsedArgs);
        return JsonSerializer.Serialize(new { command=name, invoked=true, message="Command callback returned. Check SMAPI console/log for output and validation errors." });
    }
}
