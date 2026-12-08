using System.Drawing;
using System.Windows.Forms;

internal static partial class Program
{
    // Status comes from the signed updater itself; UI never authorizes or installs a package.
    static string UpdateStatusText(string locale,string state,int percent,string version)
    {
        var labels=locale switch{
            "sk"=>new[]{"Kontrolujem podpísané aktualizácie…","Žiadna novšia podpísaná aktualizácia nie je dostupná.","Sťahujem obnovovací balík","Sťahujem aktualizáciu","Overujem integritu balíka…","Balík je overený. Zatvor toto okno aj prehliadač; inštalácia bola vyžiadaná.","Iná kontrola alebo aktualizácia už prebieha. Skús to neskôr.","Aktualizácia je zablokovaná (predchádzajúca chyba alebo obnova).","WOLF Update je vypnutý.","Kontrola zlyhala. Skús to znova neskôr."},
            "cs"=>new[]{"Kontroluji podepsané aktualizace…","Žádná novější podepsaná aktualizace není dostupná.","Stahuji záložní balíček","Stahuji aktualizaci","Ověřuji integritu balíčku…","Balíček je ověřen. Zavři toto okno i prohlížeč; instalace byla vyžádána.","Jiná kontrola nebo aktualizace již probíhá. Zkus to později.","Aktualizace je zablokována (předchozí chyba nebo obnova).","WOLF Update je vypnutý.","Kontrola selhala. Zkus to znovu později."},
            _=>new[]{"Checking signed updates…","No newer signed update is available.","Downloading recovery package","Downloading update","Verifying package integrity…","Package verified. Close this window and the browser; installation has been requested.","Another check or update is running. Try again later.","Update blocked (previous failure or recovery).","WOLF Update is disabled.","Check failed. Try again later."}
        };
        int i=state switch{"checking"=>0,"current"=>1,"recovery"=>2,"download"=>3,"verifying"=>4,"ready"=>5,"busy"=>6,"blocked"=>7,"disabled"=>8,_=>9};
        return labels[i]+(i is 2 or 3?" "+version+" — "+Math.Clamp(percent,0,100)+" %":i is 1 or 5 && ValidUpdateVersion(version)?" ("+version+")":"");
    }
    static int RunUpdateWindow(string root,string locale)
    {
        using var mutex=new Mutex(true,@"Local\WOLF-UpdateWindow-"+B64(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(root))),out var first);
        if(!first)return 0;
        int result=2;
        var thread=new Thread(()=>{
            try{
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using var form=new Form{Text="WOLF Update — PTGamingSK",ClientSize=new Size(500,205),StartPosition=FormStartPosition.CenterScreen,BackColor=Bg,ForeColor=White,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=true,AutoScaleMode=AutoScaleMode.Dpi};
                var title=new Label{Text="WOLF UPDATE",Left=20,Top=16,Width=460,Height=34,ForeColor=Green,Font=new Font("Segoe UI",16,FontStyle.Bold)};
                var version=new Label{Text="WOLF Browser "+(InstalledUpdateVersion()??"—"),Left=20,Top=53,Width=460,Height=24,ForeColor=Muted};
                var label=new Label{Text=UpdateStatusText(locale,"checking",-1,""),Left=20,Top=80,Width=460,Height=53,Font=new Font("Segoe UI",10)};
                var bar=new ProgressBar{Left=20,Top=137,Width=460,Height=14,Style=ProgressBarStyle.Marquee,MarqueeAnimationSpeed=30};
                var close=new Button{Text=locale=="sk"?"Zavrieť":locale=="cs"?"Zavřít":"Close",Left=370,Top=166,Width=110,Height=30,Enabled=false,FlatStyle=FlatStyle.Flat,BackColor=Card,ForeColor=White};
                bool busy=true;
                form.Controls.AddRange(new Control[]{title,version,label,bar,close});
                close.Click+=(_,_)=>form.Close();
                form.FormClosing+=(_,e)=>{if(busy)e.Cancel=true;};
                form.Shown+=async(_,_)=>{
                    void Report(string state,int percent,string target){
                        label.Text=UpdateStatusText(locale,state,percent,target);
                        if(state is "download" or "recovery"){
                            bar.Style=ProgressBarStyle.Continuous;bar.Value=Math.Clamp(percent,0,100);
                        }else if(state is "checking" or "verifying"){
                            bar.Style=ProgressBarStyle.Marquee;
                        }else{
                            bar.Style=ProgressBarStyle.Continuous;bar.Value=state is "current" or "ready"?100:0;
                        }
                    }
                    try{result=await NativeUpdateCheck(root,Report);}
                    catch{Report("error",-1,"");result=2;}
                    finally{busy=false;close.Enabled=true;}
                };
                Application.Run(form);
            }catch{result=2;}
        });
        thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();
        return result;
    }
}
