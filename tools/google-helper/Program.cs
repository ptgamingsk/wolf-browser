using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

internal static partial class Program
{
    static string RandomValue() => B64(RandomNumberGenerator.GetBytes(32));
    static string B64(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+','-').Replace('/','_');
    static string Challenge(string verifier) => B64(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
    static bool MatchState(string expected, string actual) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(actual));
    static string Query(Dictionary<string,string> values) =>
        string.Join("&", values.Select(x => Uri.EscapeDataString(x.Key)+"="+Uri.EscapeDataString(x.Value)));
    static string Field(JsonElement obj,string key) =>
        obj.TryGetProperty(key,out var v) && v.ValueKind==JsonValueKind.String ? v.GetString()! : "";
    static bool AvatarHost(Uri uri) => uri.Scheme=="https" && uri.IsDefaultPort && uri.UserInfo.Length==0 &&
        (uri.Host=="googleusercontent.com" || uri.Host.EndsWith(".googleusercontent.com",StringComparison.Ordinal));
    static bool ValidLeaf(string leaf) => leaf=="Profile" || leaf=="Profile-PTGamingSK" ||
        (leaf.Trim()==leaf && Regex.IsMatch(leaf,@"^Profile-WOLF-[\p{L}\p{N}][\p{L}\p{N} _-]{0,39}$"));
    static bool ExistingProfile(string root,string leaf)
    {
        if(!ValidLeaf(leaf)) return false;
        var path=Path.Combine(root,leaf);
        return Directory.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)==0;
    }
    static string ChooseProfile(string root)
    {
        var marker=Path.Combine(root,"wolf-last-profile.txt");
        if(File.Exists(marker))
        {
            if(new FileInfo(marker).Length<=512 && (File.GetAttributes(marker)&FileAttributes.ReparsePoint)==0)
            {
                var leaf=File.ReadAllText(marker,Encoding.UTF8).TrimEnd('\r','\n');
                if(leaf!="Profile" && ExistingProfile(root,leaf)) return leaf;
            }
            return PreferredVisibleProfile(root); // A stale or invalid marker never selects an arbitrary path.
        }
        // Migrate 0.2.2 installations: if exactly one profile has a saved
        // Google identity, prefer it. Never inspect credentials or identity contents.
        if(Directory.Exists(root))
        {
            var linked=Directory.EnumerateDirectories(root).Select(Path.GetFileName)
                .Where(x=>x!=null && ExistingProfile(root,x) &&
                    x!="Profile" && File.Exists(Path.Combine(root,x,"wolf-google-profile.json"))).Take(2).ToArray();
            if(linked.Length==1) return linked[0]!;
        }
        return PreferredVisibleProfile(root);
    }
    static string PreferredVisibleProfile(string root)
    {
        if(ExistingProfile(root,"Profile-PTGamingSK"))return "Profile-PTGamingSK";
        if(Directory.Exists(root))
        {
            var leaf=Directory.EnumerateDirectories(root).Select(Path.GetFileName)
                .Where(x=>x!=null && x!="Profile" && ExistingProfile(root,x)).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).FirstOrDefault();
            if(leaf!=null)return leaf;
        }
        return "Profile"; // Recovery only, when no named profiles exist.
    }
    static int LaunchBrowser(string root, string? selected=null)
    {
        Directory.CreateDirectory(root);
        var leaf=selected ?? ChooseProfile(root);
        if(!ValidLeaf(leaf)) return 2;
        var profile=Path.Combine(root,leaf);
        if(!Directory.Exists(profile) && leaf=="Profile") Directory.CreateDirectory(profile);
        if(!ExistingProfile(root,leaf)) return 2;
        var exe=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","firefox.exe"));
        if(!File.Exists(exe)) return 2;
        var start=new ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)!};
        start.ArgumentList.Add("-profile");
        start.ArgumentList.Add(profile);
        // Coordinate all normal WOLF launches with the external installer.
        // Hold the gate only until the browser has actually been started.
        using(var launchGate=TryAcquireUpdateLaunchGate(root))
        {
            if(launchGate==null) return 12;
            if(UpdateRecoveryRequired(root)) return 13;
            using var process=Process.Start(start);
            if(process==null) return 2;
        }
        StartNativeUpdateCheck(root);
        ShowUpdateNotice(root);
        return 0;
    }
    static bool ProfileSelfTest()
    {
        var root=Path.Combine(Path.GetTempPath(),"wolf-launch-test-"+RandomValue());
        try {
            Directory.CreateDirectory(Path.Combine(root,"Profile"));
            Directory.CreateDirectory(Path.Combine(root,"Profile-PTGamingSK"));
            Directory.CreateDirectory(Path.Combine(root,"Profile-WOLF-Test User"));
            if(ChooseProfile(root)!="Profile-PTGamingSK") return false;
            File.WriteAllText(Path.Combine(root,"Profile-PTGamingSK","wolf-google-profile.json"),"{}");
            if(ChooseProfile(root)!="Profile-PTGamingSK") return false;
            var marker=Path.Combine(root,"wolf-last-profile.txt");
            File.WriteAllText(marker,"Profile-WOLF-Test User");
            if(ChooseProfile(root)!="Profile-WOLF-Test User") return false;
            File.WriteAllText(marker,"Profile");
            if(ChooseProfile(root)!="Profile-PTGamingSK") return false;
            File.WriteAllText(marker,@"..\outside");
            if(ChooseProfile(root)!="Profile-PTGamingSK") return false;
            File.WriteAllText(marker,"Profile-WOLF-Missing");
            return ChooseProfile(root)=="Profile-PTGamingSK";
        } finally { Directory.Delete(root,true); }
    }
    static async Task<int> Main(string[] args)
    {
        if(args.Length==1 && args[0]=="--self-test")
        {
            if(Challenge("dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk")!="E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM" ||
               !MatchState("abc","abc") || MatchState("abc","abd") ||
               !AvatarHost(new Uri("https://lh3.googleusercontent.com/a")) ||
               AvatarHost(new Uri("https://googleusercontent.com.example.org/a")) ||
               AvatarHost(new Uri("http://lh3.googleusercontent.com/a")) || !ProfileSelfTest()) return 1;
            return 0;
        }
        try
        {
            var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PTGamingSK","WOLF Reborn Lab");
            if(args.Length==1 && (args[0]=="launch" || args[0]=="picker"))
            {
                // Refuse unresolved transactions before showing any interactive UI.
                using(var entryGate=TryAcquireUpdateLaunchGate(root))
                {
                    if(entryGate==null)return 12;
                    if(UpdateRecoveryRequired(root)){StartExternalUpdateController(root,true);return 13;}
                }
                // LaunchBrowser rechecks under its own gate after profile selection.
                return args[0]=="picker" || ShowPickerAtStartup(root) ? RunPicker(root) : LaunchBrowser(root);
            }
            if(args.Length==1 && args[0]=="--update-launch-gate-test") { using var launchProbeGate=TryAcquireUpdateLaunchGate(root); return launchProbeGate==null?12:0; }
            if(args.Length==1 && args[0]=="--update-recovery-probe") return UpdateRecoveryRequired(root)?13:0;
            if(args.Length==1 && args[0]=="--native-update-self-test") return await NativeUpdateSelfTest() ? 0 : 1;
            if(args.Length==1 && args[0]=="--native-update-check") return await NativeUpdateCheck(root);
            if(args.Length==2 && args[0]=="--native-update-ui-check" && args[1] is "sk" or "cs" or "en") return RunUpdateWindow(root,args[1]);
            if(args.Length==1 && args[0]=="--update-notice-status") return ConsumeUpdateNotice(root,InstalledUpdateVersion()) ? 0 : 2;
            if(args.Length==1 && args[0]=="--update-preflight") return UpdatePreflight();
            if(args.Length==1 && args[0]=="--update-status") return UpdateStatus();
            if(args.Length==1 && args[0]=="--picker-self-test") return PickerSelfTest() ? 0 : 1;
            if(args.Length==2 && args[0]=="--check-profile") return ChooseProfile(root)==args[1] ? 0 : 1;
            if(args.Length!=2 || (args[0]!="login" && args[0]!="disconnect")) return 2;
            var profile=Path.GetFullPath(args[1]);
            var leaf=Path.GetFileName(profile);
            if(!string.Equals(Path.GetDirectoryName(profile),root,StringComparison.OrdinalIgnoreCase) ||
                !ExistingProfile(root,leaf)) return 2;
            // Do not allow simultaneous sign-in and disconnect for the same local profile.
            using var gate=new FileStream(Path.Combine(profile,"wolf-google.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
            var identityPath=Path.Combine(profile,"wolf-google-profile.json");
            if(args[0]=="disconnect") { File.Delete(identityPath); return 0; }
            var configPath=Path.Combine(root,"google-client.json");
            if(!File.Exists(configPath) || new FileInfo(configPath).Length>32768) return 3;
            using var config=JsonDocument.Parse(await File.ReadAllTextAsync(configPath));
            if(!config.RootElement.TryGetProperty("installed",out var installed)) return 3;
            string clientId=Field(installed,"client_id"), secret=Field(installed,"client_secret");
            if(!Regex.IsMatch(clientId,@"^[A-Za-z0-9._-]{1,250}\.apps\.googleusercontent\.com$") || secret.Length<1 || secret.Length>512) return 3;
            using var cancel=new CancellationTokenSource(TimeSpan.FromMinutes(5));
            var ct=cancel.Token;
            var state=RandomValue();
            var verifier=RandomValue();
            var codeReceived=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var builder=WebApplication.CreateSlimBuilder(Array.Empty<string>());
            builder.Logging.ClearProviders(); // Never log callback URLs or tokens.
            builder.WebHost.ConfigureKestrel(k=>{
                k.AddServerHeader=false;
                k.Listen(IPAddress.Loopback,0);
                k.Limits.MaxRequestLineSize=8192;
                k.Limits.MaxRequestHeadersTotalSize=16384;
                k.Limits.RequestHeadersTimeout=TimeSpan.FromSeconds(10);
            });
            await using var app=builder.Build();
            app.MapGet("/",async context=>{
                context.Response.Headers.CacheControl="no-store";
                context.Response.Headers["Referrer-Policy"]="no-referrer";
                context.Response.ContentType="text/plain; charset=utf-8";
                var q=context.Request.Query;
                if(q["state"].Count!=1 || !MatchState(state,q["state"].ToString()))
                {
                    context.Response.StatusCode=400;
                    await context.Response.WriteAsync("Invalid authorization response.");
                    return;
                }
                var code=q["code"].ToString();
                if(q.ContainsKey("error") || q["code"].Count!=1 || code.Length<1 || code.Length>4096)
                {
                    await context.Response.WriteAsync("Google sign-in cancelled. Return to WOLF Browser.");
                    codeReceived.TrySetException(new InvalidOperationException("Authorization cancelled"));
                    return;
                }
                await context.Response.WriteAsync("Authorization response received. Return to WOLF Browser to check the result.");
                codeReceived.TrySetResult(code);
            });
            await app.StartAsync(ct);
            var addresses=app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses;
            var redirect=addresses.Single().TrimEnd('/')+"/";
            if(!redirect.StartsWith("http://127.0.0.1:",StringComparison.Ordinal)) return 4;
            var auth="https://accounts.google.com/o/oauth2/v2/auth?"+Query(new(){
                ["client_id"]=clientId,["redirect_uri"]=redirect,["response_type"]="code",
                ["scope"]="openid profile",["state"]=state,["code_challenge"]=Challenge(verifier),
                ["code_challenge_method"]="S256",["access_type"]="online",["prompt"]="select_account"
            });
            Process.Start(new ProcessStartInfo(auth){UseShellExecute=true});
            var code=await codeReceived.Task.WaitAsync(ct);
            await app.StopAsync(ct);
            using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(30),MaxResponseContentBufferSize=1024*1024};
            using var form=new FormUrlEncodedContent(new Dictionary<string,string>{
                ["client_id"]=clientId,["client_secret"]=secret,["code"]=code,["code_verifier"]=verifier,
                ["grant_type"]="authorization_code",["redirect_uri"]=redirect
            });
            using var response=await http.PostAsync("https://oauth2.googleapis.com/token",form,ct);
            response.EnsureSuccessStatusCode();
            using var token=JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
            var access=Field(token.RootElement,"access_token");
            if(access.Length<1 || access.Length>8192) return 4;
            // Obtain profile information over authenticated HTTPS. No ID token is
            // used as a login assertion; this feature is local display identity only.
            using var request=new HttpRequestMessage(HttpMethod.Get,"https://openidconnect.googleapis.com/v1/userinfo");
            request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",access);
            using var infoResponse=await http.SendAsync(request,ct);
            infoResponse.EnsureSuccessStatusCode();
            using var info=JsonDocument.Parse(await infoResponse.Content.ReadAsByteArrayAsync(ct));
            var subject=Field(info.RootElement,"sub");
            if(subject.Length<1 || subject.Length>255) return 4;
            var name=new string(Field(info.RootElement,"name").Where(c=>!char.IsControl(c) && char.GetUnicodeCategory(c)!=System.Globalization.UnicodeCategory.Format).Take(100).ToArray()).Trim();
            if(name.Length==0) name="Google";
            string avatar="";
            if(Uri.TryCreate(Field(info.RootElement,"picture"),UriKind.Absolute,out var picture) && AvatarHost(picture))
            {
                try
                {
                    using var photo=await http.GetAsync(picture,ct);
                    var mime=photo.Content.Headers.ContentType?.MediaType;
                    if(photo.IsSuccessStatusCode && mime is "image/png" or "image/jpeg" or "image/webp")
                    {
                        var bytes=await photo.Content.ReadAsByteArrayAsync(ct);
                        if(bytes.Length>0 && bytes.Length<=512*1024) avatar="data:"+mime+";base64,"+Convert.ToBase64String(bytes);
                    }
                }
                catch(HttpRequestException) {}
                catch(TaskCanceledException) when(!ct.IsCancellationRequested) {}
            }
            // Never persist access tokens, ID tokens, passwords or refresh tokens.
            var temp=identityPath+"."+RandomValue()+".tmp";
            try {
                await File.WriteAllTextAsync(temp,JsonSerializer.Serialize(new{provider="google",name,avatar}),ct);
                File.Move(temp,identityPath,true);
            } finally { File.Delete(temp); }
            return 0;
        }
        catch { return 4; } // Do not expose sensitive exception details.
    }
}
