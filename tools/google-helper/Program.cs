using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

internal static class Program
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
    static async Task<int> Main(string[] args)
    {
        if(args.Length==1 && args[0]=="--self-test")
        {
            if(Challenge("dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk")!="E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM" ||
               !MatchState("abc","abc") || MatchState("abc","abd") ||
               !AvatarHost(new Uri("https://lh3.googleusercontent.com/a")) ||
               AvatarHost(new Uri("https://googleusercontent.com.example.org/a")) ||
               AvatarHost(new Uri("http://lh3.googleusercontent.com/a"))) return 1;
            return 0;
        }
        try
        {
            if(args.Length!=2 || (args[0]!="login" && args[0]!="disconnect")) return 2;
            var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PTGamingSK","WOLF Reborn Lab");
            var profile=Path.GetFullPath(args[1]);
            var leaf=Path.GetFileName(profile);
            if(!string.Equals(Path.GetDirectoryName(profile),root,StringComparison.OrdinalIgnoreCase) ||
                !(leaf=="Profile" || leaf=="Profile-PTGamingSK" || Regex.IsMatch(leaf,@"^Profile-WOLF-[\p{L}\p{N}][\p{L}\p{N} _-]{0,39}$")) ||
                !Directory.Exists(profile) || (File.GetAttributes(profile)&FileAttributes.ReparsePoint)!=0) return 2;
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
