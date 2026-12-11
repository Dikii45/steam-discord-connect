using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

// Select only hostname-based sections from the verified Flowseal 2.0.0 profiles.
[Flags] internal enum Services { None=0, Steam=1, Youtube=2, Discord=4, All=7 }
internal static class Scope {
    const string Key=@"HKEY_CURRENT_USER\Software\SteamDiscordConnect";
    internal static Services Selected {
        get { return (Services)(Convert.ToInt32(Registry.GetValue(Key,"Services",7)) & 7); }
        set { Registry.SetValue(Key,"Services",(int)value,RegistryValueKind.DWord); }
    }
    const string Steam="steampowered.com,steamcommunity.com,steamstatic.com,steamcontent.com";
    const string Youtube="youtube.com,youtu.be,youtube-nocookie.com,googlevideo.com,ytimg.com,youtubei.googleapis.com";
    const string Discord="discord.com,discord.gg,discord.media,discordapp.com,discordapp.net";
    internal static string[] Targets(Services services) {
        var urls=new List<string>();
        if(services.HasFlag(Services.Steam)) urls.Add("https://store.steampowered.com/");
        if(services.HasFlag(Services.Youtube)) urls.Add("https://www.youtube.com/generate_204");
        if(services.HasFlag(Services.Discord)) urls.Add("https://discord.com/api/v10/gateway");
        return urls.ToArray();
    }
    internal static string Arguments(string directory,string profile,Services services) {
        var domains=new List<string>();
        if(services.HasFlag(Services.Steam)) domains.Add(Steam);
        if(services.HasFlag(Services.Youtube)) domains.Add(Youtube);
        if(services.HasFlag(Services.Discord)) domains.Add(Discord);
        if(domains.Count==0) throw new InvalidOperationException("Выбери хотя бы один сервис.");
        string all=string.Join(",",domains);
        var args=new List<string> {"--wf-tcp-out=80,443,2053,2083,2087,2096,8443","--wf-udp-out=443"};
        foreach(var lua in new[]{"blobs.lua","zapret-lib.lua","zapret-antidpi.lua"})
            args.Add("--lua-init=@\""+Path.Combine(directory,"lua",lua)+"\"");
        string contents=Regex.Replace(File.ReadAllText(Path.Combine(directory,profile)),@"\^\s*\r?\n"," ");
        bool added=false,hasTls=false;
        foreach(string block in Regex.Split(contents,@"\s+--new\s+")) {
            var name=Regex.Match(block,"--name=\"([^\"]+)\"");
            if(!name.Success) continue;
            string target;
            switch(name.Groups[1].Value) {
                case "Domain TLS": hasTls=true; target=all; break;
                case "Domain Quic": target=all; break;
                case "Youtube": if(!services.HasFlag(Services.Youtube)) continue; target=Youtube; break;
                case "Googlevideo": if(!services.HasFlag(Services.Youtube)) continue; target="googlevideo.com"; break;
                case "Discord Media": if(!services.HasFlag(Services.Discord)) continue; target="discord.media"; break;
                default: continue;
            }
            if(added) args.Add("--new");
            args.Add(name.Value);
            args.Add("--hostlist-domains="+target);
            foreach(string option in Regex.Split(block.Substring(name.Index+name.Length).Trim(),@"\s+")) {
                if(option.StartsWith("--filter-") || option.StartsWith("--payload=") || option.StartsWith("--lua-desync="))
                    args.Add(option);
            }
            added=true;
        }
        if(!hasTls) throw new InvalidDataException("В профиле отсутствует раздел Domain TLS.");
        return string.Join(" ",args);
    }
}
